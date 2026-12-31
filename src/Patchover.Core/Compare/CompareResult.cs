using Patchover.Core.Scan;
using Patchover.Platform;

namespace Patchover.Core.Compare;

public sealed class CompareResult
{
    public required ScanResult Source { get; init; }
    public required ScanResult Target { get; init; }
    public required IReadOnlyList<DiffItem> Items { get; init; }
    public required IReadOnlyList<string> Warnings { get; init; }
    public required VolumeInfo TargetVolume { get; init; }
}
