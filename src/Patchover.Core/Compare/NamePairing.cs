using System.Globalization;
using System.Text;

namespace Patchover.Core.Compare;

public static class NamePairing
{
    public static string Key(string relativePath, bool caseSensitive, bool normalizationInsensitive)
    {
        var parts = relativePath.Split('/');
        for (var i = 0; i < parts.Length; i++)
        {
            var name = parts[i];
            if (normalizationInsensitive)
            {
                name = name.Normalize(NormalizationForm.FormC);
            }

            if (!caseSensitive)
            {
                name = name.ToLowerInvariant();
            }

            parts[i] = name;
        }

        return string.Join('/', parts);
    }

    public static Dictionary<string, T> IndexUnique<T>(
        IEnumerable<T> items,
        Func<T, string> relativePath,
        Func<T, string> display,
        bool caseSensitive,
        bool normalizationInsensitive,
        string side)
    {
        var map = new Dictionary<string, T>(StringComparer.Ordinal);
        var collisions = new List<string>();
        foreach (var item in items)
        {
            var key = Key(relativePath(item), caseSensitive, normalizationInsensitive);
            if (!map.TryAdd(key, item))
            {
                collisions.Add($"{display(map[key])} 与 {display(item)}");
            }
        }

        if (collisions.Count > 0)
        {
            throw new PatchoverException(
                $"{side}存在仅大小写或 Unicode 规范化后重名的路径，目标卷无法区分：{string.Join("；", collisions)}",
                ExitCode.Aborted,
                hint: "请先重命名冲突文件后再同步。");
        }

        return map;
    }
}
