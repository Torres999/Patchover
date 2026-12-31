namespace Patchover.Core.Execute;

public sealed class ExecutionReport
{
    public required string Source { get; init; }
    public required string Target { get; init; }
    public string? BackupVersion { get; init; }
    public string? BackupDirectory { get; init; }
    public List<string> Succeeded { get; } = [];
    public List<string> Skipped { get; } = [];
    public List<string> Warnings { get; } = [];
    public string Status { get; set; } = "success";
    public string? Error { get; set; }
}
