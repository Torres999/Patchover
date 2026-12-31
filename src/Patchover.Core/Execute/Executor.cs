using Patchover.Core.Backup;
using Patchover.Core.Compare;
using Patchover.Core.Hashing;
using Patchover.Core.Plan;
using Patchover.Platform;

namespace Patchover.Core.Execute;

public sealed class Executor
{
    private readonly IFileSystem _fs;
    private readonly IExclusiveRename _rename;
    private readonly BackupStore _backup;

    public Executor(IFileSystem fs, IExclusiveRename rename, BackupStore backup)
    {
        _fs = fs;
        _rename = rename;
        _backup = backup;
    }

    public ExecutionReport Execute(SyncPlan plan, CancellationToken cancellationToken, IProgress<ExecuteProgress>? progress = null)
    {
        var sourceRoot = plan.Compare.Source.Root;
        var targetRoot = plan.Compare.Target.Root;
        var report = new ExecutionReport { Source = sourceRoot, Target = targetRoot };
        report.Warnings.AddRange(plan.Warnings);

        _backup.EnsureBackupLocation(targetRoot);
        var backupRoot = _backup.BackupRootFor(targetRoot);
        using var heldLock = AcquireLock(backupRoot);

        EnsureSpace(targetRoot, plan.WriteBytes);
        CleanupTempFiles(targetRoot);

        string? version = null;
        string? versionDir = null;
        BackupManifest? manifest = null;
        if (plan.HasOverwrite)
        {
            version = _backup.NextVersion(backupRoot);
            manifest = new BackupManifest
            {
                Version = version,
                Status = "running",
                Source = sourceRoot,
                Target = targetRoot,
                StartedAt = DateTimeOffset.Now.ToString("O"),
            };
            versionDir = _backup.CreateVersion(backupRoot, version, manifest);
            report = new ExecutionReport
            {
                Source = sourceRoot,
                Target = targetRoot,
                BackupVersion = version,
                BackupDirectory = versionDir,
            };
            report.Warnings.AddRange(plan.Warnings);
        }

        try
        {
            var index = 0;
            foreach (var action in plan.Actions)
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report(new ExecuteProgress
                {
                    Completed = index,
                    Total = plan.Actions.Count,
                    CurrentPath = action.Item.RelativePath,
                });
                ExecuteAction(plan, action, versionDir, manifest, report, cancellationToken);
                index++;
                progress?.Report(new ExecuteProgress
                {
                    Completed = index,
                    Total = plan.Actions.Count,
                    CurrentPath = action.Item.RelativePath,
                });
                if (manifest is not null)
                {
                    _backup.WriteManifest(backupRoot, manifest);
                }
            }

            if (manifest is not null)
            {
                manifest.Status = "success";
                manifest.FinishedAt = DateTimeOffset.Now.ToString("O");
                _backup.WriteManifest(backupRoot, manifest);
                report.Warnings.AddRange(_backup.PruneSuccessful(backupRoot));
            }

            report.Status = report.Skipped.Count > 0 ? "completed_with_skips" : "success";
            return report;
        }
        catch (OperationCanceledException)
        {
            FinishUnsuccessful(backupRoot, version, versionDir, manifest, "cancelled");
            report.Status = "cancelled";
            report.Error = "任务已取消。";
            throw;
        }
        catch (Exception ex)
        {
            FinishUnsuccessful(backupRoot, version, versionDir, manifest, "failed");
            report.Status = "failed";
            report.Error = ex.Message;
            throw;
        }
    }

    private FileLock AcquireLock(string backupRoot)
    {
        try
        {
            return FileLock.Acquire(Path.Combine(backupRoot, ".patchover.lock"));
        }
        catch (NativeException ex)
        {
            throw new PatchoverException(
                "无法获取备份目录上的进程锁，可能已有另一个 Patchover 正在执行。",
                ExitCode.Aborted,
                backupRoot,
                "请等待另一个任务结束后再试。",
                ex);
        }
    }

    private void EnsureSpace(string targetRoot, long writeBytes)
    {
        var volume = _fs.GetVolumeInfo(targetRoot);
        if (volume.AvailableBytes < writeBytes)
        {
            var lack = writeBytes - volume.AvailableBytes;
            throw new PatchoverException(
                $"磁盘空间不足：需要 {writeBytes} 字节，可用 {volume.AvailableBytes} 字节，还差 {lack} 字节。",
                ExitCode.Aborted,
                targetRoot,
                "请清理磁盘空间后重试。");
        }
    }

    private void CleanupTempFiles(string targetRoot)
    {
        foreach (var entry in _fs.ListDirectory(targetRoot))
        {
            CleanupTempRecursive(Path.Combine(targetRoot, entry.Name), entry);
        }
    }

    private void CleanupTempRecursive(string path, DirectoryEntry entry)
    {
        if (entry.Name.StartsWith(".patchover-rename-", StringComparison.Ordinal))
        {
            RecoverRenameHold(path, entry.Name);
            return;
        }

        if (entry.Name.StartsWith(".patchover-tmp-", StringComparison.Ordinal))
        {
            var snap = _fs.Lstat(path);
            if (snap.Kind == FileKind.Directory)
            {
                // Older runs parked live directories under this prefix. Leave them in place.
                return;
            }

            _fs.Unlink(path);
            return;
        }

        if (entry.KindHint == FileKind.Directory || (entry.KindHint == FileKind.Missing && _fs.Lstat(path).Kind == FileKind.Directory))
        {
            foreach (var child in _fs.ListDirectory(path))
            {
                CleanupTempRecursive(Path.Combine(path, child.Name), child);
            }
        }
    }

    private void RecoverRenameHold(string path, string name)
    {
        var snap = _fs.Lstat(path);
        if (name.EndsWith(".json", StringComparison.Ordinal))
        {
            var hold = path[..^5];
            if (!_fs.ExistsNoFollow(hold))
            {
                _fs.Unlink(path);
            }

            return;
        }

        if (snap.Kind != FileKind.Directory)
        {
            return;
        }

        var meta = path + ".json";
        if (!File.Exists(meta))
        {
            return;
        }

        var lines = File.ReadAllLines(meta);
        if (lines.Length == 0 || string.IsNullOrWhiteSpace(lines[0]))
        {
            return;
        }

        var parent = Path.GetDirectoryName(path)!;
        var original = Path.Combine(parent, lines[0]);
        if (!_fs.ExistsNoFollow(original))
        {
            _fs.Rename(path, original);
        }

        if (File.Exists(meta) && _fs.ExistsNoFollow(original))
        {
            File.Delete(meta);
        }
    }

    private void ExecuteAction(
        SyncPlan plan,
        PlannedAction action,
        string? versionDir,
        BackupManifest? manifest,
        ExecutionReport report,
        CancellationToken cancellationToken)
    {
        switch (action.Kind)
        {
            case ActionKind.CreateDirectory:
                CreateDirectory(plan, action.Item, report);
                break;
            case ActionKind.AddLeaf:
                AddLeaf(plan, action.Item, manifest, report, cancellationToken);
                break;
            case ActionKind.OverwriteLeaf:
                OverwriteLeaf(plan, action.Item, versionDir!, manifest!, report, cancellationToken);
                break;
            case ActionKind.ResolveConflict:
                ResolveConflict(plan, action.Item, versionDir!, manifest!, report, cancellationToken);
                break;
        }
    }

    private void CreateDirectory(SyncPlan plan, DiffItem item, ExecutionReport report)
    {
        var dest = TargetPath(plan, item.Source!.RelativePath);
        EnsureParentDirectories(plan, item.Source.RelativePath);
        var existing = _fs.Lstat(dest);
        if (existing.Kind == FileKind.Directory)
        {
            return;
        }

        if (existing.Kind != FileKind.Missing)
        {
            report.Skipped.Add($"{item.RelativePath}（因文件已变化而跳过）");
            return;
        }

        Directory.CreateDirectory(dest);
        _fs.CopyMetadata(item.Source.AbsolutePath, dest, FileKind.Directory);
        report.Succeeded.Add(item.RelativePath);
    }

    private void AddLeaf(SyncPlan plan, DiffItem item, BackupManifest? manifest, ExecutionReport report, CancellationToken cancellationToken)
    {
        var source = item.Source!;
        var dest = TargetPath(plan, source.RelativePath);
        EnsureParentDirectories(plan, source.RelativePath);
        if (_fs.Lstat(dest).Kind != FileKind.Missing)
        {
            report.Skipped.Add($"{item.RelativePath}（因文件已变化而跳过）");
            return;
        }

        if (!SourceUnchanged(plan, source))
        {
            report.Skipped.Add($"{item.RelativePath}（因文件已变化而跳过）");
            return;
        }

        var tmp = TempPath(dest);
        try
        {
            CopyLeaf(source, tmp, cancellationToken);
            if (_fs.Lstat(dest).Kind != FileKind.Missing || !SourceUnchanged(plan, source))
            {
                _fs.Unlink(tmp);
                report.Skipped.Add($"{item.RelativePath}（因文件已变化而跳过）");
                return;
            }

            if (!_rename.TryRename(tmp, dest))
            {
                _fs.Unlink(tmp);
                report.Skipped.Add($"{item.RelativePath}（因文件已变化而跳过）");
                return;
            }
        }
        catch
        {
            TryDelete(tmp);
            throw;
        }

        manifest?.Added.Add(new ManifestFile { Path = source.RelativePath, Size = source.Snapshot.Size });
        report.Succeeded.Add(item.RelativePath);
    }

    private void OverwriteLeaf(SyncPlan plan, DiffItem item, string versionDir, BackupManifest manifest, ExecutionReport report, CancellationToken cancellationToken)
    {
        var source = item.Source!;
        var target = item.Target!;
        if (source.IsDirectory && target.IsDirectory)
        {
            RenameDirectoryIfNeeded(plan, item, versionDir, manifest, report);
            return;
        }

        var dest = TargetPath(plan, target.RelativePath);
        if (!StillMatches(plan, source, target))
        {
            report.Skipped.Add($"{item.RelativePath}（因文件已变化而跳过）");
            return;
        }

        var tmp = TempPath(Path.Combine(Path.GetDirectoryName(dest)!, source.Name));
        try
        {
            CopyLeaf(source, tmp, cancellationToken);
            if (!StillMatches(plan, source, target))
            {
                _fs.Unlink(tmp);
                report.Skipped.Add($"{item.RelativePath}（因文件已变化而跳过）");
                return;
            }

            _backup.MoveToBackup(target.AbsolutePath, versionDir, target.RelativePath);
            manifest.Overwritten.Add(new ManifestFile { Path = target.RelativePath, Size = target.Snapshot.Size });

            var finalPath = TargetPath(plan, source.RelativePath);
            if (!_rename.TryRename(tmp, finalPath))
            {
                TryDelete(tmp);
                report.Skipped.Add($"{item.RelativePath}（因文件已变化而跳过）");
                return;
            }
        }
        catch
        {
            TryDelete(tmp);
            throw;
        }

        report.Succeeded.Add(item.RelativePath);
    }

    private void RenameDirectoryIfNeeded(SyncPlan plan, DiffItem item, string versionDir, BackupManifest manifest, ExecutionReport report)
    {
        var source = item.Source!;
        var target = item.Target!;
        if (string.Equals(source.Name, target.Name, StringComparison.Ordinal))
        {
            return;
        }

        if (!StillMatches(plan, source, target))
        {
            report.Skipped.Add($"{item.RelativePath}（因文件已变化而跳过）");
            return;
        }

        var dest = TargetPath(plan, source.RelativePath);
        var parent = Path.GetDirectoryName(target.AbsolutePath)!;
        var temp = Path.Combine(parent, ".patchover-rename-" + Guid.NewGuid().ToString("N"));
        var meta = temp + ".json";
        File.WriteAllLines(meta, [target.Name, source.Name]);
        _fs.Rename(target.AbsolutePath, temp);
        try
        {
            if (!_rename.TryRename(temp, dest))
            {
                _fs.Rename(temp, target.AbsolutePath);
                TryDeleteMeta(meta);
                report.Skipped.Add($"{item.RelativePath}（因文件已变化而跳过）");
                return;
            }

            TryDeleteMeta(meta);
        }
        catch
        {
            if (_fs.ExistsNoFollow(temp) && !_fs.ExistsNoFollow(target.AbsolutePath))
            {
                _fs.Rename(temp, target.AbsolutePath);
            }

            if (_fs.ExistsNoFollow(target.AbsolutePath) || _fs.ExistsNoFollow(dest))
            {
                TryDeleteMeta(meta);
            }

            throw;
        }

        manifest.Overwritten.Add(new ManifestFile { Path = target.RelativePath, Size = 0 });
        report.Succeeded.Add(item.RelativePath);
    }

    private void ResolveConflict(SyncPlan plan, DiffItem item, string versionDir, BackupManifest manifest, ExecutionReport report, CancellationToken cancellationToken)
    {
        var source = item.Source!;
        var target = item.Target!;
        if (!StillMatches(plan, source, target) && target.IsDirectory)
        {
            // directory identity check is weaker; still require path kind
        }

        if (_fs.Lstat(source.AbsolutePath).Kind != source.Snapshot.Kind
            || _fs.Lstat(target.AbsolutePath).Kind != target.Snapshot.Kind)
        {
            report.Skipped.Add($"{item.RelativePath}（因文件已变化而跳过）");
            return;
        }

        _backup.MoveToBackup(target.AbsolutePath, versionDir, target.RelativePath);
        manifest.Overwritten.Add(new ManifestFile { Path = target.RelativePath, Size = target.Snapshot.Size });

        if (source.IsDirectory)
        {
            var dest = TargetPath(plan, source.RelativePath);
            Directory.CreateDirectory(dest);
            _fs.CopyMetadata(source.AbsolutePath, dest, FileKind.Directory);
            CopyTree(plan, source.RelativePath, report, cancellationToken);
        }
        else
        {
            var dest = TargetPath(plan, source.RelativePath);
            var tmp = TempPath(dest);
            try
            {
                CopyLeaf(source, tmp, cancellationToken);
                if (!_rename.TryRename(tmp, dest))
                {
                    TryDelete(tmp);
                    throw new PatchoverException($"无法写入冲突处理后的文件：{dest}", ExitCode.Aborted, dest);
                }
            }
            catch
            {
                TryDelete(tmp);
                throw;
            }
        }

        report.Succeeded.Add(item.RelativePath);
    }

    private void CopyTree(SyncPlan plan, string relativeDir, ExecutionReport report, CancellationToken cancellationToken)
    {
        var prefix = relativeDir + "/";
        foreach (var entry in plan.Compare.Source.Entries.Values.Where(e => e.RelativePath.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(e => e.RelativePath.Count(c => c == '/')))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var dest = TargetPath(plan, entry.RelativePath);
            if (entry.IsDirectory)
            {
                Directory.CreateDirectory(dest);
                _fs.CopyMetadata(entry.AbsolutePath, dest, FileKind.Directory);
            }
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                var tmp = TempPath(dest);
                CopyLeaf(entry, tmp, cancellationToken);
                if (!_rename.TryRename(tmp, dest))
                {
                    TryDelete(tmp);
                    throw new PatchoverException($"无法写入：{dest}", ExitCode.Aborted, dest);
                }
            }

            report.Succeeded.Add(entry.RelativePath);
        }
    }

    private static bool IsDirectoryLink(string path)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.Directory) != 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void CopyLeaf(Scan.ScanEntry source, string tmp, CancellationToken cancellationToken)
    {
        if (source.Snapshot.Kind == FileKind.SymbolicLink)
        {
            _fs.CreateSymlink(source.Snapshot.LinkTarget ?? "", tmp, IsDirectoryLink(source.AbsolutePath));
            _fs.CopyMetadata(source.AbsolutePath, tmp, FileKind.SymbolicLink);
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(tmp)!);
        using (var input = new FileStream(source.AbsolutePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (var output = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            var buffer = new byte[64 * 1024];
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                output.Write(buffer, 0, read);
            }

            output.Flush(true);
        }

        var written = _fs.Lstat(tmp);
        if (written.Size != source.Snapshot.Size)
        {
            throw new PatchoverException($"复制后大小不一致：{source.RelativePath}", ExitCode.Aborted, source.AbsolutePath);
        }

        _fs.CopyMetadata(source.AbsolutePath, tmp, FileKind.RegularFile);
    }

    private bool StillMatches(SyncPlan plan, Scan.ScanEntry source, Scan.ScanEntry target)
    {
        if (!SourceUnchanged(plan, source))
        {
            return false;
        }

        var now = _fs.Lstat(target.AbsolutePath);
        if (now.Kind == FileKind.Missing || !now.SameIdentity(target.Snapshot))
        {
            return false;
        }

        if (!plan.Compare.Target.Volume.SupportsHashCache && target.IsLeaf)
        {
            var hash = ContentHasher.HashFile(target.AbsolutePath, now.Kind, now.LinkTarget);
            if (!string.Equals(hash, target.Hash, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private bool SourceUnchanged(SyncPlan plan, Scan.ScanEntry source)
    {
        var now = _fs.Lstat(source.AbsolutePath);
        if (now.Kind == FileKind.Missing || !now.SameIdentity(source.Snapshot))
        {
            return false;
        }

        if (!plan.Compare.Source.Volume.SupportsHashCache && source.IsLeaf)
        {
            var hash = ContentHasher.HashFile(source.AbsolutePath, now.Kind, now.LinkTarget);
            if (!string.Equals(hash, source.Hash, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private void EnsureParentDirectories(SyncPlan plan, string relativePath)
    {
        var parts = relativePath.Split('/');
        var currentRel = "";
        var currentAbs = plan.Compare.Target.Root;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            currentRel = currentRel.Length == 0 ? parts[i] : currentRel + "/" + parts[i];
            currentAbs = Path.Combine(currentAbs, parts[i]);
            var snap = _fs.Lstat(currentAbs);
            if (snap.Kind == FileKind.SymbolicLink)
            {
                throw new PatchoverException($"目标路径经过符号链接，已拒绝写入：{currentAbs}", ExitCode.Aborted, currentAbs);
            }

            if (snap.Kind == FileKind.Missing)
            {
                Directory.CreateDirectory(currentAbs);
            }
            else if (snap.Kind != FileKind.Directory)
            {
                throw new PatchoverException($"目标父路径不是目录：{currentAbs}", ExitCode.Aborted, currentAbs);
            }
        }
    }

    private static string TargetPath(SyncPlan plan, string relativePath) =>
        Path.Combine(plan.Compare.Target.Root, relativePath.Replace('/', Path.DirectorySeparatorChar));

    private static string TempPath(string dest)
    {
        var dir = Path.GetDirectoryName(dest)!;
        return Path.Combine(dir, ".patchover-tmp-" + Guid.NewGuid().ToString("N"));
    }

    private static void TryDeleteMeta(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Recovery can finish from the leftover sidecar on the next run.
        }
    }

    private void TryDelete(string path)
    {
        try
        {
            if (_fs.ExistsNoFollow(path))
            {
                _fs.Unlink(path);
            }
        }
        catch (NativeException)
        {
            // best-effort cleanup
        }
    }

    private void FinishUnsuccessful(string backupRoot, string? version, string? versionDir, BackupManifest? manifest, string status)
    {
        if (manifest is null || version is null)
        {
            return;
        }

        manifest.Status = status;
        manifest.FinishedAt = DateTimeOffset.Now.ToString("O");
        try
        {
            _backup.WriteManifest(backupRoot, manifest);
            if (versionDir is not null)
            {
                _backup.CleanupEmptyVersion(backupRoot, version);
            }
        }
        catch (Exception)
        {
            // keep whatever was written
        }
    }
}
