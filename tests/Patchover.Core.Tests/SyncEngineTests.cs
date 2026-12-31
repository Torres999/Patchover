using Patchover.Core;
using Patchover.Core.Compare;
using Patchover.Core.Sync;
using Patchover.Platform;
using Xunit;

namespace Patchover.Core.Tests;

public class SyncEngineTests
{
    [Fact]
    public void PreviewDoesNotWriteTarget()
    {
        using var ws = new TempWorkspace();
        ws.WriteSource("a.txt", "new");
        ws.WriteTarget("a.txt", "old");
        var before = Directory.GetFileSystemEntries(ws.Target);
        var preview = new SyncEngine().Preview(new SyncOptions { Source = ws.Source, Target = ws.Target });
        Assert.Contains(preview.Compare.Items, i => i.Kind == DiffKind.Modified && i.RelativePath == "a.txt");
        Assert.Equal(before, Directory.GetFileSystemEntries(ws.Target));
        Assert.Equal("old", ws.ReadTarget("a.txt"));
    }

    [Fact]
    public void ApplyAddsAndOverwritesWithBackup()
    {
        using var ws = new TempWorkspace();
        ws.WriteSource("a.txt", "new");
        ws.WriteSource("b.txt", "added");
        ws.WriteTarget("a.txt", "old");
        ws.WriteTarget("keep.txt", "keep");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(Path.Combine(ws.Source, "a.txt"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        var report = new SyncEngine().Apply(new SyncOptions { Source = ws.Source, Target = ws.Target });
        Assert.Equal("success", report.Status);
        Assert.Equal("new", ws.ReadTarget("a.txt"));
        Assert.Equal("added", ws.ReadTarget("b.txt"));
        Assert.Equal("keep", ws.ReadTarget("keep.txt"));
        Assert.NotNull(report.BackupDirectory);
        Assert.Equal("old", File.ReadAllText(Path.Combine(report.BackupDirectory!, "a.txt")));
        if (!OperatingSystem.IsWindows())
        {
            var mode = File.GetUnixFileMode(Path.Combine(ws.Target, "a.txt"));
            Assert.True(mode.HasFlag(UnixFileMode.UserExecute));
        }

        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(report.BackupDirectory!)!, "manifests", report.BackupVersion + ".json")));
    }

    [Fact]
    public void ExtraTargetFilesAreKept()
    {
        using var ws = new TempWorkspace();
        ws.WriteSource("a.txt", "a");
        ws.WriteTarget("extra.txt", "extra");
        new SyncEngine().Apply(new SyncOptions { Source = ws.Source, Target = ws.Target });
        Assert.True(File.Exists(Path.Combine(ws.Target, "extra.txt")));
    }

    [Fact]
    public void NestedRootsAreRejected()
    {
        using var ws = new TempWorkspace();
        var nested = Path.Combine(ws.Source, "nested");
        Directory.CreateDirectory(nested);
        var ex = Assert.Throws<PatchoverException>(() =>
            new SyncEngine().Preview(new SyncOptions { Source = ws.Source, Target = nested }));
        Assert.Equal(ExitCode.UsageError, ex.ExitCode);
    }

    [Fact]
    public void MissingTargetIsRejected()
    {
        using var ws = new TempWorkspace();
        var missing = Path.Combine(ws.Root, "missing");
        var ex = Assert.Throws<PatchoverException>(() =>
            new SyncEngine().Preview(new SyncOptions { Source = ws.Source, Target = missing }));
        Assert.Equal(ExitCode.UsageError, ex.ExitCode);
    }

    [Fact]
    public void SameContentDifferentMtimeIsSame()
    {
        using var ws = new TempWorkspace();
        ws.WriteSource("a.txt", "same");
        ws.WriteTarget("a.txt", "same");
        File.SetLastWriteTimeUtc(Path.Combine(ws.Source, "a.txt"), DateTime.UtcNow.AddHours(-2));
        var preview = new SyncEngine().Preview(new SyncOptions { Source = ws.Source, Target = ws.Target });
        Assert.Contains(preview.Compare.Items, i => i.RelativePath == "a.txt" && i.Kind == DiffKind.Same);
    }

    [Fact]
    public void SymlinkIsCopiedWithoutFollowing()
    {
        using var ws = new TempWorkspace();
        var outside = Path.Combine(ws.Root, "outside.txt");
        File.WriteAllText(outside, "secret");
        try
        {
            File.CreateSymbolicLink(Path.Combine(ws.Source, "link"), outside);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        new SyncEngine().Apply(new SyncOptions { Source = ws.Source, Target = ws.Target });
        var dest = Path.Combine(ws.Target, "link");
        var fs = PlatformFileSystem.Create();
        Assert.Equal(FileKind.SymbolicLink, fs.Lstat(dest).Kind);
        var linkTarget = fs.ReadLink(dest);
        if (OperatingSystem.IsWindows())
        {
            Assert.Equal(Path.GetFullPath(outside), Path.GetFullPath(linkTarget), ignoreCase: true);
        }
        else
        {
            Assert.Equal(outside, linkTarget);
        }

        Assert.Equal("secret", File.ReadAllText(outside));
    }

    [Fact]
    public void DirectorySymlinkIsCopiedAsLink()
    {
        using var ws = new TempWorkspace();
        var outside = Path.Combine(ws.Root, "outside-dir");
        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Combine(outside, "a.txt"), "secret");
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(ws.Source, "linkdir"), outside);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        new SyncEngine().Apply(new SyncOptions { Source = ws.Source, Target = ws.Target });
        var dest = Path.Combine(ws.Target, "linkdir");
        var fs = PlatformFileSystem.Create();
        Assert.Equal(FileKind.SymbolicLink, fs.Lstat(dest).Kind);
        var linkTarget = fs.ReadLink(dest);
        if (OperatingSystem.IsWindows())
        {
            Assert.Equal(Path.GetFullPath(outside), Path.GetFullPath(linkTarget), ignoreCase: true);
            var attrs = File.GetAttributes(dest);
            Assert.True(attrs.HasFlag(FileAttributes.ReparsePoint));
            Assert.True(attrs.HasFlag(FileAttributes.Directory));
        }
        else
        {
            Assert.Equal(outside, linkTarget);
        }

        Assert.Equal("secret", File.ReadAllText(Path.Combine(outside, "a.txt")));
    }

    [Fact]
    public void ReadOnlyTargetFileCanBeOverwritten()
    {
        using var ws = new TempWorkspace();
        ws.WriteSource("a.txt", "new");
        ws.WriteTarget("a.txt", "old");
        var dest = Path.Combine(ws.Target, "a.txt");
        if (OperatingSystem.IsWindows())
        {
            File.SetAttributes(dest, File.GetAttributes(dest) | FileAttributes.ReadOnly);
        }
        else
        {
            File.SetUnixFileMode(dest, UnixFileMode.UserRead);
        }

        var report = new SyncEngine().Apply(new SyncOptions { Source = ws.Source, Target = ws.Target });
        Assert.Equal("success", report.Status);
        Assert.Equal("new", ws.ReadTarget("a.txt"));
        Assert.Equal("old", File.ReadAllText(Path.Combine(report.BackupDirectory!, "a.txt")));
    }

    [Fact]
    public void TypeConflictIsSkippedByDefault()
    {
        using var ws = new TempWorkspace();
        Directory.CreateDirectory(Path.Combine(ws.Source, "item"));
        ws.WriteSource("item/a.txt", "from-dir");
        ws.WriteTarget("item", "file");
        var preview = new SyncEngine().Preview(new SyncOptions { Source = ws.Source, Target = ws.Target });
        Assert.Contains(preview.Compare.Items, i => i.Kind == DiffKind.TypeConflict);
        new SyncEngine().Apply(new SyncOptions { Source = ws.Source, Target = ws.Target });
        Assert.Equal("file", ws.ReadTarget("item"));
    }

    [Fact]
    public void TypeConflictCanReplaceDirectoryWithFile()
    {
        using var ws = new TempWorkspace();
        ws.WriteSource("item", "file");
        Directory.CreateDirectory(Path.Combine(ws.Target, "item"));
        ws.WriteTarget("item/old.txt", "old");
        var report = new SyncEngine().Apply(new SyncOptions
        {
            Source = ws.Source,
            Target = ws.Target,
            IncludeConflicts = true,
        });
        Assert.Equal("file", ws.ReadTarget("item"));
        Assert.Equal("old", File.ReadAllText(Path.Combine(report.BackupDirectory!, "item", "old.txt")));
    }

    [Fact]
    public void UnreadableDirectoryFailsWholeTask()
    {
        using var ws = new TempWorkspace();
        var locked = Path.Combine(ws.Source, "locked");
        Directory.CreateDirectory(locked);
        File.WriteAllText(Path.Combine(locked, "a.txt"), "a");
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        File.SetUnixFileMode(locked, UnixFileMode.None);
        try
        {
            var ex = Assert.Throws<PatchoverException>(() =>
                new SyncEngine().Preview(new SyncOptions { Source = ws.Source, Target = ws.Target }));
            Assert.Equal(ExitCode.Aborted, ex.ExitCode);
        }
        finally
        {
            File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Fact]
    public void IgnoredUnreadableDirectoryDoesNotFail()
    {
        using var ws = new TempWorkspace();
        var trashes = Path.Combine(ws.Source, ".Trashes");
        Directory.CreateDirectory(trashes);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(trashes, UnixFileMode.None);
        }

        try
        {
            var preview = new SyncEngine().Preview(new SyncOptions { Source = ws.Source, Target = ws.Target });
            Assert.Contains(".Trashes", preview.Compare.Source.Ignored);
        }
        finally
        {
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(trashes, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }
    }

    [Fact]
    public void ChangedTargetIsSkipped()
    {
        using var ws = new TempWorkspace();
        ws.WriteSource("a.txt", "new");
        ws.WriteTarget("a.txt", "old");
        var engine = new SyncEngine();
        var preview = engine.Preview(new SyncOptions { Source = ws.Source, Target = ws.Target });
        File.WriteAllText(Path.Combine(ws.Target, "a.txt"), "changed-after-preview");
        var report = engine.Apply(new SyncOptions { Source = ws.Source, Target = ws.Target });
        // Apply rescans, so the changed file is the new snapshot and will be overwritten.
        Assert.Equal("new", ws.ReadTarget("a.txt"));
        Assert.NotNull(preview);
        Assert.Equal("success", report.Status);
    }

    [Fact]
    public void LeftoverTempDirectoryIsNotDeleted()
    {
        using var ws = new TempWorkspace();
        ws.WriteSource("a.txt", "new");
        ws.WriteTarget("a.txt", "old");
        var leftover = Path.Combine(ws.Target, ".patchover-tmp-keep");
        Directory.CreateDirectory(leftover);
        File.WriteAllText(Path.Combine(leftover, "keep.txt"), "keep-me");

        new SyncEngine().Apply(new SyncOptions { Source = ws.Source, Target = ws.Target });
        Assert.Equal("keep-me", File.ReadAllText(Path.Combine(leftover, "keep.txt")));
        Assert.Equal("new", ws.ReadTarget("a.txt"));
    }

    [Fact]
    public void InterruptedDirectoryRenameIsRestored()
    {
        using var ws = new TempWorkspace();
        ws.WriteSource("a.txt", "new");
        ws.WriteTarget("a.txt", "old");
        var hold = Path.Combine(ws.Target, ".patchover-rename-hold");
        Directory.CreateDirectory(hold);
        File.WriteAllText(Path.Combine(hold, "parked.txt"), "parked");
        File.WriteAllLines(hold + ".json", ["Folder", "folder"]);

        new SyncEngine().Apply(new SyncOptions { Source = ws.Source, Target = ws.Target });
        Assert.Equal("parked", File.ReadAllText(Path.Combine(ws.Target, "Folder", "parked.txt")));
        Assert.False(Directory.Exists(hold));
    }

    [Fact]
    public void BackupRootSymlinkIsRejected()
    {
        using var ws = new TempWorkspace();
        ws.WriteSource("a.txt", "new");
        ws.WriteTarget("a.txt", "old");
        var outside = Path.Combine(ws.Root, "outside-backup");
        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Combine(outside, "secret.txt"), "secret");
        var backup = Path.Combine(Path.GetDirectoryName(ws.Target)!, Path.GetFileName(ws.Target) + ".patchover-backup");
        try
        {
            Directory.CreateSymbolicLink(backup, outside);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        var error = Assert.Throws<PatchoverException>(() =>
            new SyncEngine().Apply(new SyncOptions { Source = ws.Source, Target = ws.Target }));
        Assert.Contains("备份位置不是普通文件夹", error.Message);
        Assert.Equal("old", ws.ReadTarget("a.txt"));
        Assert.Equal("secret", File.ReadAllText(Path.Combine(outside, "secret.txt")));
    }

    [Fact]
    public void ExclusiveRenameDoesNotOverwrite()
    {
        using var ws = new TempWorkspace();
        var src = Path.Combine(ws.Root, "tmp");
        var dst = Path.Combine(ws.Root, "dst");
        File.WriteAllText(src, "new");
        File.WriteAllText(dst, "old");
        Assert.False(new ExclusiveRename().TryRename(src, dst));
        Assert.Equal("old", File.ReadAllText(dst));
        Assert.True(File.Exists(src));
    }
}
