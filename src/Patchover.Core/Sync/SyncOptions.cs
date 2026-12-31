using Patchover.Core.Ignore;

namespace Patchover.Core.Sync;

public sealed class SyncOptions
{
    public required string Source { get; init; }
    public required string Target { get; init; }
    public IgnoreRules Ignore { get; init; } = IgnoreRules.Default;
    public bool IncludeConflicts { get; init; }
}
