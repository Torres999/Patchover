using Avalonia.Media;
using Patchover.Core.Backup;

namespace Patchover.App.ViewModels;

public sealed class BackupRowViewModel
{
    public BackupRowViewModel(BackupVersionInfo info)
    {
        Version = info.Version;
        Directory = info.Directory;
        StatusKey = info.Manifest?.Status ?? "";
        AddedCount = info.Manifest?.Added.Count ?? 0;
        ModifiedCount = info.Manifest?.Overwritten.Count ?? 0;
        Files = [];
        if (info.Manifest is not null)
        {
            foreach (var file in info.Manifest.Overwritten)
            {
                Files.Add(BackupFileItem.Modified(file.Path, file.Size));
            }

            foreach (var file in info.Manifest.Added)
            {
                Files.Add(BackupFileItem.Added(file.Path, file.Size));
            }
        }
    }

    public string Version { get; }
    public string Directory { get; }
    public string StatusKey { get; }
    public string Status => StatusKey switch
    {
        "success" => UiStrings.Current.StatusSuccess,
        "running" => UiStrings.Current.StatusRunning,
        "failed" => UiStrings.Current.StatusFailed,
        "cancelled" => UiStrings.Current.StatusCancelled,
        _ => UiStrings.Current.StatusUnknown,
    };
    public string Summary => UiStrings.Current.BackupRowSummary(Status, ModifiedCount, AddedCount);
    public int AddedCount { get; }
    public int ModifiedCount { get; }
    public List<BackupFileItem> Files { get; }
}

public sealed class BackupFileItem
{
    private BackupFileItem(string path, long size, bool added, string kindBrush, string badgeBackground)
    {
        Path = path;
        SizeText = FormatSize(size);
        IsAdded = added;
        KindBrush = Brush.Parse(kindBrush);
        BadgeBackground = Brush.Parse(badgeBackground);
    }

    public string Path { get; }
    public string SizeText { get; }
    public bool IsAdded { get; }
    public string KindText => IsAdded ? UiStrings.Current.KindAdded : UiStrings.Current.KindModified;
    public IBrush KindBrush { get; }
    public IBrush BadgeBackground { get; }

    public static BackupFileItem Added(string path, long size) =>
        new(path, size, true, "#248A3D", "#E5F6EA");

    public static BackupFileItem Modified(string path, long size) =>
        new(path, size, false, "#C93400", "#FFF1E6");

    private static string FormatSize(long size) =>
        size < 1024 ? $"{size} B" : size < 1024 * 1024 ? $"{size / 1024.0:0.0} KB" : $"{size / 1024.0 / 1024.0:0.00} MB";
}
