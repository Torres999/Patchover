using Patchover.Core.Scan;

namespace Patchover.Core.Compare;

public sealed class DiffItem
{
    public required DiffKind Kind { get; init; }
    public required string RelativePath { get; init; }
    public ScanEntry? Source { get; init; }
    public ScanEntry? Target { get; init; }
    public bool DefaultSelected { get; init; }
    public string? Note { get; init; }
    public long Size => Source?.Snapshot.Size ?? Target?.Snapshot.Size ?? 0;
}
