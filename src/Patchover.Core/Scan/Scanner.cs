using Patchover.Core.Ignore;
using Patchover.Platform;

namespace Patchover.Core.Scan;

public sealed class Scanner
{
    private readonly IFileSystem _fs;

    public Scanner(IFileSystem fs) => _fs = fs;

    public ScanResult Scan(string root, IgnoreRules ignore)
    {
        if (!Directory.Exists(root) && _fs.Lstat(root).Kind != FileKind.Directory)
        {
            var snap = _fs.Lstat(root);
            if (snap.Kind == FileKind.Missing)
            {
                throw new PatchoverException($"路径不存在：{root}", ExitCode.UsageError, root, "请选择已存在的文件夹。");
            }

            throw new PatchoverException($"路径不是文件夹：{root}", ExitCode.UsageError, root);
        }

        string real;
        try
        {
            real = _fs.RealPath(root);
        }
        catch (NativeException ex)
        {
            throw new PatchoverException($"无法解析路径：{root}", ExitCode.Aborted, root, "请检查路径是否可读。", ex);
        }

        var rootSnap = _fs.Lstat(real);
        if (rootSnap.Kind != FileKind.Directory)
        {
            throw new PatchoverException($"路径不是文件夹：{root}", ExitCode.UsageError, root);
        }

        VolumeInfo volume;
        try
        {
            volume = _fs.GetVolumeInfo(real);
        }
        catch (NativeException ex)
        {
            throw new PatchoverException($"无法读取卷信息：{real}", ExitCode.Aborted, real, inner: ex);
        }

        var entries = new Dictionary<string, ScanEntry>(StringComparer.Ordinal);
        var ignored = new List<string>();
        Walk(real, "", ignore, entries, ignored);
        return new ScanResult
        {
            Root = real,
            Volume = volume,
            Entries = entries,
            Ignored = ignored,
        };
    }

    private void Walk(
        string absDir,
        string relative,
        IgnoreRules ignore,
        Dictionary<string, ScanEntry> entries,
        List<string> ignored)
    {
        IReadOnlyList<DirectoryEntry> children;
        try
        {
            children = _fs.ListDirectory(absDir);
        }
        catch (NativeException ex)
        {
            throw new PatchoverException(
                $"无法读取目录：{absDir}",
                ExitCode.Aborted,
                absDir,
                "请检查权限后重试。不可读的文件或目录会导致整个任务失败。",
                ex);
        }

        foreach (var child in children)
        {
            if (child.Name.Length > 255)
            {
                throw new PatchoverException(
                    $"文件名超过 255 字节：{child.Name}",
                    ExitCode.Aborted,
                    Path.Combine(absDir, child.Name));
            }

            if (OperatingSystem.IsWindows() && PathUtil.IsReservedWindowsName(child.Name))
            {
                throw new PatchoverException(
                    $"不支持 Windows 保留名称：{child.Name}",
                    ExitCode.Aborted,
                    Path.Combine(absDir, child.Name),
                    "请先重命名或移走 CON、NUL、COM1 这类名称后再试。");
            }

            var rel = relative.Length == 0 ? child.Name : relative + "/" + child.Name;
            var hintDir = child.KindHint == FileKind.Directory;
            if (ignore.IsIgnored(rel, hintDir || child.KindHint == FileKind.Missing))
            {
                ignored.Add(rel);
                continue;
            }

            var abs = Path.Combine(absDir, child.Name);
            FileSnapshot snap;
            try
            {
                snap = _fs.Lstat(abs);
            }
            catch (NativeException ex)
            {
                throw new PatchoverException(
                    $"无法读取：{abs}",
                    ExitCode.Aborted,
                    abs,
                    "请检查权限后重试。",
                    ex);
            }

            if (ignore.IsIgnored(rel, snap.Kind == FileKind.Directory))
            {
                ignored.Add(rel);
                continue;
            }

            if (snap.Kind == FileKind.Special)
            {
                throw new PatchoverException(
                    $"不支持的特殊文件：{abs}",
                    ExitCode.Aborted,
                    abs,
                    "请移走 FIFO、套接字或设备文件后再试。");
            }

            if (snap.Kind == FileKind.Missing)
            {
                throw new PatchoverException($"扫描过程中文件消失：{abs}", ExitCode.Aborted, abs);
            }

            entries[rel] = new ScanEntry
            {
                RelativePath = rel,
                Name = child.Name,
                AbsolutePath = abs,
                Snapshot = snap,
            };

            if (snap.Kind == FileKind.Directory)
            {
                Walk(abs, rel, ignore, entries, ignored);
            }
        }
    }
}
