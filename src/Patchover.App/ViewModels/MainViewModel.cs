using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Patchover.App;
using Patchover.Core;
using Patchover.Core.Compare;
using Patchover.Core.Execute;
using Patchover.Core.Ignore;
using Patchover.Core.Sync;

namespace Patchover.App.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly SyncEngine _engine = new();
    private CancellationTokenSource? _runCts;
    private PreviewResult? _preview;
    private ExecutionReport? _lastReport;
    private string? _lastResultError;
    private string? _lastError;

    public MainViewModel()
    {
        UiStrings.Current.LanguageChanged += ApplyLanguage;
        ReloadIgnore();
        RefreshChrome();
    }

    public UiStrings Loc => UiStrings.Current;

    public string Language
    {
        get => Loc.Language;
        set
        {
            Loc.Language = value;
            OnPropertyChanged();
        }
    }

    public ObservableCollection<DiffRowViewModel> DiffRows { get; } = [];
    public ObservableCollection<DiffRowViewModel> VisibleRows { get; } = [];
    public ObservableCollection<RecentTaskItem> RecentItems { get; } = [];
    public ObservableCollection<BackupRowViewModel> BackupRows { get; } = [];
    public ObservableCollection<BackupFileItem> BackupFiles { get; } = [];
    public ObservableCollection<string> IgnoreLines { get; } = [];
    public ObservableCollection<string> Warnings { get; } = [];
    public ObservableCollection<string> ResultLines { get; } = [];

    [ObservableProperty] private string _page = "sync";
    [ObservableProperty] private string _syncStep = "pick";
    [ObservableProperty] private string _sourcePath = "";
    [ObservableProperty] private string _targetPath = "";
    [ObservableProperty] private string _pageTitle = "";
    [ObservableProperty] private string _headerDetail = "";
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private string _resultTitle = "";
    [ObservableProperty] private string _resultDetail = "";
    [ObservableProperty] private int _succeededCount;
    [ObservableProperty] private int _skippedCount;
    [ObservableProperty] private string _resultBackup = "";
    [ObservableProperty] private string _errorText = "";
    [ObservableProperty] private string _searchText = "";
    [ObservableProperty] private string _kindFilter = UiStrings.Current.KindAll;
    [ObservableProperty] private bool _showIgnored;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _confirmSummary = "";
    [ObservableProperty] private int _confirmAdded;
    [ObservableProperty] private int _confirmOverwritten;
    [ObservableProperty] private string _confirmBytesText = "";
    [ObservableProperty] private string _confirmConflicts = "";
    [ObservableProperty] private string _backupLocation = "";
    [ObservableProperty] private double _progressValue;
    [ObservableProperty] private string _currentFile = "";
    [ObservableProperty] private string _backupTarget = "";
    [ObservableProperty] private string _newIgnoreRule = "";
    [ObservableProperty] private string _ignoreText = "";
    [ObservableProperty] private BackupRowViewModel? _selectedBackup;
    [ObservableProperty] private string _aboutStarStatus = "";
    [ObservableProperty] private bool _sidebarVisible = true;

    public bool IsSync => Page == "sync";
    public bool IsBackups => Page == "backups";
    public bool IsIgnore => Page == "ignore";
    public bool IsAbout => Page == "about";
    public bool ShowHeader => IsSync && !IsPick;
    public bool ShowPageTitle => IsSync && !IsPick;
    public bool IsPick => IsSync && SyncStep == "pick";
    public bool IsDiff => IsSync && SyncStep == "diff";
    public bool IsConfirm => IsSync && SyncStep == "confirm";
    public bool IsExecute => IsSync && SyncStep == "execute";
    public bool IsResult => IsSync && SyncStep == "result";
    public bool ShowStatus => !string.IsNullOrWhiteSpace(StatusText) && !IsResult;
    public bool HasAboutStarStatus => !string.IsNullOrWhiteSpace(AboutStarStatus);
    public bool HasResultBackup => !string.IsNullOrWhiteSpace(ResultBackup);
    public bool ShowResultBackupAction => IsResult && HasResultBackup;
    public bool HasToolbarActions => IsDiff || IsConfirm || IsExecute || IsResult;
    public bool HasResultLines => ResultLines.Count > 0;
    public bool HasRecent => RecentItems.Count > 0;
    public bool HasBackupFiles => BackupFiles.Count > 0;
    public bool HasBackupRows => BackupRows.Count > 0;
    public bool HasVisibleRows => VisibleRows.Count > 0;
    public string DiffEmptyText
    {
        get
        {
            if (DiffRows.Count == 0)
            {
                return Loc.EmptyDiff;
            }

            if (!ShowIgnored && DiffRows.All(r => r.Kind == DiffKind.Same))
            {
                return Loc.SameFolders;
            }

            return Loc.EmptyFilter;
        }
    }
    public bool HasSelectedBackup => SelectedBackup is not null;
    public string SelectedBackupSummary => SelectedBackup is null
        ? ""
        : Loc.BackupSummary(SelectedBackup.Version, SelectedBackup.ModifiedCount, SelectedBackup.AddedCount);
    public bool HasConfirmConflicts => !string.IsNullOrWhiteSpace(ConfirmConflicts);
    public bool SourceEmpty => string.IsNullOrWhiteSpace(SourcePath);
    public bool TargetEmpty => string.IsNullOrWhiteSpace(TargetPath);
    public bool CanCompare => !IsBusy && !SourceEmpty && !TargetEmpty;
    public Thickness SidebarToggleMargin => OperatingSystem.IsWindows()
        ? new Thickness(12, 0, 0, 0)
        : SidebarVisible ? new Thickness(174, 0, 0, 0) : new Thickness(78, 0, 0, 0);
    public string SidebarToggleTip => SidebarVisible ? Loc.HideSidebar : Loc.ShowSidebar;
    public string SourceDisplay => SourceEmpty ? Loc.PickOrDrop : SourcePath;
    public string TargetDisplay => TargetEmpty ? Loc.PickOrDrop : TargetPath;
    public string SourceTitle => SourceEmpty ? Loc.PickOrDrop : FolderTitle(SourcePath);
    public string TargetTitle => TargetEmpty ? Loc.PickOrDrop : FolderTitle(TargetPath);
    public string SourceSubtitle => SourceEmpty ? "" : SourcePath;
    public string TargetSubtitle => TargetEmpty ? "" : TargetPath;
    public string ProgressText => $"{ProgressValue:0}%";
    public string BuiltInIgnoreText => string.Join("  ", IgnoreRules.BuiltInDefaults);
    public string[] BuiltInIgnoreItems => IgnoreRules.BuiltInDefaults;
    public string[] KindFilters => Loc.KindFilters;

    partial void OnPageChanged(string value)
    {
        OnPropertyChanged(nameof(IsSync));
        OnPropertyChanged(nameof(IsBackups));
        OnPropertyChanged(nameof(IsIgnore));
        OnPropertyChanged(nameof(IsAbout));
        OnPropertyChanged(nameof(ShowHeader));
        OnPropertyChanged(nameof(ShowPageTitle));
        NotifySyncState();
    }

    partial void OnSyncStepChanged(string value) => NotifySyncState();

    partial void OnStatusTextChanged(string value) => OnPropertyChanged(nameof(ShowStatus));

    partial void OnAboutStarStatusChanged(string value) => OnPropertyChanged(nameof(HasAboutStarStatus));

    partial void OnSidebarVisibleChanged(bool value)
    {
        OnPropertyChanged(nameof(SidebarToggleMargin));
        OnPropertyChanged(nameof(SidebarToggleTip));
    }

    [RelayCommand]
    private void ToggleSidebar() => SidebarVisible = !SidebarVisible;

    partial void OnSourcePathChanged(string value)
    {
        OnPropertyChanged(nameof(SourceEmpty));
        OnPropertyChanged(nameof(SourceDisplay));
        OnPropertyChanged(nameof(SourceTitle));
        OnPropertyChanged(nameof(SourceSubtitle));
        OnPropertyChanged(nameof(CanCompare));
    }

    partial void OnTargetPathChanged(string value)
    {
        OnPropertyChanged(nameof(TargetEmpty));
        OnPropertyChanged(nameof(TargetDisplay));
        OnPropertyChanged(nameof(TargetTitle));
        OnPropertyChanged(nameof(TargetSubtitle));
        OnPropertyChanged(nameof(CanCompare));
    }

    private static string FolderTitle(string path)
    {
        var trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var name = Path.GetFileName(trimmed);
        return string.IsNullOrWhiteSpace(name) ? path : name;
    }

    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(CanCompare));

    partial void OnProgressValueChanged(double value) => OnPropertyChanged(nameof(ProgressText));

    partial void OnConfirmConflictsChanged(string value) => OnPropertyChanged(nameof(HasConfirmConflicts));

    private void NotifySyncState()
    {
        OnPropertyChanged(nameof(IsPick));
        OnPropertyChanged(nameof(IsDiff));
        OnPropertyChanged(nameof(IsConfirm));
        OnPropertyChanged(nameof(IsExecute));
        OnPropertyChanged(nameof(IsResult));
        OnPropertyChanged(nameof(ShowStatus));
        OnPropertyChanged(nameof(ShowResultBackupAction));
        OnPropertyChanged(nameof(HasToolbarActions));
        OnPropertyChanged(nameof(ShowHeader));
        OnPropertyChanged(nameof(ShowPageTitle));
    }

    partial void OnSearchTextChanged(string value) => RefreshVisibleRows();
    partial void OnKindFilterChanged(string value) => RefreshVisibleRows();
    partial void OnShowIgnoredChanged(bool value) => RefreshVisibleRows();
    partial void OnBackupTargetChanged(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || !Directory.Exists(value))
        {
            ClearBackups();
            return;
        }

        LoadBackups();
    }

    partial void OnSelectedBackupChanged(BackupRowViewModel? value)
    {
        BackupFiles.Clear();
        if (value is not null)
        {
            foreach (var file in value.Files)
            {
                BackupFiles.Add(file);
            }
        }

        OnPropertyChanged(nameof(HasBackupFiles));
        OnPropertyChanged(nameof(HasSelectedBackup));
        OnPropertyChanged(nameof(SelectedBackupSummary));
    }

    [RelayCommand]
    private void Navigate(string page)
    {
        Page = page;
        StatusText = "";
        RefreshChrome();
    }

    private void RefreshChrome()
    {
        if (Page != "sync")
        {
            HeaderDetail = "";
            PageTitle = "";
            return;
        }

        (PageTitle, HeaderDetail) = SyncStep switch
        {
            "diff" => (Loc.DiffTitle, DiffSummary()),
            "confirm" => (Loc.ConfirmTitle, Loc.ConfirmDetail),
            "execute" => (Loc.ExecuteTitle, Loc.ExecuteDetail),
            "result" => (ResultTitle, ""),
            _ => ("", Loc.PickDetail),
        };
    }

    private string DiffSummary()
    {
        var selected = DiffRows.Count(r => r.IsSelected && r.CanSelect);
        return Loc.DiffSummary(DiffRows.Count, selected);
    }

    public async Task BrowseSourceAsync(Window window) => SourcePath = await PickFolderAsync(window, Loc.PickSource) ?? SourcePath;

    public async Task BrowseTargetAsync(Window window) => TargetPath = await PickFolderAsync(window, Loc.PickTarget) ?? TargetPath;

    public async Task BrowseBackupTargetAsync(Window window)
    {
        var picked = await PickFolderAsync(window, Loc.PickBackupTarget);
        if (string.IsNullOrWhiteSpace(picked))
        {
            return;
        }

        if (string.Equals(BackupTarget, picked, StringComparison.Ordinal))
        {
            LoadBackups();
            return;
        }

        BackupTarget = picked;
    }

    [RelayCommand]
    private async Task CompareAsync()
    {
        await RunBusyAsync(async () =>
        {
            ErrorText = "";
            _lastError = null;
            var options = CurrentOptions();
            _preview = await Task.Run(() => _engine.Preview(options));
            LoadDiff(_preview);
            RememberRecent(_preview.Compare.Source.Root, _preview.Compare.Target.Root);
            SyncStep = "diff";
            RefreshChrome();
        });
    }

    [RelayCommand]
    private void GoConfirm()
    {
        if (_preview is null)
        {
            return;
        }

        var selected = SelectedPaths();
        var plan = new Patchover.Core.Plan.Planner().Plan(_preview.Compare, selected);
        var added = plan.Actions.Count(a => a.Kind is Patchover.Core.Plan.ActionKind.AddLeaf or Patchover.Core.Plan.ActionKind.CreateDirectory);
        var overwritten = plan.Actions.Count(a => a.Kind is Patchover.Core.Plan.ActionKind.OverwriteLeaf or Patchover.Core.Plan.ActionKind.ResolveConflict);
        var conflicts = plan.Actions.Where(a => a.Kind == Patchover.Core.Plan.ActionKind.ResolveConflict).ToList();
        BackupLocation = Path.Combine(Path.GetDirectoryName(_preview.Compare.Target.Root)!, Path.GetFileName(_preview.Compare.Target.Root) + ".patchover-backup");
        ConfirmAdded = added;
        ConfirmOverwritten = overwritten;
        ConfirmBytesText = FormatBytes(plan.WriteBytes);
        ConfirmConflicts = conflicts.Count == 0
            ? ""
            : Loc.ConflictPrefix + string.Join(Loc.IsEnglish ? "; " : "；", conflicts.Select(c => Loc.ConflictItem(c.Item.RelativePath, c.ConflictFileCount, c.ConflictBytes)));
        ConfirmSummary = Loc.ConfirmSummary(added, overwritten, plan.WriteBytes, BackupLocation);

        Warnings.Clear();
        foreach (var warning in plan.Warnings)
        {
            Warnings.Add(Loc.LocalizeCore(warning));
        }

        SyncStep = "confirm";
        RefreshChrome();
    }

    [RelayCommand]
    private async Task ExecuteAsync()
    {
        SyncStep = "execute";
        RefreshChrome();
        ProgressValue = 0;
        CurrentFile = "";
        _runCts = new CancellationTokenSource();
        var selected = SelectedPaths();
        var options = CurrentOptions();
        try
        {
            IsBusy = true;
            var progress = new Progress<ExecuteProgress>(p =>
            {
                CurrentFile = p.CurrentPath;
                ProgressValue = p.Total == 0 ? 100 : p.Completed * 100.0 / p.Total;
            });
            var report = await Task.Run(() => _engine.Apply(options, selected, progress, _runCts.Token));
            ShowResult(report, null);
        }
        catch (OperationCanceledException)
        {
            ShowResult(null, "任务已取消。已完成的写入保留，旧文件在备份中。");
        }
        catch (Exception ex)
        {
            ShowResult(null, RawError(ex));
        }
        finally
        {
            IsBusy = false;
            _runCts.Dispose();
            _runCts = null;
        }
    }

    [RelayCommand]
    private void CancelRun() => _runCts?.Cancel();

    [RelayCommand]
    private void BackToPick()
    {
        SyncStep = "pick";
        ErrorText = "";
        RefreshChrome();
    }

    [RelayCommand]
    private void BackToDiff()
    {
        SyncStep = "diff";
        RefreshChrome();
    }

    [RelayCommand]
    private void SelectVisible()
    {
        foreach (var row in VisibleRows.Where(r => r.CanSelect))
        {
            row.IsSelected = true;
        }

        RefreshChrome();
    }

    [RelayCommand]
    private void ClearVisible()
    {
        foreach (var row in VisibleRows.Where(r => r.CanSelect))
        {
            row.IsSelected = false;
        }

        RefreshChrome();
    }

    [RelayCommand]
    private void UseRecent(RecentTaskItem item)
    {
        SourcePath = item.Source;
        TargetPath = item.Target;
        Page = "sync";
        SyncStep = "pick";
        RefreshChrome();
    }

    private void LoadBackups()
    {
        ClearBackups();
        ErrorText = "";
        try
        {
            foreach (var version in _engine.ListBackups(BackupTarget))
            {
                BackupRows.Add(new BackupRowViewModel(version));
            }

            OnPropertyChanged(nameof(HasBackupRows));
            if (BackupRows.Count > 0)
            {
                SelectedBackup = BackupRows[^1];
            }
        }
        catch (Exception ex)
        {
            _lastError = RawError(ex);
            ErrorText = FormatError(ex);
        }
    }

    private void ClearBackups()
    {
        BackupRows.Clear();
        BackupFiles.Clear();
        SelectedBackup = null;
        OnPropertyChanged(nameof(HasBackupFiles));
        OnPropertyChanged(nameof(HasBackupRows));
        OnPropertyChanged(nameof(HasSelectedBackup));
        OnPropertyChanged(nameof(SelectedBackupSummary));
    }

    [RelayCommand]
    private void OpenRepo() => OpenUrl(UiStrings.RepoUrl);

    [RelayCommand]
    private async Task StarRepoAsync()
    {
        AboutStarStatus = Loc.StarWorking;
        if (await TryStarWithGhAsync())
        {
            AboutStarStatus = Loc.StarDone;
            return;
        }

        OpenUrl(UiStrings.RepoUrl);
        AboutStarStatus = Loc.StarOpened;
    }

    [RelayCommand]
    private void OpenBackupFolder()
    {
        var path = SelectedBackup?.Directory
            ?? (string.IsNullOrWhiteSpace(BackupTarget) ? null : Path.Combine(Path.GetDirectoryName(Path.GetFullPath(BackupTarget))!, Path.GetFileName(Path.GetFullPath(BackupTarget).TrimEnd('/', '\\')) + ".patchover-backup"));
        if (path is null || !Directory.Exists(path) && !Directory.Exists(Path.GetDirectoryName(path)))
        {
            if (!string.IsNullOrWhiteSpace(TargetPath))
            {
                path = Path.Combine(Path.GetDirectoryName(_preview?.Compare.Target.Root ?? TargetPath)!, Path.GetFileName((_preview?.Compare.Target.Root ?? TargetPath).TrimEnd('/', '\\')) + ".patchover-backup");
            }
        }

        if (path is not null && Directory.Exists(path))
        {
            OpenUrl(path);
        }
        else
        {
            ErrorText = Loc.NoBackupToOpen;
        }
    }

    [RelayCommand]
    private void ReloadIgnore()
    {
        IgnoreLines.Clear();
        foreach (var line in IgnoreRules.BuiltInDefaults.Concat(ParseIgnoreLines()))
        {
            IgnoreLines.Add(line);
        }
    }

    [RelayCommand]
    private void SaveIgnore()
    {
        ReloadIgnore();
        StatusText = Loc.IgnoreApplied;
    }

    [RelayCommand]
    private void AddIgnoreRule()
    {
        if (string.IsNullOrWhiteSpace(NewIgnoreRule))
        {
            return;
        }

        IgnoreText = string.IsNullOrWhiteSpace(IgnoreText)
            ? NewIgnoreRule.Trim()
            : IgnoreText.TrimEnd() + Environment.NewLine + NewIgnoreRule.Trim();
        NewIgnoreRule = "";
    }

    public async Task ExportReportAsync(Window window)
    {
        var file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Loc.ExportReport,
            SuggestedFileName = "patchover-report.json",
        });
        if (file is null)
        {
            return;
        }

        var payload = new
        {
            source = SourcePath,
            target = TargetPath,
            lines = ResultLines.ToList(),
            error = ErrorText,
        };
        await File.WriteAllTextAsync(file.Path.LocalPath, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
    }

    public void SetDroppedPath(bool source, string path)
    {
        if (source)
        {
            SourcePath = path;
        }
        else
        {
            TargetPath = path;
        }
    }

    private async Task RunBusyAsync(Func<Task> action)
    {
        try
        {
            IsBusy = true;
            ErrorText = "";
            _lastError = null;
            await action();
        }
        catch (Exception ex)
        {
            _lastError = RawError(ex);
            ErrorText = FormatError(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private SyncOptions CurrentOptions() => new()
    {
        Source = SourcePath,
        Target = TargetPath,
        Ignore = new IgnoreRules(ParseIgnoreLines()),
        IncludeConflicts = false,
    };

    private void LoadDiff(PreviewResult preview)
    {
        DiffRows.Clear();
        Warnings.Clear();
        foreach (var item in preview.Compare.Items)
        {
            var row = new DiffRowViewModel(item);
            row.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(DiffRowViewModel.IsSelected) && IsDiff)
                {
                    HeaderDetail = DiffSummary();
                }
            };
            DiffRows.Add(row);
        }

        foreach (var warning in preview.Plan.Warnings)
        {
            Warnings.Add(Loc.LocalizeCore(warning));
        }

        RefreshVisibleRows();
    }

    private void RefreshVisibleRows()
    {
        VisibleRows.Clear();
        foreach (var row in DiffRows)
        {
            if (!ShowIgnored && row.Kind == DiffKind.Same)
            {
                continue;
            }

            if (KindFilter != Loc.KindAll && row.KindText != KindFilter)
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(SearchText)
                && row.Path.IndexOf(SearchText, StringComparison.OrdinalIgnoreCase) < 0)
            {
                continue;
            }

            VisibleRows.Add(row);
        }

        OnPropertyChanged(nameof(HasVisibleRows));
        OnPropertyChanged(nameof(DiffEmptyText));
    }

    private HashSet<string> SelectedPaths() =>
        DiffRows.Where(r => r.IsSelected && r.CanSelect).Select(r => r.Path).ToHashSet(StringComparer.Ordinal);

    private void ShowResult(ExecutionReport? report, string? error)
    {
        _lastReport = report;
        _lastResultError = error;
        ResultLines.Clear();
        ErrorText = "";
        SucceededCount = report?.Succeeded.Count ?? 0;
        SkippedCount = report?.Skipped.Count ?? 0;
        ResultBackup = report?.BackupDirectory ?? "";
        OnPropertyChanged(nameof(HasResultBackup));

        if (!string.IsNullOrWhiteSpace(error))
        {
            ResultTitle = error.StartsWith("任务已取消", StringComparison.Ordinal)
                ? Loc.Cancelled
                : Loc.Failed;
            ResultDetail = error.StartsWith("任务已取消", StringComparison.Ordinal) ? Loc.CancelledWrite : Loc.LocalizeCore(error);
            ErrorText = "";
        }
        else if (report?.Skipped.Count > 0)
        {
            ResultTitle = Loc.DoneWithSkips;
            ResultDetail = Loc.SkippedChanged;
        }
        else
        {
            ResultTitle = Loc.Done;
            ResultDetail = ResultBackup.Length > 0
                ? Loc.DoneMoved
                : Loc.DoneAddedOnly;
        }

        if (report is not null)
        {
            foreach (var skip in report.Skipped)
            {
                ResultLines.Add(Loc.LocalizeCore(skip));
            }

            foreach (var warning in report.Warnings)
            {
                ResultLines.Add(Loc.LocalizeCore(warning));
            }
        }

        PageTitle = ResultTitle;
        SyncStep = "result";
        OnPropertyChanged(nameof(HasResultLines));
        OnPropertyChanged(nameof(ShowResultBackupAction));
        RefreshChrome();
    }

    private void RememberRecent(string source, string target)
    {
        var existing = RecentItems.FirstOrDefault(item =>
            string.Equals(item.Source, source, StringComparison.Ordinal)
            && string.Equals(item.Target, target, StringComparison.Ordinal));
        if (existing is not null)
        {
            RecentItems.Remove(existing);
        }

        RecentItems.Insert(0, new RecentTaskItem(source, target));
        while (RecentItems.Count > 8)
        {
            RecentItems.RemoveAt(RecentItems.Count - 1);
        }

        OnPropertyChanged(nameof(HasRecent));
    }

    private static string FormatBytes(long size) =>
        size < 1024 ? $"{size} B" : size < 1024 * 1024 ? $"{size / 1024.0:0.0} KB" : $"{size / 1024.0 / 1024.0:0.00} MB";

    private List<string> ParseIgnoreLines() =>
        IgnoreText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    private static async Task<string?> PickFolderAsync(Window window, string title)
    {
        var folders = await window.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
        });
        return folders.Count > 0 ? folders[0].Path.LocalPath : null;
    }

    private static void OpenUrl(string url)
    {
        if (OperatingSystem.IsMacOS())
        {
            Process.Start(new ProcessStartInfo("open", url) { UseShellExecute = false });
            return;
        }

        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    private static async Task<bool> TryStarWithGhAsync()
    {
        foreach (var gh in GhCandidates())
        {
            try
            {
                using var process = Process.Start(new ProcessStartInfo
                {
                    FileName = gh,
                    ArgumentList = { "api", "--method", "PUT", $"user/starred/{UiStrings.RepoOwner}/{UiStrings.RepoName}" },
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                });
                if (process is null)
                {
                    continue;
                }

                await process.WaitForExitAsync();
                if (process.ExitCode == 0)
                {
                    return true;
                }
            }
            catch (Exception)
            {
                // gh is optional; fall back to opening the repository page.
            }
        }

        return false;
    }

    private static IEnumerable<string> GhCandidates()
    {
        yield return "gh";
        yield return "/opt/homebrew/bin/gh";
        yield return "/usr/local/bin/gh";
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(home))
        {
            yield return Path.Combine(home, ".local/bin/gh");
        }

        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!string.IsNullOrWhiteSpace(programFiles))
        {
            yield return Path.Combine(programFiles, "GitHub CLI", "gh.exe");
        }

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localAppData))
        {
            yield return Path.Combine(localAppData, "GitHub CLI", "gh.exe");
        }
    }

    private void ApplyLanguage()
    {
        var selectedKind = KindToFilter(KindFilter);
        foreach (var row in DiffRows)
        {
            row.RefreshLanguage();
        }

        OnPropertyChanged(nameof(KindFilters));
        KindFilter = selectedKind is null ? Loc.KindAll : Loc.KindText(selectedKind.Value);
        OnPropertyChanged(nameof(Language));
        OnPropertyChanged(nameof(SidebarToggleTip));
        OnPropertyChanged(nameof(SourceDisplay));
        OnPropertyChanged(nameof(TargetDisplay));
        OnPropertyChanged(nameof(SourceTitle));
        OnPropertyChanged(nameof(TargetTitle));
        OnPropertyChanged(nameof(DiffEmptyText));
        OnPropertyChanged(nameof(SelectedBackupSummary));
        RefreshVisibleRows();
        RefreshChrome();

        if (!string.IsNullOrWhiteSpace(BackupTarget))
        {
            var selected = SelectedBackup?.Directory;
            LoadBackups();
            if (selected is not null)
            {
                SelectedBackup = BackupRows.FirstOrDefault(row => row.Directory == selected) ?? SelectedBackup;
            }
        }

        if (IsResult)
        {
            ShowResult(_lastReport, _lastResultError);
        }
        else if (!string.IsNullOrWhiteSpace(_lastError))
        {
            ErrorText = Loc.LocalizeCore(_lastError);
        }

        if (!string.IsNullOrWhiteSpace(AboutStarStatus))
        {
            AboutStarStatus = Loc.Language == "English"
                ? AboutStarStatus switch
                {
                    "正在处理 Star…" => Loc.StarWorking,
                    "已在 GitHub 上 Star。" => Loc.StarDone,
                    "已打开仓库页面。登录 GitHub 后即可完成 Star。" => Loc.StarOpened,
                    _ => AboutStarStatus,
                }
                : AboutStarStatus switch
                {
                    "Starring…" => Loc.StarWorking,
                    "Starred on GitHub." => Loc.StarDone,
                    "Opened the repository page. Sign in to GitHub to finish starring." => Loc.StarOpened,
                    _ => AboutStarStatus,
                };
        }

        if (StatusText is "忽略规则已用于本次运行。" or "Ignore rules are applied for this session.")
        {
            StatusText = Loc.IgnoreApplied;
        }
    }

    private Patchover.Core.DiffKind? KindToFilter(string value) => value switch
    {
        "新增" or "Added" => Patchover.Core.DiffKind.Added,
        "修改" or "Modified" => Patchover.Core.DiffKind.Modified,
        "多余" or "Extra" => Patchover.Core.DiffKind.Extra,
        "类型冲突" or "Type conflict" => Patchover.Core.DiffKind.TypeConflict,
        "相同" or "Same" => Patchover.Core.DiffKind.Same,
        _ => null,
    };

    private static string RawError(Exception ex) =>
        ex is PatchoverException patchover
            ? string.Join("\n", new[] { patchover.Message, patchover.Path is null ? null : "文件：" + patchover.Path, patchover.Hint is null ? null : "处理：" + patchover.Hint }.Where(s => s is not null))
            : ex.Message;

    private string FormatError(Exception ex) =>
        ex is PatchoverException patchover
            ? Loc.LocalizeCore(RawError(ex))
            : Loc.LocalizeCore(ex.Message);
}

public sealed record RecentTaskItem(string Source, string Target)
{
    public string Route => $"{ShortName(Source)}  →  {ShortName(Target)}";
    public string Tooltip => $"{Source}\n{Target}";

    private static string ShortName(string path)
    {
        var trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var name = Path.GetFileName(trimmed);
        var parent = Path.GetFileName(Path.GetDirectoryName(trimmed) ?? "");
        if (string.IsNullOrWhiteSpace(name))
        {
            return path;
        }

        return string.IsNullOrWhiteSpace(parent) ? name : parent + "/" + name;
    }
}
