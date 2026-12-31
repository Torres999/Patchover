namespace Patchover.Core.Execute;

public sealed class ExecuteProgress
{
    public required int Completed { get; init; }
    public required int Total { get; init; }
    public required string CurrentPath { get; init; }
}
