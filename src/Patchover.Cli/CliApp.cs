using System.Text.Json;
using Patchover.Core;
using Patchover.Core.Compare;
using Patchover.Core.Execute;
using Patchover.Core.Ignore;
using Patchover.Core.Sync;

namespace Patchover.Cli;

public static class CliApp
{
    public static int Run(string[] args, TextReader stdin, TextWriter stdout, TextWriter stderr)
    {
        try
        {
            if (args.Length == 0 || args is ["--help"] or ["-h"] or ["help"])
            {
                stdout.WriteLine(Strings.Usage);
                return (int)ExitCode.Success;
            }

            return args[0] switch
            {
                "sync" => RunSync(args[1..], stdin, stdout, stderr),
                "backups" => RunBackups(args[1..], stdout),
                _ => Usage(stderr, $"未知命令：{args[0]}"),
            };
        }
        catch (PatchoverException ex)
        {
            WriteError(stderr, ex);
            return (int)ex.ExitCode;
        }
        catch (OperationCanceledException)
        {
            stderr.WriteLine("任务已取消。");
            return (int)ExitCode.Aborted;
        }
        catch (Exception ex)
        {
            stderr.WriteLine($"任务失败：{ex.Message}");
            return (int)ExitCode.Aborted;
        }
    }

    private static int RunBackups(string[] args, TextWriter stdout)
    {
        if (args.Length < 2 || args[0] != "list")
        {
            throw new PatchoverException("用法：patchover backups list <目标> [--json]", ExitCode.UsageError);
        }

        var json = args.Skip(2).Contains("--json");
        var engine = new SyncEngine();
        var versions = engine.ListBackups(args[1]);
        if (json)
        {
            stdout.WriteLine(JsonSerializer.Serialize(versions.Select(v => new
            {
                v.Version,
                v.Directory,
                Status = v.Manifest?.Status,
                Overwritten = v.Manifest?.Overwritten.Count ?? 0,
                Added = v.Manifest?.Added.Count ?? 0,
            }), JsonOptions));
            return (int)ExitCode.Success;
        }

        if (versions.Count == 0)
        {
            stdout.WriteLine("没有备份版本。");
            return (int)ExitCode.Success;
        }

        foreach (var version in versions)
        {
            var status = version.Manifest?.Status ?? "unknown";
            var overwritten = version.Manifest?.Overwritten.Count ?? 0;
            var added = version.Manifest?.Added.Count ?? 0;
            stdout.WriteLine($"{version.Version}\t{status}\t覆盖 {overwritten}\t新增 {added}\t{version.Directory}");
        }

        return (int)ExitCode.Success;
    }

    private static int RunSync(string[] args, TextReader stdin, TextWriter stdout, TextWriter stderr)
    {
        if (args.Length < 2)
        {
            return Usage(stderr, "用法：patchover sync <源> <目标> [--apply] [--yes] [--include-conflicts] [--ignore <规则>] [--json] [--report <路径>]");
        }

        var source = args[0];
        var target = args[1];
        var rest = args[2..];
        var apply = false;
        var yes = false;
        var includeConflicts = false;
        var json = false;
        string? reportPath = null;
        var ignore = new List<string>();
        for (var i = 0; i < rest.Length; i++)
        {
            switch (rest[i])
            {
                case "--apply":
                    apply = true;
                    break;
                case "--yes":
                    yes = true;
                    break;
                case "--include-conflicts":
                    includeConflicts = true;
                    break;
                case "--json":
                    json = true;
                    break;
                case "--ignore":
                    if (i + 1 >= rest.Length)
                    {
                        return Usage(stderr, "--ignore 需要规则。");
                    }

                    ignore.Add(rest[++i]);
                    break;
                case "--report":
                    if (i + 1 >= rest.Length)
                    {
                        return Usage(stderr, "--report 需要路径。");
                    }

                    reportPath = rest[++i];
                    break;
                default:
                    return Usage(stderr, $"无法识别的参数：{rest[i]}");
            }
        }

        if (json && apply && !yes)
        {
            return Usage(stderr, Strings.NeedYesWithJson);
        }

        var options = new SyncOptions
        {
            Source = source,
            Target = target,
            Ignore = new IgnoreRules(ignore),
            IncludeConflicts = includeConflicts,
        };

        var engine = new SyncEngine();
        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        var preview = engine.Preview(options);
        if (json && !apply)
        {
            stdout.WriteLine(JsonSerializer.Serialize(ToPreviewDto(preview), JsonOptions));
            MaybeWriteReport(reportPath, ToPreviewDto(preview));
            return (int)ExitCode.Success;
        }

        if (!json)
        {
            WritePreview(stdout, preview, apply ? Strings.ApplyHeader : Strings.PreviewHeader);
        }

        if (!apply)
        {
            MaybeWriteReport(reportPath, ToPreviewDto(preview));
            return (int)ExitCode.Success;
        }

        if (!yes)
        {
            stdout.Write(Strings.ConfirmPrompt);
            var answer = stdin.ReadLine();
            if (!string.Equals(answer, "y", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(answer, "yes", StringComparison.OrdinalIgnoreCase))
            {
                stdout.WriteLine(Strings.Cancelled);
                return (int)ExitCode.Success;
            }
        }

        var report = engine.Apply(options, cts.Token);
        if (json)
        {
            stdout.WriteLine(JsonSerializer.Serialize(ToReportDto(preview, report), JsonOptions));
        }
        else
        {
            WriteReport(stdout, report);
        }

        MaybeWriteReport(reportPath, ToReportDto(preview, report));
        return report.Skipped.Count > 0 ? (int)ExitCode.CompletedWithSkips : (int)ExitCode.Success;
    }

    private static void WritePreview(TextWriter stdout, PreviewResult preview, string header)
    {
        stdout.WriteLine(header);
        stdout.WriteLine($"源：{preview.Compare.Source.Root}");
        stdout.WriteLine($"目标：{preview.Compare.Target.Root}");
        foreach (var warning in preview.Plan.Warnings)
        {
            stdout.WriteLine($"警告：{warning}");
        }

        var visible = preview.Compare.Items.Where(i => i.Kind != DiffKind.Same).ToList();
        if (visible.Count == 0)
        {
            stdout.WriteLine(Strings.NoDiff);
        }

        foreach (var item in visible)
        {
            stdout.WriteLine($"{KindText(item.Kind)}\t{item.RelativePath}\t{item.Size}\t{(item.DefaultSelected || (item.Kind == DiffKind.TypeConflict && preview.Plan.Actions.Any(a => a.Item == item)) ? "将执行" : "不执行")}");
            if (item.Note is not null)
            {
                stdout.WriteLine($"  {item.Note}");
            }
        }

        stdout.WriteLine($"计划写入 {preview.Plan.Actions.Count} 项，共 {preview.Plan.WriteBytes} 字节。");
        if (preview.Compare.Target.Root is { } target)
        {
            var backup = Path.Combine(Path.GetDirectoryName(target)!, Path.GetFileName(target) + ".patchover-backup");
            stdout.WriteLine($"备份位置：{backup}");
        }
    }

    private static void WriteReport(TextWriter stdout, ExecutionReport report)
    {
        stdout.WriteLine(report.Skipped.Count > 0 ? Strings.DoneWithSkips : Strings.Done);
        stdout.WriteLine($"成功 {report.Succeeded.Count}，跳过 {report.Skipped.Count}");
        if (report.BackupDirectory is not null)
        {
            stdout.WriteLine($"备份：{report.BackupDirectory}");
        }

        foreach (var skip in report.Skipped)
        {
            stdout.WriteLine($"跳过：{skip}");
        }

        foreach (var warning in report.Warnings)
        {
            stdout.WriteLine($"警告：{warning}");
        }
    }

    private static object ToPreviewDto(PreviewResult preview) => new
    {
        source = preview.Compare.Source.Root,
        target = preview.Compare.Target.Root,
        warnings = preview.Plan.Warnings,
        writeBytes = preview.Plan.WriteBytes,
        counts = preview.Compare.Items.GroupBy(i => i.Kind.ToString()).ToDictionary(g => g.Key, g => g.Count()),
        items = preview.Compare.Items.Where(i => i.Kind != DiffKind.Same).Select(i => new
        {
            kind = i.Kind.ToString(),
            path = i.RelativePath,
            size = i.Size,
            selected = i.DefaultSelected,
            note = i.Note,
        }),
        ignored = preview.Compare.Source.Ignored.Concat(preview.Compare.Target.Ignored).Distinct(),
    };

    private static object ToReportDto(PreviewResult preview, ExecutionReport report) => new
    {
        preview = ToPreviewDto(preview),
        status = report.Status,
        succeeded = report.Succeeded,
        skipped = report.Skipped,
        warnings = report.Warnings,
        backupVersion = report.BackupVersion,
        backupDirectory = report.BackupDirectory,
        error = report.Error,
    };

    private static void MaybeWriteReport(string? path, object dto)
    {
        if (path is null)
        {
            return;
        }

        File.WriteAllText(path, JsonSerializer.Serialize(dto, JsonOptions));
    }

    private static string KindText(DiffKind kind) => kind switch
    {
        DiffKind.Added => "新增",
        DiffKind.Modified => "修改",
        DiffKind.Extra => "多余",
        DiffKind.TypeConflict => "类型冲突",
        DiffKind.Same => "相同",
        _ => kind.ToString(),
    };

    private static int Usage(TextWriter stderr, string message)
    {
        stderr.WriteLine(message);
        stderr.WriteLine(Strings.HelpHint);
        return (int)ExitCode.UsageError;
    }

    private static void WriteError(TextWriter stderr, PatchoverException ex)
    {
        stderr.WriteLine(ex.Message);
        if (ex.Path is not null)
        {
            stderr.WriteLine($"文件：{ex.Path}");
        }

        if (ex.Hint is not null)
        {
            stderr.WriteLine($"处理：{ex.Hint}");
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
}
