namespace Patchover.Core;

/// <summary>命令行退出码（设计文档第 12 节）。</summary>
public enum ExitCode
{
    Success = 0,
    CompletedWithSkips = 1,
    UsageError = 2,
    Aborted = 3,
}
