namespace Patchover.Core.Tests;

internal sealed class TempWorkspace : IDisposable
{
    public TempWorkspace()
    {
        Root = Path.Combine(Path.GetTempPath(), "patchover-tests", Guid.NewGuid().ToString("N"));
        Source = Path.Combine(Root, "source");
        Target = Path.Combine(Root, "target");
        Directory.CreateDirectory(Source);
        Directory.CreateDirectory(Target);
    }

    public string Root { get; }
    public string Source { get; }
    public string Target { get; }

    public void WriteSource(string relative, string content) => Write(Source, relative, content);
    public void WriteTarget(string relative, string content) => Write(Target, relative, content);

    public string ReadTarget(string relative) => File.ReadAllText(Path.Combine(Target, relative));

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Root))
            {
                Patchover.Platform.PlatformFileSystem.PrepareDelete(Root);
                Directory.Delete(Root, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    private static void Write(string root, string relative, string content)
    {
        var path = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
