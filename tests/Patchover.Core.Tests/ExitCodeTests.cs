using Patchover.Core;
using Xunit;

namespace Patchover.Core.Tests;

public class ExitCodeTests
{
    [Fact]
    public void ValuesMatchDesign()
    {
        Assert.Equal(0, (int)ExitCode.Success);
        Assert.Equal(1, (int)ExitCode.CompletedWithSkips);
        Assert.Equal(2, (int)ExitCode.UsageError);
        Assert.Equal(3, (int)ExitCode.Aborted);
    }
}
