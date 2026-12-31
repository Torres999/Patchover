namespace Patchover.Platform;

public static class PlatformFileSystem
{
    public static IFileSystem Create()
    {
        if (OperatingSystem.IsWindows())
        {
            return new WindowsFileSystem();
        }

        if (OperatingSystem.IsMacOS())
        {
            return new UnixFileSystem();
        }

        throw new PlatformNotSupportedException("Patchover 目前支持 macOS 和 Windows。");
    }

    public static void PrepareDelete(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            WindowsFileSystem.ClearReadOnlyTree(path);
        }
    }
}
