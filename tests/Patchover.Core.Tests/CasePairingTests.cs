using Patchover.Core.Compare;
using Patchover.Core.Sync;
using Xunit;

namespace Patchover.Core.Tests;

public class CasePairingTests
{
    [Fact]
    public void CaseInsensitiveVolumeTreatsDifferentCaseAsModified()
    {
        using var ws = new TempWorkspace();
        var volume = Patchover.Platform.PlatformFileSystem.Create().GetVolumeInfo(ws.Target);
        if (volume.CaseSensitive)
        {
            return;
        }

        ws.WriteSource("foo.txt", "same");
        ws.WriteTarget("Foo.txt", "same");
        var preview = new SyncEngine().Preview(new SyncOptions { Source = ws.Source, Target = ws.Target });
        Assert.Contains(preview.Compare.Items, i => i.Kind == DiffKind.Modified);
        new SyncEngine().Apply(new SyncOptions { Source = ws.Source, Target = ws.Target });
        Assert.True(File.Exists(Path.Combine(ws.Target, "foo.txt")));
        Assert.Equal("same", File.ReadAllText(Path.Combine(ws.Target, "foo.txt")));
    }
}
