using Patchover.Platform;

namespace Patchover.Core.Scan;

public sealed class ScanResult
{
    public required string Root { get; init; }
    public required VolumeInfo Volume { get; init; }
    public required IReadOnlyDictionary<string, ScanEntry> Entries { get; init; }
    public required IReadOnlyList<string> Ignored { get; init; }
}
