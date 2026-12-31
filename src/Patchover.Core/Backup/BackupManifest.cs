namespace Patchover.Core.Backup;

public sealed class BackupManifest
{
    public string Version { get; set; } = "";
    public string Status { get; set; } = "running";
    public string Source { get; set; } = "";
    public string Target { get; set; } = "";
    public string StartedAt { get; set; } = "";
    public string? FinishedAt { get; set; }
    public List<ManifestFile> Overwritten { get; set; } = [];
    public List<ManifestFile> Added { get; set; } = [];
    public List<ManifestFile> Skipped { get; set; } = [];
}

public sealed class ManifestFile
{
    public string Path { get; set; } = "";
    public long Size { get; set; }
}
