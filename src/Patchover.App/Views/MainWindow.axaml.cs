using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Patchover.App.Mac;
using Patchover.App.ViewModels;

namespace Patchover.App.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        ApplyPlatformChrome();
        MacWindowChrome.ApplyGlass(this);
        AddHandler(PointerPressedEvent, OnWindowPointerPressed, RoutingStrategies.Bubble);
    }

    private void ApplyPlatformChrome()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        ExtendClientAreaToDecorationsHint = false;
        ExtendClientAreaTitleBarHeightHint = 0;
        TransparencyLevelHint = [WindowTransparencyLevel.None];
        Background = Avalonia.Media.Brush.Parse("#EAF1FA");
    }

    private void OnWindowPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Handled || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (e.Source is Visual source && IsInteractive(source))
        {
            return;
        }

        BeginMoveDrag(e);
    }

    private static bool IsInteractive(Visual source)
    {
        for (Visual? current = source; current is not null; current = current.GetVisualParent())
        {
            if (current is Button or TextBox or ComboBox or CheckBox or ListBox or ListBoxItem or ScrollBar or ScrollViewer)
            {
                return true;
            }

            if (current is Border border && border.Classes.Contains("dropCanvas"))
            {
                return true;
            }
        }

        return false;
    }

    private MainViewModel Vm => (MainViewModel)DataContext!;

    private async void OnPickSource(object? sender, TappedEventArgs e) =>
        await Vm.BrowseSourceAsync(this);

    private async void OnPickTarget(object? sender, TappedEventArgs e) =>
        await Vm.BrowseTargetAsync(this);

    private async void OnBrowseBackupTarget(object? sender, RoutedEventArgs e) =>
        await Vm.BrowseBackupTargetAsync(this);

    private async void OnExportReport(object? sender, RoutedEventArgs e) =>
        await Vm.ExportReportAsync(this);

    private void OnIgnoreRuleKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Vm.AddIgnoreRuleCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.Contains(DataFormat.File) ? DragDropEffects.Copy : DragDropEffects.None;
    }

    private void OnDropSource(object? sender, DragEventArgs e) => ApplyDrop(true, e);

    private void OnDropTarget(object? sender, DragEventArgs e) => ApplyDrop(false, e);

    private void ApplyDrop(bool source, DragEventArgs e)
    {
        var items = e.DataTransfer.TryGetFiles();
        var folder = items?.OfType<IStorageFolder>().FirstOrDefault() ?? items?.FirstOrDefault();
        var path = folder?.Path.LocalPath;
        if (!string.IsNullOrWhiteSpace(path))
        {
            Vm.SetDroppedPath(source, path);
        }
    }
}
