using Patchover.Core.Compare;
using Patchover.Core.Plan;

namespace Patchover.Core.Sync;

public sealed class PreviewResult
{
    public required CompareResult Compare { get; init; }
    public required SyncPlan Plan { get; init; }
}
