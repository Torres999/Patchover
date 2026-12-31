using System.Runtime.InteropServices;

namespace Patchover.Platform;

public sealed class FileLock : IDisposable
{
    private readonly FileStream _stream;
    private readonly bool _windows;
    private bool _disposed;

    private FileLock(FileStream stream, bool windows)
    {
        _stream = stream;
        _windows = windows;
    }

    public static FileLock Acquire(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            return AcquireWindows(path);
        }

        FileStream stream;
        try
        {
            stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"无法打开锁文件：{path}", ex);
        }

        var fd = stream.SafeFileHandle.DangerousGetHandle().ToInt32();
        if (MacNative.flock(fd, MacNative.LockEx | MacNative.LockNb) != 0)
        {
            var errno = Marshal.GetLastPInvokeError();
            stream.Dispose();
            throw new NativeException(path, "获取文件锁", errno);
        }

        return new FileLock(stream, windows: false);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (!_windows)
        {
            var fd = _stream.SafeFileHandle.DangerousGetHandle().ToInt32();
            MacNative.flock(fd, MacNative.LockUn);
        }

        _stream.Dispose();
    }

    private static FileLock AcquireWindows(string path)
    {
        try
        {
            var stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            return new FileLock(stream, windows: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            var error = ex is UnauthorizedAccessException
                ? Win32Native.ErrorAccessDenied
                : Win32Native.ErrorSharingViolation;
            throw new NativeException(path, "获取文件锁", error);
        }
    }
}
