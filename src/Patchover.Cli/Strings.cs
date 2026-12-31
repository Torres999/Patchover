namespace Patchover.Cli;

internal static class Strings
{
    public const string Usage = """
        用法：
          patchover sync <源> <目标> [--apply] [--yes] [--include-conflicts] [--ignore <规则>] [--json] [--report <路径>]
          patchover backups list <目标> [--json]
          patchover --help

        默认同步只预览。加上 --apply 会重新扫描并在确认后写入。
        """;

    public const string PreviewHeader = "预览（未写入）：";
    public const string ApplyHeader = "执行前预览：";
    public const string ConfirmPrompt = "确认执行以上操作？[y/N] ";
    public const string Cancelled = "已取消，未写入任何文件。";
    public const string NeedYesWithJson = "--json 与 --apply 同时使用时必须加上 --yes。";
    public const string JsonApplyNeedsYes = NeedYesWithJson;
    public const string NoDiff = "没有需要写入的差异。";
    public const string Done = "完成。";
    public const string DoneWithSkips = "完成，但有项目因文件已变化而跳过。";
    public const string HelpHint = "使用 patchover --help 查看用法。";
}
