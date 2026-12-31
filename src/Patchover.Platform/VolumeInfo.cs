namespace Patchover.Platform;

public sealed class VolumeInfo
{
    public required string MountPoint { get; init; }
    public required string FileSystemType { get; init; }
    public required bool IsLocal { get; init; }
    public required bool CaseSensitive { get; init; }
    public required bool NormalizationInsensitive { get; init; }
    public required bool SupportsHashCache { get; init; }
    public required int DeviceId { get; init; }
    public required string VolumeId { get; init; }
    public required long AvailableBytes { get; init; }
}
