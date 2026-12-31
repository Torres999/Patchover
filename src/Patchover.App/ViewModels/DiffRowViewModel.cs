using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Patchover.Core;
using Patchover.Core.Compare;

namespace Patchover.App.ViewModels;

public partial class DiffRowViewModel : ObservableObject
{
    public DiffRowViewModel(DiffItem item)
    {
        Item = item;
        Path = item.RelativePath;
        Kind = item.Kind;
        KindText = UiStrings.Current.KindText(item.Kind);
        SizeText = FormatSize(item.Size);
        NoteRaw = item.Note ?? "";
        Note = UiStrings.Current.LocalizeCore(NoteRaw);
        CanSelect = item.Kind is DiffKind.Added or DiffKind.Modified or DiffKind.TypeConflict;
        IsSelected = item.DefaultSelected;
        KindBrush = item.Kind switch
        {
            DiffKind.Added => Brush.Parse("#248A3D"),
            DiffKind.Modified => Brush.Parse("#C93400"),
            DiffKind.TypeConflict => Brush.Parse("#FF3B30"),
            DiffKind.Extra => Brush.Parse("#6E6E73"),
            _ => Brush.Parse("#6E6E73"),
        };
    }

    public DiffItem Item { get; }
    public string Path { get; }
    public DiffKind Kind { get; }
    public string KindText { get; private set; }

    public void RefreshLanguage()
    {
        KindText = UiStrings.Current.KindText(Kind);
        Note = UiStrings.Current.LocalizeCore(NoteRaw);
        OnPropertyChanged(nameof(KindText));
        OnPropertyChanged(nameof(Note));
    }
    public string SizeText { get; }
    public string NoteRaw { get; }
    public string Note { get; private set; }
    public bool CanSelect { get; }
    public IBrush KindBrush { get; }

    [ObservableProperty]
    private bool _isSelected;

    private static string FormatSize(long size) =>
        size < 1024 ? $"{size} B" : size < 1024 * 1024 ? $"{size / 1024.0:0.0} KB" : $"{size / 1024.0 / 1024.0:0.00} MB";
}
