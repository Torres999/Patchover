using System.Diagnostics;
using Patchover.Core.Sync;
using Xunit;
using Xunit.Abstractions;

namespace Patchover.Core.Tests;

public class BenchmarkTests
{
    private readonly ITestOutputHelper _output;

    public BenchmarkTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void ScanAndCompareOneHundredThousandFiles()
    {
        using var ws = new TempWorkspace();
        for (var i = 0; i < 100_000; i++)
        {
            var dir = Path.Combine(ws.Source, (i / 1000).ToString("D3"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, i.ToString("D6") + ".txt"), "x");
            var targetDir = Path.Combine(ws.Target, (i / 1000).ToString("D3"));
            Directory.CreateDirectory(targetDir);
            File.WriteAllText(Path.Combine(targetDir, i.ToString("D6") + ".txt"), "x");
        }

        var engine = new SyncEngine();
        var sw = Stopwatch.StartNew();
        var preview = engine.Preview(new SyncOptions { Source = ws.Source, Target = ws.Target });
        sw.Stop();
        _output.WriteLine($"100000 files scan+compare: {sw.Elapsed}");
        Assert.Equal(100_000, preview.Compare.Items.Count(i => i.RelativePath.EndsWith(".txt", StringComparison.Ordinal)));
    }
}
