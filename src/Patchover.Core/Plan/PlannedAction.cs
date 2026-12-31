using Patchover.Core.Compare;

namespace Patchover.Core.Plan;

public enum ActionKind
{
    CreateDirectory,
    AddLeaf,
    OverwriteLeaf,
    ResolveConflict,
}

public sealed class PlannedAction
{
    public required ActionKind Kind { get; init; }
    public required DiffItem Item { get; init; }
    public long WriteBytes { get; init; }
    public int ConflictFileCount { get; init; }
    public long ConflictBytes { get; init; }
}
