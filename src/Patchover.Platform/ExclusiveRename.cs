using System.Runtime.InteropServices;

namespace Patchover.Platform;

public sealed class ExclusiveRename : IExclusiveRename
{
    private const int Enotsup = 45;
    private const int Eopnotsupp = 102;
    private const int Einval = 22;

    public bool TryRename(string source, string destination)
    {
        if (OperatingSystem.IsWindows())
        {
            return TryRenameWindows(source, destination);
        }

        if (MacNative.renamex_np(source, destination, MacNative.RenameExcl) == 0)
        {
            return true;
        }

        var errno = Marshal.GetLastPInvokeError();
        if (errno == MacNative.Eexist)
        {
            return false;
        }

        if (errno is Enotsup or Eopnotsupp or Einval)
        {
            return FallbackExclusiveRename(source, destination);
        }

        throw new NativeException(destination, "独占改名", errno);
    }

    private static bool TryRenameWindows(string source, string destination)
    {
        var fs = PlatformFileSystem.Create();
        if (fs.ExistsNoFollow(destination))
        {
            return false;
        }

        try
        {
            var kind = fs.Lstat(source).Kind;
            var directoryLink = kind == FileKind.SymbolicLink
                && (File.GetAttributes(source) & FileAttributes.Directory) != 0;
            if (kind == FileKind.Directory || directoryLink)
            {
                Directory.Move(source, destination);
            }
            else
            {
                File.Move(source, destination, overwrite: false);
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (fs.ExistsNoFollow(destination))
            {
                return false;
            }

            var error = ex is UnauthorizedAccessException
                ? Win32Native.ErrorAccessDenied
                : Marshal.GetHRForException(ex) & 0xFFFF;
            throw new NativeException(destination, "独占改名", error == 0 ? Win32Native.ErrorAccessDenied : error);
        }
    }

    private static bool FallbackExclusiveRename(string source, string destination)
    {
        var fs = PlatformFileSystem.Create();
        if (fs.ExistsNoFollow(destination))
        {
            return false;
        }

        if (MacNative.rename(source, destination) != 0)
        {
            var errno = Marshal.GetLastPInvokeError();
            if (errno == MacNative.Eexist || fs.ExistsNoFollow(destination))
            {
                return false;
            }

            throw new NativeException(destination, "独占改名", errno);
        }

        return true;
    }
}
