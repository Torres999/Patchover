using Patchover.Core.Hashing;
using Patchover.Core.Scan;
using Patchover.Platform;

namespace Patchover.Core.Compare;

public sealed class Comparer
{
    public CompareResult Compare(ScanResult source, ScanResult target)
    {
        var warnings = new List<string>();
        EnsureHashes(source);
        EnsureHashes(target);

        var caseSensitive = target.Volume.CaseSensitive;
        var norm = target.Volume.NormalizationInsensitive;
        var sourceMap = NamePairing.IndexUnique(source.Entries.Values, e => e.RelativePath, e => e.RelativePath, caseSensitive, norm, "源");
        var targetMap = NamePairing.IndexUnique(target.Entries.Values, e => e.RelativePath, e => e.RelativePath, caseSensitive, norm, "目标");

        var keys = new HashSet<string>(sourceMap.Keys, StringComparer.Ordinal);
        keys.UnionWith(targetMap.Keys);

        var items = new List<DiffItem>();
        foreach (var key in keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            sourceMap.TryGetValue(key, out var src);
            targetMap.TryGetValue(key, out var dst);
            items.Add(Classify(src, dst));
        }

        AddAppWarnings(source, target, warnings);

        return new CompareResult
        {
            Source = source,
            Target = target,
            Items = items,
            Warnings = warnings,
            TargetVolume = target.Volume,
        };
    }

    public void EnsureHashes(ScanResult scan)
    {
        foreach (var entry in scan.Entries.Values)
        {
            if (entry.IsDirectory)
            {
                continue;
            }

            try
            {
                entry.Hash = ContentHasher.HashFile(entry.AbsolutePath, entry.Snapshot.Kind, entry.Snapshot.LinkTarget);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new PatchoverException($"无法读取文件内容：{entry.AbsolutePath}", ExitCode.Aborted, entry.AbsolutePath, "请检查权限后重试。", ex);
            }
        }
    }

    private static DiffItem Classify(ScanEntry? src, ScanEntry? dst)
    {
        if (src is null && dst is not null)
        {
            return new DiffItem
            {
                Kind = DiffKind.Extra,
                RelativePath = dst.RelativePath,
                Target = dst,
                DefaultSelected = false,
            };
        }

        if (src is not null && dst is null)
        {
            return new DiffItem
            {
                Kind = DiffKind.Added,
                RelativePath = src.RelativePath,
                Source = src,
                DefaultSelected = true,
            };
        }

        if (src is null || dst is null)
        {
            throw new InvalidOperationException("配对结果无效。");
        }

        if (src.IsDirectory != dst.IsDirectory)
        {
            return new DiffItem
            {
                Kind = DiffKind.TypeConflict,
                RelativePath = src.RelativePath,
                Source = src,
                Target = dst,
                DefaultSelected = false,
                Note = "一侧是目录，另一侧是文件或符号链接。",
            };
        }

        if (src.IsDirectory)
        {
            var renamed = !string.Equals(src.Name, dst.Name, StringComparison.Ordinal);
            return new DiffItem
            {
                Kind = renamed ? DiffKind.Modified : DiffKind.Same,
                RelativePath = src.RelativePath,
                Source = src,
                Target = dst,
                DefaultSelected = renamed,
                Note = renamed ? "目录名不同，将改为源名称。" : null,
            };
        }

        var contentSame = src.Snapshot.Kind == dst.Snapshot.Kind
            && src.Snapshot.Size == dst.Snapshot.Size
            && string.Equals(src.Hash, dst.Hash, StringComparison.Ordinal);
        var nameSame = string.Equals(src.Name, dst.Name, StringComparison.Ordinal);
        if (contentSame && nameSame)
        {
            return new DiffItem
            {
                Kind = DiffKind.Same,
                RelativePath = src.RelativePath,
                Source = src,
                Target = dst,
                DefaultSelected = false,
            };
        }

        return new DiffItem
        {
            Kind = DiffKind.Modified,
            RelativePath = src.RelativePath,
            Source = src,
            Target = dst,
            DefaultSelected = true,
            Note = nameSame ? null : "文件名不同，覆盖后使用源文件名。",
        };
    }

    private void AddAppWarnings(ScanResult source, ScanResult target, List<string> warnings)
    {
        var apps = new HashSet<string>(StringComparer.Ordinal);
        CollectApps(source, apps);
        CollectApps(target, apps);
        foreach (var app in apps.OrderBy(a => a, StringComparer.Ordinal))
        {
            warnings.Add($"内容涉及应用包 {app}，同步可能破坏其内部代码签名。");
        }
    }

    private void CollectApps(ScanResult scan, HashSet<string> apps)
    {
        foreach (var entry in scan.Entries.Values)
        {
            if (entry.IsDirectory && entry.Name.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
            {
                apps.Add(entry.RelativePath);
            }

            if (entry.RelativePath.EndsWith("/_CodeSignature/CodeResources", StringComparison.Ordinal)
                || entry.RelativePath == "_CodeSignature/CodeResources")
            {
                var idx = entry.RelativePath.IndexOf("/_CodeSignature/CodeResources", StringComparison.Ordinal);
                apps.Add(idx < 0 ? "." : entry.RelativePath[..idx]);
            }
        }
    }
}
