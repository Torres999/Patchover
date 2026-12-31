using Patchover.Platform;
using Xunit;

namespace Patchover.Core.Tests;

public class PathUtilTests
{
    [Theory]
    [InlineData("CON")]
    [InlineData("nul.txt")]
    [InlineData("COM1")]
    [InlineData("lpt9.log")]
    public void ReservedWindowsNamesAreDetected(string name) =>
        Assert.True(PathUtil.IsReservedWindowsName(name));

    [Theory]
    [InlineData("readme.txt")]
    [InlineData("COM0")]
    [InlineData("COM10")]
    [InlineData("console")]
    public void OrdinaryNamesAreNotReserved(string name) =>
        Assert.False(PathUtil.IsReservedWindowsName(name));

    [Theory]
    [InlineData("file.")]
    [InlineData("file ")]
    [InlineData("CON")]
    public void UnsafeWindowsNamesAreDetected(string name) =>
        Assert.True(PathUtil.HasUnsafeWindowsName(name));

    [Fact]
    public void MacBackslashIsNotTreatedAsSeparator()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        Assert.False(PathUtil.IsNested("/tmp/a", "/tmp/a\\b"));
        Assert.Equal("/tmp/a\\b", PathUtil.NormalizeSeparators("/tmp/a\\b"));
    }
}
