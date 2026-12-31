using Patchover.Cli;
using Patchover.Core;
using Xunit;

namespace Patchover.Core.Tests;

public class CliTests
{
    [Fact]
    public void HelpReturnsSuccess()
    {
        var stdout = new StringWriter();
        var code = CliApp.Run(["--help"], TextReader.Null, stdout, TextWriter.Null);
        Assert.Equal((int)ExitCode.Success, code);
        Assert.Contains("patchover sync", stdout.ToString());
    }

    [Fact]
    public void JsonApplyWithoutYesIsUsageError()
    {
        using var ws = new TempWorkspace();
        var stderr = new StringWriter();
        var code = CliApp.Run(["sync", ws.Source, ws.Target, "--json", "--apply"], TextReader.Null, TextWriter.Null, stderr);
        Assert.Equal((int)ExitCode.UsageError, code);
        Assert.Contains("--yes", stderr.ToString());
    }

    [Fact]
    public void PreviewJsonReportsDiffCount()
    {
        using var ws = new TempWorkspace();
        ws.WriteSource("a.txt", "a");
        var stdout = new StringWriter();
        var code = CliApp.Run(["sync", ws.Source, ws.Target, "--json"], TextReader.Null, stdout, TextWriter.Null);
        Assert.Equal((int)ExitCode.Success, code);
        Assert.Contains("\"Added\": 1", stdout.ToString());
        Assert.False(File.Exists(Path.Combine(ws.Target, "a.txt")));
    }

    [Fact]
    public void ApplyAsksForConfirmation()
    {
        using var ws = new TempWorkspace();
        ws.WriteSource("a.txt", "a");
        var stdout = new StringWriter();
        var code = CliApp.Run(["sync", ws.Source, ws.Target, "--apply"], new StringReader("n\n"), stdout, TextWriter.Null);
        Assert.Equal((int)ExitCode.Success, code);
        Assert.False(File.Exists(Path.Combine(ws.Target, "a.txt")));
    }

}
