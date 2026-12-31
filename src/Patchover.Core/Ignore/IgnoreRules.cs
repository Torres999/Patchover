using System.Text;
using System.Text.RegularExpressions;

namespace Patchover.Core.Ignore;

public sealed class IgnoreRules
{
    public static readonly string[] BuiltInDefaults =
    [
        ".DS_Store",
        "._*",
        ".Spotlight-V100",
        ".Trashes",
        ".fseventsd",
        "Thumbs.db",
        "desktop.ini",
        "$RECYCLE.BIN",
        "System Volume Information",
    ];

    private readonly List<Rule> _rules;

    public IgnoreRules(IEnumerable<string> patterns)
    {
        _rules = [];
        foreach (var raw in BuiltInDefaults.Concat([".patchover-tmp-*", ".patchover-rename-*"]).Concat(patterns))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            _rules.Add(Rule.Parse(line));
        }
    }

    public static IgnoreRules Default { get; } = new([]);

    public bool IsIgnored(string relativePath, bool isDirectory)
    {
        var path = Normalize(relativePath);
        if (path.Length == 0)
        {
            return false;
        }

        var ignored = false;
        foreach (var rule in _rules)
        {
            if (rule.Matches(path, isDirectory) || rule.MatchesParentDirectory(path))
            {
                ignored = !rule.Negated;
            }
        }

        return ignored;
    }

    public static string Normalize(string relativePath) =>
        relativePath.Replace('\\', '/').Trim('/');

    private sealed class Rule
    {
        private readonly Regex _regex;
        private readonly bool _directoryOnly;
        private readonly bool _anchored;
        private readonly string _pattern;

        private Rule(string pattern, bool negated, bool directoryOnly, bool anchored, Regex regex)
        {
            _pattern = pattern;
            Negated = negated;
            _directoryOnly = directoryOnly;
            _anchored = anchored;
            _regex = regex;
        }

        public bool Negated { get; }

        public static Rule Parse(string line)
        {
            var negated = false;
            if (line.StartsWith('!'))
            {
                negated = true;
                line = line[1..];
            }

            if (line.StartsWith("\\!") || line.StartsWith("\\#"))
            {
                line = line[1..];
            }

            var directoryOnly = line.EndsWith('/');
            if (directoryOnly)
            {
                line = line.TrimEnd('/');
            }

            var anchored = line.StartsWith('/') || line.Contains('/');
            if (line.StartsWith('/'))
            {
                line = line[1..];
            }

            return new Rule(line, negated, directoryOnly, anchored, GlobToRegex(line, anchored));
        }

        public bool Matches(string path, bool isDirectory)
        {
            if (_directoryOnly && !isDirectory)
            {
                return false;
            }

            if (_regex.IsMatch(path))
            {
                return true;
            }

            if (!_anchored)
            {
                var name = path.Contains('/') ? path[(path.LastIndexOf('/') + 1)..] : path;
                return GlobToRegex(_pattern, anchored: true).IsMatch(name);
            }

            return false;
        }

        public bool MatchesParentDirectory(string path)
        {
            var parts = path.Split('/');
            if (parts.Length < 2)
            {
                return false;
            }

            var prefix = new StringBuilder();
            for (var i = 0; i < parts.Length - 1; i++)
            {
                if (i > 0)
                {
                    prefix.Append('/');
                }

                prefix.Append(parts[i]);
                if (Matches(prefix.ToString(), isDirectory: true))
                {
                    return true;
                }
            }

            return false;
        }

        private static Regex GlobToRegex(string glob, bool anchored)
        {
            var sb = new StringBuilder();
            sb.Append(anchored ? "^" : "(^|/)");
            for (var i = 0; i < glob.Length; i++)
            {
                var c = glob[i];
                if (c == '*' && i + 1 < glob.Length && glob[i + 1] == '*')
                {
                    var skipSlash = i + 2 < glob.Length && glob[i + 2] == '/';
                    sb.Append(".*");
                    i += skipSlash ? 2 : 1;
                    continue;
                }

                sb.Append(c switch
                {
                    '*' => "[^/]*",
                    '?' => "[^/]",
                    '.' => "\\.",
                    '/' => "/",
                    _ => Regex.Escape(c.ToString()),
                });
            }

            sb.Append('$');
            return new Regex(sb.ToString(), RegexOptions.CultureInvariant | RegexOptions.Compiled);
        }
    }
}
