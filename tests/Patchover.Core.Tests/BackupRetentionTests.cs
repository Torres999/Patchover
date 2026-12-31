using Patchover.Core.Sync;
using Xunit;

namespace Patchover.Core.Tests;

public class BackupRetentionTests
{
    [Fact]
    public void KeepsFiveSuccessfulVersions()
    {
        using var ws = new TempWorkspace();
        var engine = new SyncEngine();
        for (var i = 1; i <= 6; i++)
        {
            ws.WriteSource("a.txt", "v" + i);
            if (i == 1)
            {
                ws.WriteTarget("a.txt", "v0");
            }

            engine.Apply(new SyncOptions { Source = ws.Source, Target = ws.Target });
        }

        var versions = engine.ListBackups(ws.Target);
        Assert.Equal(5, versions.Count);
        Assert.Equal("0002", versions[0].Version);
        Assert.Equal("0006", versions[^1].Version);
    }
}
