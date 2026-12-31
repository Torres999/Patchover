using Patchover.Core.Backup;
using Patchover.Core.Compare;
using Patchover.Core.Execute;
using Patchover.Core.Hashing;
using Patchover.Core.Plan;
using Patchover.Core.Scan;
using Patchover.Platform;

namespace Patchover.Core.Sync;

public sealed class SyncEngine
{
    private readonly IFileSystem _fs;
    private readonly Scanner _scanner;
    private readonly Comparer _comparer;
    private readonly Planner _planner;
    private readonly Executor _executor;
    private readonly BackupStore _backup;

    public SyncEngine()
    {
        _fs = PlatformFileSystem.Create();
        _scanner = new Scanner(_fs);
        _comparer = new Comparer();
        _planner = new Planner();
        _backup = new BackupStore(_fs);
        _executor = new Executor(_fs, new ExclusiveRename(), _backup);
    }

    public PreviewResult Preview(SyncOptions options)
    {
        var (source, target) = ValidateRoots(options.Source, options.Target);
        var sourceScan = _scanner.Scan(source, options.Ignore);
        var targetScan = _scanner.Scan(target, options.Ignore);
        var compare = _comparer.Compare(sourceScan, targetScan);
        var plan = _planner.Plan(compare, options.IncludeConflicts);
        return new PreviewResult { Compare = compare, Plan = plan };
    }

    public ExecutionReport Apply(SyncOptions options, CancellationToken cancellationToken = default) =>
        Apply(options, selectedPaths: null, progress: null, cancellationToken);

    public ExecutionReport Apply(
        SyncOptions options,
        IReadOnlySet<string>? selectedPaths,
        IProgress<ExecuteProgress>? progress,
        CancellationToken cancellationToken = default)
    {
        var preview = Preview(options);
        var plan = selectedPaths is null ? preview.Plan : _planner.Plan(preview.Compare, selectedPaths);
        return _executor.Execute(plan, cancellationToken, progress);
    }

    public IReadOnlyList<BackupVersionInfo> ListBackups(string target)
    {
        var real = ValidateTargetOnly(target);
        var backupRoot = _backup.BackupRootFor(real);
        var parent = Path.GetDirectoryName(real)
            ?? throw new PatchoverException($"无法确定目标的父目录：{real}", ExitCode.UsageError, real);
        _backup.EnsureBackupRootIsPlainDirectory(backupRoot, parent);
        return _backup.ListVersions(backupRoot);
    }

    public (string Source, string Target) ValidateRoots(string source, string target)
    {
        var sourceReal = ResolveExistingDirectory(source, "源");
        var targetReal = ValidateTargetOnly(target);
        if (PathUtil.EqualsPath(sourceReal, targetReal))
        {
            throw new PatchoverException("源和目标是同一个文件夹，已拒绝执行。", ExitCode.UsageError, targetReal);
        }

        if (IsNested(sourceReal, targetReal) || IsNested(targetReal, sourceReal))
        {
            throw new PatchoverException("源和目标互相嵌套，已拒绝执行。", ExitCode.UsageError, targetReal);
        }

        return (sourceReal, targetReal);
    }

    private string ValidateTargetOnly(string target)
    {
        var snap = _fs.Lstat(target);
        if (snap.Kind == FileKind.Missing)
        {
            throw new PatchoverException($"目标不存在：{target}", ExitCode.UsageError, target, "目标必须已存在，程序不会自动创建。");
        }

        var real = ResolveExistingDirectory(target, "目标");
        if (_fs.IsVolumeRoot(real))
        {
            throw new PatchoverException($"不支持把卷根目录作为目标：{real}", ExitCode.UsageError, real, "请选择卷内的子目录。");
        }

        return real;
    }

    private string ResolveExistingDirectory(string path, string role)
    {
        FileSnapshot snap;
        try
        {
            snap = _fs.Lstat(path);
        }
        catch (NativeException ex)
        {
            throw new PatchoverException($"无法读取{role}：{path}", ExitCode.Aborted, path, inner: ex);
        }

        if (snap.Kind == FileKind.Missing)
        {
            throw new PatchoverException($"{role}不存在：{path}", ExitCode.UsageError, path);
        }

        string real;
        try
        {
            real = _fs.RealPath(path);
        }
        catch (NativeException ex)
        {
            throw new PatchoverException($"无法解析{role}路径：{path}", ExitCode.Aborted, path, inner: ex);
        }

        var realSnap = _fs.Lstat(real);
        if (realSnap.Kind != FileKind.Directory)
        {
            throw new PatchoverException($"{role}不是文件夹：{path}", ExitCode.UsageError, path);
        }

        return real;
    }

    private static bool IsNested(string parent, string child) => PathUtil.IsNested(parent, child);
}
