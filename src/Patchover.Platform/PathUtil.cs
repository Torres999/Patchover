namespace Patchover.Platform;

public static class PathUtil
{
    public static StringComparison Comparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public static string NormalizeSeparators(string path) =>
        OperatingSystem.IsWindows()
            ? path.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar)
            : path;

    public static string TrimTrailingSeparators(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return path;
        }

        var normalized = NormalizeSeparators(path);
        var root = Path.GetPathRoot(normalized) ?? "";
        var trimmed = normalized.TrimEnd(Path.DirectorySeparatorChar);
        if (trimmed.Length == 0)
        {
            return string.IsNullOrEmpty(root) ? normalized : root;
        }

        var rootTrimmed = root.TrimEnd(Path.DirectorySeparatorChar);
        if (rootTrimmed.Length > 0 && string.Equals(trimmed, rootTrimmed, Comparison))
        {
            return root;
        }

        return trimmed;
    }

    public static bool EqualsPath(string left, string right) =>
        string.Equals(TrimTrailingSeparators(left), TrimTrailingSeparators(right), Comparison);

    public static bool HasUnsafeWindowsName(string name) =>
        IsReservedWindowsName(name)
        || name.EndsWith(' ')
        || name.EndsWith('.');

    public static bool IsReservedWindowsName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        var stem = name.Split('.')[0].TrimEnd(' ');
        return stem.Equals("CON", StringComparison.OrdinalIgnoreCase)
            || stem.Equals("PRN", StringComparison.OrdinalIgnoreCase)
            || stem.Equals("AUX", StringComparison.OrdinalIgnoreCase)
            || stem.Equals("NUL", StringComparison.OrdinalIgnoreCase)
            || IsReservedDevice(stem, "COM")
            || IsReservedDevice(stem, "LPT");
    }

    private static bool IsReservedDevice(string stem, string prefix)
    {
        if (stem.Length != prefix.Length + 1 || !stem.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return stem[^1] is >= '1' and <= '9';
    }

    public static bool IsNested(string parent, string child)
    {
        var parentPath = TrimTrailingSeparators(parent);
        var childPath = TrimTrailingSeparators(child);
        if (EqualsPath(parentPath, childPath))
        {
            return false;
        }

        var prefix = parentPath.EndsWith(Path.DirectorySeparatorChar)
            ? parentPath
            : parentPath + Path.DirectorySeparatorChar;
        return NormalizeSeparators(childPath).StartsWith(NormalizeSeparators(prefix), Comparison);
    }
}
