using Patchover.Core.Ignore;
using Xunit;

namespace Patchover.Core.Tests;

public class IgnoreRulesTests
{
    [Fact]
    public void DefaultIgnoresMacMetadata()
    {
        var rules = IgnoreRules.Default;
        Assert.True(rules.IsIgnored(".DS_Store", false));
        Assert.True(rules.IsIgnored("dir/.DS_Store", false));
        Assert.True(rules.IsIgnored("._foo", false));
        Assert.True(rules.IsIgnored(".Trashes", true));
        Assert.True(rules.IsIgnored("Thumbs.db", false));
        Assert.True(rules.IsIgnored("desktop.ini", false));
        Assert.True(rules.IsIgnored(".patchover-tmp-abc", false));
        Assert.True(rules.IsIgnored(".patchover-rename-abc", true));
        Assert.False(rules.IsIgnored("readme.txt", false));
    }

    [Fact]
    public void SupportsNegationAndDirectoryRules()
    {
        var rules = new IgnoreRules(["*.log", "!keep.log", "tmp/"]);
        Assert.True(rules.IsIgnored("a.log", false));
        Assert.False(rules.IsIgnored("keep.log", false));
        Assert.True(rules.IsIgnored("tmp", true));
        Assert.True(rules.IsIgnored("tmp/x.txt", false));
    }
}
