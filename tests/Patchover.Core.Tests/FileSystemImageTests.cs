using System.Diagnostics;
using Patchover.Core.Compare;
using Patchover.Core.Sync;
using Xunit;

namespace Patchover.Core.Tests;

public class FileSystemImageTests
{
    [Theory]
    [InlineData("Case-sensitive APFS")]
    [InlineData("APFS")]
    [InlineData("ExFAT")]
    public void SyncWorksOnDiskImage(string fs)
    {
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        var image = Path.Combine(Path.GetTempPath(), "patchover-" + Guid.NewGuid().ToString("N") + ".dmg");
        var mount = Path.Combine(Path.GetTempPath(), "patchover-mnt-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(mount);
        try
        {
            Run("hdiutil", $"create -size 32m -fs \"{fs}\" -volname PATCHOVER -ov \"{image}\"");
            Run("hdiutil", $"attach -nobrowse -mountpoint \"{mount}\" \"{image}\"");
            var source = Path.Combine(mount, "source");
            var target = Path.Combine(mount, "target");
            Directory.CreateDirectory(source);
            Directory.CreateDirectory(target);
            File.WriteAllText(Path.Combine(source, "a.txt"), "new");
            File.WriteAllText(Path.Combine(target, "a.txt"), "old");
            if (fs == "Case-sensitive APFS")
            {
                File.WriteAllText(Path.Combine(source, "Foo.txt"), "s");
                File.WriteAllText(Path.Combine(target, "foo.txt"), "t");
                var preview = new SyncEngine().Preview(new SyncOptions { Source = source, Target = target });
                Assert.Contains(preview.Compare.Items, i => i.RelativePath == "Foo.txt" && i.Kind == DiffKind.Added);
                Assert.Contains(preview.Compare.Items, i => i.RelativePath == "foo.txt" && i.Kind == DiffKind.Extra);
            }

            new SyncEngine().Apply(new SyncOptions { Source = source, Target = target });
            Assert.Equal("new", File.ReadAllText(Path.Combine(target, "a.txt")));
        }
        finally
        {
            try { Run("hdiutil", $"detach \"{mount}\" -force"); } catch { /* ignore */ }
            try { Directory.Delete(mount, true); } catch { /* ignore */ }
            try { File.Delete(image); } catch { /* ignore */ }
        }
    }

    private static void Run(string file, string args)
    {
        var psi = new ProcessStartInfo(file, args)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var process = Process.Start(psi) ?? throw new InvalidOperationException(file);
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(process.StandardError.ReadToEnd());
        }
    }
}
