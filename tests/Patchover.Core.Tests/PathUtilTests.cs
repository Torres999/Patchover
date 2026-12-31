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
}
