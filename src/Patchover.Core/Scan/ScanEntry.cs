using Patchover.Platform;

namespace Patchover.Core.Scan;

public sealed class ScanEntry
{
    public required string RelativePath { get; init; }
    public required string Name { get; init; }
    public required string AbsolutePath { get; init; }
    public required FileSnapshot Snapshot { get; init; }
    public string? Hash { get; set; }
    public bool IsDirectory => Snapshot.Kind == FileKind.Directory;
    public bool IsLeaf => Snapshot.Kind is FileKind.RegularFile or FileKind.SymbolicLink;
}
