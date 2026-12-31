using CommunityToolkit.Mvvm.ComponentModel;

namespace Patchover.App;

public sealed class UiStrings : ObservableObject
{
    public static UiStrings Current { get; } = new();

    public const string AppName = "Patchover";
    public const string AboutVersion = "0.2.0";
    public const string License = "GPL-3.0-or-later";
    public const string RepoOwner = "Torres999";
    public const string RepoName = "Patchover";
    public const string RepoUrl = "https://github.com/Torres999/Patchover";
    public const string RepoLabel = "github.com/Torres999/Patchover";
    public const string StarRepo = "Star";

    public static readonly string[] LanguageOptions = ["简体中文", "English"];

    private bool _english;

    public event Action? LanguageChanged;

    public bool IsEnglish => _english;

    public string Language
    {
        get => _english ? "English" : "简体中文";
        set => SetLanguage(string.Equals(value, "English", StringComparison.Ordinal));
    }

    public string NavSync => T("同步", "Sync");
    public string NavBackups => T("历史记录", "History");
    public string NavIgnore => T("忽略规则", "Ignore");
    public string NavAbout => T("设置", "Settings");
    public string Compare => T("比较差异", "Compare");
    public string Recent => T("本次比较", "This comparison");
    public string Search => T("搜索路径", "Search path");
    public string Confirm => T("确认执行", "Confirm");
    public string Back => T("返回", "Back");
    public string Cancel => T("取消", "Cancel");
    public string Execute => T("开始覆盖", "Overwrite");
    public string ExportReport => T("导出报告", "Export report");
    public string OpenBackup => OperatingSystem.IsWindows()
        ? T("在资源管理器中显示", "Show in Explorer")
        : T("在 Finder 中显示", "Show in Finder");
    public string Retry => T("重新比较", "Compare again");
    public string AboutTagline => T("将新文件夹中的内容覆盖到旧文件夹。", "Overwrite the old folder with the contents of the new folder.");
    public string StarHint => T("如果它对你有帮助，欢迎在 GitHub 上点一个 Star。", "If this helps you, a Star on GitHub is welcome.");
    public string NoRestore => T("这里只查看历次覆盖留下的旧文件。需要时请从历史记录目录手动取回。", "This page only shows files kept from earlier overwrites. Copy them back from the history folder if needed.");
    public string LanguageLabel => T("语言", "Language");
    public string NewVersion => T("新版本", "New");
    public string OldVersion => T("旧版本", "Old");
    public string OverlayTo => T("覆盖到", "onto");
    public string PickOrDrop => T("选择或者拖入文件夹", "Choose or drop a folder");
    public string ShowSame => T("显示相同项", "Show identical");
    public string SelectAll => T("全选", "Select all");
    public string SelectNone => T("全不选", "Select none");
    public string Kind => T("类型", "Type");
    public string Path => T("路径", "Path");
    public string Size => T("大小", "Size");
    public string Added => T("新增", "Added");
    public string Overwrite => T("覆盖", "Overwrite");
    public string WriteSize => T("写入量", "Write size");
    public string OldFileLocation => T("旧文件位置", "Previous files");
    public string Written => T("已写入", "Written");
    public string Skipped => T("已跳过", "Skipped");
    public string TargetFolder => T("目标文件夹", "Target folder");
    public string Choose => T("选择", "Choose");
    public string ChooseTargetForVersions => T("选择目标文件夹后显示版本。", "Choose a target folder to see versions.");
    public string ChooseVersionForFiles => T("选择版本后显示文件。", "Choose a version to see files.");
    public string BuiltInIgnore => T("内置忽略", "Built-in ignore");
    public string CustomIgnoreHint => T("自定义规则只在本次运行中有效，不会写入磁盘。", "Custom rules apply only to this session and are not saved.");
    public string NewRule => T("新增规则", "New rule");
    public string Add => T("加入", "Add");
    public string Apply => T("应用", "Apply");
    public string OneRulePerLine => T("每行一条规则", "One rule per line");
    public string OverwriteFlow => T("覆盖流程", "Overwrite steps");
    public string FlowStep1 => T("选择新文件夹和旧文件夹。", "Choose the new folder and the old folder.");
    public string FlowStep2 => T("比较并列出两个文件夹的差异。", "Compare the two folders and list the differences.");
    public string FlowStep3 => T("确认后，只更新有变化的文件。", "After confirmation, only changed files are updated.");
    public string FileRules => T("文件规则", "File rules");
    public string RuleStep1 => T("旧文件夹中多出的文件予以保留。", "Extra files in the old folder are kept.");
    public string RuleStep2 => T("被替换的旧文件先移入历史记录保存。", "Replaced files are moved into history first.");
    public string RuleStep3 => T("软件不提供自动还原。如需取回，请在历史记录中手动复制。", "There is no automatic restore. Copy files back from history if needed.");
    public string Version => T("版本", "Version");
    public string LicenseLabel => T("许可证", "License");
    public string Repo => T("仓库", "Repository");
    public string HideSidebar => T("隐藏边栏", "Hide sidebar");
    public string ShowSidebar => T("显示边栏", "Show sidebar");
    public string KindAll => T("全部", "All");
    public string KindAdded => T("新增", "Added");
    public string KindModified => T("修改", "Modified");
    public string KindExtra => T("多余", "Extra");
    public string KindConflict => T("类型冲突", "Type conflict");
    public string KindSame => T("相同", "Same");
    public string DiffTitle => T("差异", "Differences");
    public string ConfirmTitle => T("确认覆盖", "Confirm overwrite");
    public string ConfirmDetail => T("确认后才会写入目标。", "Files are written only after confirmation.");
    public string ExecuteTitle => T("正在覆盖", "Overwriting");
    public string ExecuteDetail => T("可以取消。已完成的写入会保留。", "You can cancel. Completed writes are kept.");
    public string PickDetail => T("选择源和目标后比较差异。", "Choose the source and target, then compare.");
    public string EmptyDiff => T("没有比较结果。", "No comparison results.");
    public string SameFolders => T("两个文件夹内容相同，没有需要更新的文件。", "The two folders are identical. Nothing needs to be updated.");
    public string EmptyFilter => T("当前筛选下没有文件。", "No files match the current filter.");
    public string PickSource => T("选择新版本文件夹", "Choose the new folder");
    public string PickTarget => T("选择旧版本文件夹", "Choose the old folder");
    public string PickBackupTarget => T("选择要查看历史记录的目标文件夹", "Choose the target folder whose history you want to view");
    public string StarWorking => T("正在处理 Star…", "Starring…");
    public string StarDone => T("已在 GitHub 上 Star。", "Starred on GitHub.");
    public string StarOpened => T("已打开仓库页面。登录 GitHub 后即可完成 Star。", "Opened the repository page. Sign in to GitHub to finish starring.");
    public string NoBackupToOpen => T("还没有可打开的历史记录。", "There is no history folder to open yet.");
    public string IgnoreApplied => T("忽略规则已用于本次运行。", "Ignore rules are applied for this session.");
    public string CancelledWrite => T("任务已取消。已完成的写入保留，旧文件在备份中。", "The task was cancelled. Completed writes are kept, and previous files are in the backup.");
    public string Cancelled => T("已取消", "Cancelled");
    public string Failed => T("未能完成", "Could not finish");
    public string DoneWithSkips => T("覆盖完成，有文件被跳过", "Overwrite finished, some files were skipped");
    public string SkippedChanged => T("这些文件在执行前发生了变化，没有写入。", "These files changed before writing and were not updated.");
    public string Done => T("覆盖完成", "Overwrite complete");
    public string DoneMoved => T("被覆盖的旧文件已移入历史记录。", "Replaced files were moved into history.");
    public string DoneAddedOnly => T("这次只有新增，没有产生历史记录。", "This run only added files, so no history was created.");
    public string StatusSuccess => T("成功", "Success");
    public string StatusRunning => T("未完成", "Incomplete");
    public string StatusFailed => T("失败", "Failed");
    public string StatusCancelled => T("已取消", "Cancelled");
    public string StatusUnknown => T("无记录", "No record");
    public string FileLabel => T("文件：", "File: ");
    public string HintLabel => T("处理：", "Next: ");
    public string ConflictPrefix => T("类型冲突：", "Type conflict: ");

    public string[] KindFilters => [KindAll, KindAdded, KindModified, KindExtra, KindConflict, KindSame];

    public string DiffSummary(int total, int selected) =>
        T($"共 {total} 项，已勾选 {selected} 项", $"{total} items, {selected} selected");

    public string BackupSummary(string version, int modified, int added) =>
        T($"版本 {version} · 修改 {modified} · 新增 {added}", $"Version {version} · {modified} modified · {added} added");

    public string BackupRowSummary(string status, int modified, int added) =>
        T($"{status} · 修改 {modified} · 新增 {added}", $"{status} · {modified} modified · {added} added");

    public string ConfirmSummary(int added, int overwritten, long bytes, string backup) =>
        T($"新增 {added} 项，覆盖 {overwritten} 项，计划写入 {bytes} 字节。\n备份位置：{backup}",
            $"{added} added, {overwritten} overwritten, {bytes} bytes to write.\nBackup: {backup}");

    public string ConflictItem(string path, int files, long bytes) =>
        T($"{path}（{files} 个文件，{bytes} 字节）", $"{path} ({files} files, {bytes} bytes)");

    public string KindText(Patchover.Core.DiffKind kind) => kind switch
    {
        Patchover.Core.DiffKind.Added => KindAdded,
        Patchover.Core.DiffKind.Modified => KindModified,
        Patchover.Core.DiffKind.Extra => KindExtra,
        Patchover.Core.DiffKind.TypeConflict => KindConflict,
        Patchover.Core.DiffKind.Same => KindSame,
        _ => kind.ToString(),
    };

    public string LocalizeCore(string text)
    {
        if (!_english || string.IsNullOrWhiteSpace(text))
        {
            return text;
        }

        return text
            .Replace("源和目标是同一个文件夹，已拒绝执行。", "Source and target are the same folder. The operation was refused.")
            .Replace("源和目标互相嵌套，已拒绝执行。", "Source and target are nested. The operation was refused.")
            .Replace("目标必须已存在，程序不会自动创建。", "The target must already exist. It will not be created automatically.")
            .Replace("请选择卷内的子目录。", "Choose a folder inside the volume.")
            .Replace("请选择卷内的子目录作为目标。", "Choose a folder inside the volume as the target.")
            .Replace("请检查权限后重试。", "Check permissions and try again.")
            .Replace("请检查路径是否可读。", "Check that the path is readable.")
            .Replace("请选择已存在的文件夹。", "Choose an existing folder.")
            .Replace("请先重命名冲突文件后再同步。", "Rename the conflicting files, then sync again.")
            .Replace("请等待另一个任务结束后再试。", "Wait for the other task to finish, then try again.")
            .Replace("请清理磁盘空间后重试。", "Free up disk space and try again.")
            .Replace("请移走 FIFO、套接字或设备文件后再试。", "Remove FIFO, socket, or device files, then try again.")
            .Replace("不可读的文件或目录会导致整个任务失败。", "Unreadable files or folders fail the whole task.")
            .Replace("无法创建备份时任务会终止。", "The task stops if the backup folder cannot be created.")
            .Replace("请确保目标同级目录可写。", "Make sure the folder next to the target is writable.")
            .Replace("请把目标放在可在同级创建备份目录的位置。", "Place the target where a backup folder can be created beside it.")
            .Replace("任务已取消。", "The task was cancelled.")
            .Replace("一侧是目录，另一侧是文件或符号链接。", "One side is a folder and the other is a file or symbolic link.")
            .Replace("目录名不同，将改为源名称。", "The folder names differ. The source name will be used.")
            .Replace("文件名不同，覆盖后使用源文件名。", "The file names differ. The source file name will be used after overwrite.")
            .Replace("因文件已变化而跳过", "skipped because the file changed")
            .Replace("无法读取文件内容：", "Cannot read file: ")
            .Replace("目标不存在：", "Target does not exist: ")
            .Replace("不支持把卷根目录作为目标：", "A volume root cannot be used as the target: ")
            .Replace("无法读取", "Cannot read ")
            .Replace("不存在：", " does not exist: ")
            .Replace("无法解析", "Cannot resolve ")
            .Replace("不是文件夹：", " is not a folder: ")
            .Replace("路径不存在：", "Path does not exist: ")
            .Replace("路径不是文件夹：", "Path is not a folder: ")
            .Replace("无法解析路径：", "Cannot resolve path: ")
            .Replace("无法读取卷信息：", "Cannot read volume information: ")
            .Replace("无法读取目录：", "Cannot read folder: ")
            .Replace("文件名超过 255 字节：", "File name exceeds 255 bytes: ")
            .Replace("不支持的特殊文件：", "Unsupported special file: ")
            .Replace("扫描过程中文件消失：", "File disappeared during scan: ")
            .Replace("无法获取备份目录上的进程锁，可能已有另一个 Patchover 正在执行。", "Cannot lock the backup folder. Another Patchover task may already be running.")
            .Replace("磁盘空间不足：", "Not enough disk space: ")
            .Replace("无法写入冲突处理后的文件：", "Cannot write the resolved conflict file: ")
            .Replace("无法写入：", "Cannot write: ")
            .Replace("复制后大小不一致：", "Size mismatch after copy: ")
            .Replace("目标路径经过符号链接，已拒绝写入：", "The target path goes through a symbolic link. Write refused: ")
            .Replace("目标父路径不是目录：", "The target parent path is not a folder: ")
            .Replace("无法确定目标的父目录：", "Cannot determine the target parent folder: ")
            .Replace("备份位置与目标不在同一磁盘，无法用改名方式挪走旧文件。", "The backup location is not on the same disk as the target, so old files cannot be moved by rename.")
            .Replace("无法在目标旁边创建备份目录：", "Cannot create a backup folder next to the target: ")
            .Replace("备份目录与目标不在同一磁盘。", "The backup folder is not on the same disk as the target.")
            .Replace("备份目录不可写：", "The backup folder is not writable: ")
            .Replace("备份位置已存在：", "The backup location already exists: ")
            .Replace("删除最旧备份版本", "Failed to delete the oldest backup ")
            .Replace("失败：", " failed: ")
            .Replace("存在仅大小写或 Unicode 规范化后重名的路径，目标卷无法区分：", " has paths that differ only by case or Unicode normalization, which the target volume cannot distinguish: ")
            .Replace("内容涉及应用包", "Contents include the app bundle ")
            .Replace("，同步可能破坏其内部代码签名。", ". Syncing may break its code signature.")
            .Replace("类型冲突 ", "Type conflict ")
            .Replace("：将移走目标侧内容，共 ", ": target contents will be moved, ")
            .Replace(" 个文件，", " files, ")
            .Replace(" 字节。", " bytes.")
            .Replace("需要 ", "need ")
            .Replace("字节，可用 ", " bytes, available ")
            .Replace("字节，还差 ", " bytes, short ")
            .Replace("字节。", " bytes.")
            .Replace("文件：", "File: ")
            .Replace("处理：", "Next: ")
            .Replace("源", "Source")
            .Replace("目标", "Target");
    }

    public void SetLanguage(bool english)
    {
        if (_english == english)
        {
            return;
        }

        _english = english;
        OnPropertyChanged(string.Empty);
        LanguageChanged?.Invoke();
    }

    private string T(string zh, string en) => _english ? en : zh;
}
