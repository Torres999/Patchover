namespace Patchover.Platform;

public sealed class NativeException : IOException
{
    public NativeException(string path, string operation, int errno)
        : base($"{operation} 失败：{path}（{MacNative.StrError(errno)}）")
    {
        Path = path;
        Operation = operation;
        Errno = errno;
    }

    public string Path { get; }
    public string Operation { get; }
    public int Errno { get; }
    public bool IsNoSpace => Errno == MacNative.Enospc;
    public bool IsPermission => Errno is MacNative.Eacces or MacNative.Eperm;
    public bool IsNotFound => Errno == MacNative.Enoent;
}
