namespace Patchover.Platform;

public sealed class FileSnapshot
{
    public required string Path { get; init; }
    public required FileKind Kind { get; init; }
    public long Size { get; init; }
    public long MtimeNs { get; init; }
    public long CtimeNs { get; init; }
    public int DeviceId { get; init; }
    public ulong FileId { get; init; }
    public ushort Mode { get; init; }
    public string? LinkTarget { get; init; }

    public bool SameIdentity(FileSnapshot other) =>
        Kind == other.Kind
        && Size == other.Size
        && MtimeNs == other.MtimeNs
        && DeviceId == other.DeviceId
        && FileId == other.FileId;
}
