namespace Patchover.Core.Backup;

public sealed class BackupVersionInfo
{
    public required string Version { get; init; }
    public required string Directory { get; init; }
    public BackupManifest? Manifest { get; init; }
}
