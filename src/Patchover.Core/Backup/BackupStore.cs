using System.Text.Json;
using Patchover.Platform;

namespace Patchover.Core.Backup;

public sealed class BackupStore
{
    public const int KeepSuccessful = 5;
    private readonly IFileSystem _fs;

    public BackupStore(IFileSystem fs) => _fs = fs;

    public string BackupRootFor(string targetRoot) =>
        Path.Combine(Path.GetDirectoryName(targetRoot)!, Path.GetFileName(targetRoot) + ".patchover-backup");

    public void EnsureBackupRootIsPlainDirectory(string backupRoot, string parent)
    {
        var snap = _fs.Lstat(backupRoot);
        if (snap.Kind == FileKind.Missing)
        {
            return;
        }

        if (snap.Kind != FileKind.Directory)
        {
            throw new PatchoverException(
                $"备份位置不是普通文件夹：{backupRoot}",
                ExitCode.Aborted,
                backupRoot,
                "请移走该位置上的文件或链接后再试。");
        }

        var parentReal = _fs.RealPath(parent);
        var backupReal = _fs.RealPath(backupRoot);
        var backupParent = Path.GetDirectoryName(backupReal);
        if (string.IsNullOrEmpty(backupParent) || !PathUtil.EqualsPath(backupParent, parentReal))
        {
            throw new PatchoverException(
                $"备份目录不在目标旁边：{backupRoot}",
                ExitCode.Aborted,
                backupRoot,
                "请把备份目录放回目标同级位置。");
        }
    }

    public void EnsureBackupLocation(string targetRoot)
    {
        if (_fs.IsVolumeRoot(targetRoot))
        {
            throw new PatchoverException(
                $"不支持把卷根目录作为目标：{targetRoot}",
                ExitCode.UsageError,
                targetRoot,
                "请选择卷内的子目录作为目标。");
        }

        var parent = Path.GetDirectoryName(targetRoot)
            ?? throw new PatchoverException($"无法确定目标的父目录：{targetRoot}", ExitCode.UsageError, targetRoot);
        var parentSnap = _fs.Lstat(parent);
        var targetSnap = _fs.Lstat(targetRoot);
        if (parentSnap.DeviceId != targetSnap.DeviceId)
        {
            throw new PatchoverException(
                "备份位置与目标不在同一磁盘，无法用改名方式挪走旧文件。",
                ExitCode.Aborted,
                targetRoot,
                "请把目标放在可在同级创建备份目录的位置。");
        }

        var backupRoot = BackupRootFor(targetRoot);
        EnsureBackupRootIsPlainDirectory(backupRoot, parent);
        try
        {
            Directory.CreateDirectory(backupRoot);
            Directory.CreateDirectory(Path.Combine(backupRoot, "manifests"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new PatchoverException(
                $"无法在目标旁边创建备份目录：{backupRoot}",
                ExitCode.Aborted,
                backupRoot,
                "请确保目标同级目录可写。无法创建备份时任务会终止。",
                ex);
        }

        EnsureBackupRootIsPlainDirectory(backupRoot, parent);
        var backupSnap = _fs.Lstat(backupRoot);
        if (backupSnap.DeviceId != targetSnap.DeviceId)
        {
            throw new PatchoverException(
                "备份目录与目标不在同一磁盘。",
                ExitCode.Aborted,
                backupRoot);
        }

        var probe = Path.Combine(backupRoot, ".write-probe");
        try
        {
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new PatchoverException($"备份目录不可写：{backupRoot}", ExitCode.Aborted, backupRoot, inner: ex);
        }
    }

    public string NextVersion(string backupRoot)
    {
        var max = 0;
        if (Directory.Exists(backupRoot))
        {
            foreach (var dir in Directory.EnumerateDirectories(backupRoot))
            {
                var name = Path.GetFileName(dir);
                if (int.TryParse(name, out var n) && n > max)
                {
                    max = n;
                }
            }
        }

        return (max + 1).ToString("D4");
    }

    public string CreateVersion(string backupRoot, string version, BackupManifest manifest)
    {
        var dir = Path.Combine(backupRoot, version);
        Directory.CreateDirectory(dir);
        WriteManifest(backupRoot, manifest);
        return dir;
    }

    public void WriteManifest(string backupRoot, BackupManifest manifest)
    {
        var path = ManifestPath(backupRoot, manifest.Version);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(manifest, JsonOptions));
        File.Move(tmp, path, overwrite: true);
    }

    public string ManifestPath(string backupRoot, string version) =>
        Path.Combine(backupRoot, "manifests", version + ".json");

    public void MoveToBackup(string sourcePath, string versionDir, string relativePath)
    {
        var dest = Path.Combine(versionDir, relativePath.Replace('/', Path.DirectorySeparatorChar));
        var destParent = Path.GetDirectoryName(dest)!;
        Directory.CreateDirectory(destParent);
        if (_fs.ExistsNoFollow(dest))
        {
            throw new PatchoverException($"备份位置已存在：{dest}", ExitCode.Aborted, dest);
        }

        _fs.Rename(sourcePath, dest);
    }

    public void CleanupEmptyVersion(string backupRoot, string version)
    {
        var dir = Path.Combine(backupRoot, version);
        if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
        {
            Directory.Delete(dir);
            var manifest = ManifestPath(backupRoot, version);
            if (File.Exists(manifest))
            {
                File.Delete(manifest);
            }
        }
    }

    public IReadOnlyList<string> PruneSuccessful(string backupRoot)
    {
        var warnings = new List<string>();
        var successful = ListVersions(backupRoot)
            .Where(v => v.Manifest?.Status == "success")
            .OrderBy(v => v.Version, StringComparer.Ordinal)
            .ToList();
        while (successful.Count > KeepSuccessful)
        {
            var oldest = successful[0];
            successful.RemoveAt(0);
            try
            {
                if (Directory.Exists(oldest.Directory))
                {
                    PlatformFileSystem.PrepareDelete(oldest.Directory);
                    Directory.Delete(oldest.Directory, recursive: true);
                }

                var manifest = ManifestPath(backupRoot, oldest.Version);
                if (File.Exists(manifest))
                {
                    File.Delete(manifest);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                warnings.Add($"删除最旧备份版本 {oldest.Version} 失败：{ex.Message}");
            }
        }

        return warnings;
    }

    public IReadOnlyList<BackupVersionInfo> ListVersions(string backupRoot)
    {
        if (!Directory.Exists(backupRoot))
        {
            return [];
        }

        var list = new List<BackupVersionInfo>();
        foreach (var dir in Directory.EnumerateDirectories(backupRoot).OrderBy(d => d, StringComparer.Ordinal))
        {
            var name = Path.GetFileName(dir);
            if (!int.TryParse(name, out _))
            {
                continue;
            }

            BackupManifest? manifest = null;
            var path = ManifestPath(backupRoot, name);
            if (File.Exists(path))
            {
                try
                {
                    manifest = JsonSerializer.Deserialize<BackupManifest>(File.ReadAllText(path));
                }
                catch (JsonException)
                {
                    manifest = null;
                }
            }

            list.Add(new BackupVersionInfo
            {
                Version = name,
                Directory = dir,
                Manifest = manifest,
            });
        }

        return list;
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
}
