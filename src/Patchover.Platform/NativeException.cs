using System.Runtime.InteropServices;

namespace Patchover.Platform;

public sealed class NativeException : IOException
{
    public NativeException(string path, string operation, int errno)
        : base($"{operation} 失败：{path}（{Describe(errno)}）")
    {
        Path = path;
        Operation = operation;
        Errno = errno;
        if (OperatingSystem.IsWindows())
        {
            IsNoSpace = errno is Win32Native.ErrorHandleDiskFull or Win32Native.ErrorDiskFull;
            IsPermission = errno is Win32Native.ErrorAccessDenied or Win32Native.ErrorPrivilegeNotHeld;
            IsNotFound = errno is Win32Native.ErrorFileNotFound or Win32Native.ErrorPathNotFound;
        }
        else
        {
            IsNoSpace = errno == MacNative.Enospc;
            IsPermission = errno is MacNative.Eacces or MacNative.Eperm;
            IsNotFound = errno == MacNative.Enoent;
        }
    }

    public string Path { get; }
    public string Operation { get; }
    public int Errno { get; }
    public bool IsNoSpace { get; }
    public bool IsPermission { get; }
    public bool IsNotFound { get; }

    public static NativeException FromLastWin32(string path, string operation) =>
        new(path, operation, Marshal.GetLastPInvokeError());

    private static string Describe(int errno)
    {
        if (OperatingSystem.IsWindows())
        {
            return Win32Native.FormatError(errno);
        }

        return MacNative.StrError(errno);
    }
}
