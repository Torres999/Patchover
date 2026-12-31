using Patchover.Core.Compare;

namespace Patchover.Core.Plan;

public sealed class SyncPlan
{
    public required CompareResult Compare { get; init; }
    public required IReadOnlyList<PlannedAction> Actions { get; init; }
    public required long WriteBytes { get; init; }
    public required bool HasOverwrite { get; init; }
    public required IReadOnlyList<string> Warnings { get; init; }
}
