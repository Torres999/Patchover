using Patchover.Core.Compare;
using Patchover.Platform;

namespace Patchover.Core.Plan;

public sealed class Planner
{
    public SyncPlan Plan(CompareResult compare, bool includeConflicts)
    {
        var selected = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in compare.Items)
        {
            if (item.DefaultSelected || (includeConflicts && item.Kind == DiffKind.TypeConflict))
            {
                selected.Add(item.RelativePath);
            }
        }

        return Plan(compare, selected);
    }

    public SyncPlan Plan(CompareResult compare, IReadOnlySet<string> selectedPaths)
    {
        var blockedPrefixes = new List<string>();
        foreach (var item in compare.Items.Where(i => i.Kind == DiffKind.TypeConflict && !selectedPaths.Contains(i.RelativePath)))
        {
            blockedPrefixes.Add(item.RelativePath);
        }

        var actions = new List<PlannedAction>();
        var warnings = new List<string>(compare.Warnings);

        foreach (var item in compare.Items)
        {
            if (IsBlocked(item.RelativePath, blockedPrefixes))
            {
                continue;
            }

            switch (item.Kind)
            {
                case DiffKind.Added when selectedPaths.Contains(item.RelativePath) && item.Source?.IsDirectory == true:
                    actions.Add(new PlannedAction
                    {
                        Kind = ActionKind.CreateDirectory,
                        Item = item,
                    });
                    break;
                case DiffKind.Added when selectedPaths.Contains(item.RelativePath):
                    actions.Add(new PlannedAction
                    {
                        Kind = ActionKind.AddLeaf,
                        Item = item,
                        WriteBytes = item.Source?.Snapshot.Kind == FileKind.RegularFile ? item.Source.Snapshot.Size : 0,
                    });
                    break;
                case DiffKind.Modified when selectedPaths.Contains(item.RelativePath) && item.Source?.IsDirectory == true:
                    actions.Add(new PlannedAction
                    {
                        Kind = ActionKind.OverwriteLeaf,
                        Item = item,
                    });
                    break;
                case DiffKind.Modified when selectedPaths.Contains(item.RelativePath):
                    actions.Add(new PlannedAction
                    {
                        Kind = ActionKind.OverwriteLeaf,
                        Item = item,
                        WriteBytes = item.Source?.Snapshot.Kind == FileKind.RegularFile ? item.Source.Snapshot.Size : 0,
                    });
                    break;
                case DiffKind.TypeConflict when selectedPaths.Contains(item.RelativePath):
                    var conflict = MeasureConflict(compare, item);
                    actions.Add(new PlannedAction
                    {
                        Kind = ActionKind.ResolveConflict,
                        Item = item,
                        WriteBytes = EstimateConflictWrite(item),
                        ConflictFileCount = conflict.files,
                        ConflictBytes = conflict.bytes,
                    });
                    warnings.Add($"类型冲突 {item.RelativePath}：将移走目标侧内容，共 {conflict.files} 个文件，{conflict.bytes} 字节。");
                    break;
            }
        }

        actions.Sort((a, b) =>
        {
            var depth = Depth(a.Item.RelativePath).CompareTo(Depth(b.Item.RelativePath));
            if (depth != 0)
            {
                return depth;
            }

            return KindOrder(a.Kind).CompareTo(KindOrder(b.Kind));
        });

        return new SyncPlan
        {
            Compare = compare,
            Actions = actions,
            WriteBytes = actions.Sum(a => a.WriteBytes),
            HasOverwrite = actions.Any(a => a.Kind is ActionKind.OverwriteLeaf or ActionKind.ResolveConflict),
            Warnings = warnings,
        };
    }

    private static bool IsBlocked(string path, List<string> prefixes) =>
        prefixes.Any(p => path == p || path.StartsWith(p + "/", StringComparison.Ordinal));

    private static int Depth(string path) => path.Count(c => c == '/');

    private static int KindOrder(ActionKind kind) => kind switch
    {
        ActionKind.CreateDirectory => 0,
        ActionKind.ResolveConflict => 1,
        ActionKind.AddLeaf => 2,
        ActionKind.OverwriteLeaf => 3,
        _ => 9,
    };

    private static (int files, long bytes) MeasureConflict(CompareResult compare, DiffItem item)
    {
        if (item.Target?.IsDirectory == true)
        {
            var prefix = item.Target.RelativePath + "/";
            var files = compare.Target.Entries.Values.Where(e => e.RelativePath.StartsWith(prefix, StringComparison.Ordinal) && e.IsLeaf).ToList();
            return (files.Count, files.Sum(f => f.Snapshot.Size));
        }

        return (1, item.Target?.Snapshot.Size ?? 0);
    }

    private static long EstimateConflictWrite(DiffItem item)
    {
        if (item.Source?.IsDirectory == true)
        {
            return 0;
        }

        return item.Source?.Snapshot.Kind == FileKind.RegularFile ? item.Source.Snapshot.Size : 0;
    }
}
