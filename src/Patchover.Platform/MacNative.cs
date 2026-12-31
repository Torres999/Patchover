using System.Runtime.InteropServices;
using System.Text;

namespace Patchover.Platform;

internal static class MacNative
{
    public const int AtFdCwd = -2;
    public const uint RenameExcl = 0x00000004;
    public const int LockEx = 2;
    public const int LockNb = 4;
    public const int LockUn = 8;
    public const int MntLocal = 0x00001000;
    public const int PcCaseSensitive = 11;
    public const int XattrNoFollow = 0x0001;
    public const ushort AttrBitMapCount = 5;
    public const uint AttrVolInfo = 0x80000000;
    public const uint AttrVolUuid = 0x00040000;
    public const byte DtUnknown = 0;
    public const byte DtFifo = 1;
    public const byte DtChr = 2;
    public const byte DtDir = 4;
    public const byte DtBlk = 6;
    public const byte DtReg = 8;
    public const byte DtLnk = 10;
    public const byte DtSock = 12;
    public const ushort SIfmt = 0xF000;
    public const ushort SIfifo = 0x1000;
    public const ushort SIfchr = 0x2000;
    public const ushort SIfdir = 0x4000;
    public const ushort SIfblk = 0x6000;
    public const ushort SIfreg = 0x8000;
    public const ushort SIflnk = 0xA000;
    public const ushort SIfsock = 0xC000;
    public const int Eintr = 4;
    public const int Eexist = 17;
    public const int Enoent = 2;
    public const int Eacces = 13;
    public const int Eperm = 1;
    public const int Enospc = 28;
    public const int Ebusy = 16;
    public const int Eagain = 35;

    [StructLayout(LayoutKind.Sequential)]
    public struct Timespec
    {
        public long TvSec;
        public long TvNsec;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Stat
    {
        public int StDev;
        public ushort StMode;
        public ushort StNlink;
        public ulong StIno;
        public uint StUid;
        public uint StGid;
        public int StRdev;
        public Timespec StAtimespec;
        public Timespec StMtimespec;
        public Timespec StCtimespec;
        public Timespec StBirthtimespec;
        public long StSize;
        public long StBlocks;
        public int StBlksize;
        public uint StFlags;
        public uint StGen;
        public int StLspare;
        public long StQspare0;
        public long StQspare1;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Statfs
    {
        public uint FBsize;
        public int FIosize;
        public ulong FBlocks;
        public ulong FBfree;
        public ulong FBavail;
        public ulong FFiles;
        public ulong FFfree;
        public ulong FFsid;
        public uint FOwner;
        public uint FType;
        public uint FFlags;
        public uint FFssubtype;
        public unsafe fixed byte FFstypename[16];
        public unsafe fixed byte FMntonname[1024];
        public unsafe fixed byte FMntfromname[1024];
        public uint FFlagsExt;
        public unsafe fixed uint FReserved[7];
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct AttrList
    {
        public ushort BitmapCount;
        public ushort Reserved;
        public uint CommonAttr;
        public uint VolAttr;
        public uint DirAttr;
        public uint FileAttr;
        public uint ForkAttr;
    }

    [DllImport("libc", SetLastError = true)]
    public static extern int lstat(string path, out Stat buf);

    [DllImport("libc", SetLastError = true)]
    public static extern int statfs(string path, out Statfs buf);

    [DllImport("libc", SetLastError = true)]
    public static extern nint realpath(string path, nint resolved);

    [DllImport("libc", SetLastError = true)]
    public static extern nint opendir(string path);

    [DllImport("libc", SetLastError = true)]
    public static extern nint readdir(nint dirp);

    [DllImport("libc", SetLastError = true)]
    public static extern int closedir(nint dirp);

    [DllImport("libc", SetLastError = true)]
    public static extern int rename(string from, string to);

    [DllImport("libc", SetLastError = true)]
    public static extern int renamex_np(string from, string to, uint flags);

    [DllImport("libc", SetLastError = true)]
    public static extern int open(string path, int flags);

    [DllImport("libc", SetLastError = true)]
    public static extern int close(int fd);

    [DllImport("libc", SetLastError = true)]
    public static extern int flock(int fd, int operation);

    [DllImport("libc", SetLastError = true)]
    public static extern nint readlink(string path, byte[] buf, nuint bufsize);

    [DllImport("libc", SetLastError = true)]
    public static extern int symlink(string target, string path);

    [DllImport("libc", SetLastError = true)]
    public static extern int chmod(string path, ushort mode);

    [DllImport("libc", SetLastError = true)]
    public static extern int lchmod(string path, ushort mode);

    [DllImport("libc", SetLastError = true)]
    public static extern long pathconf(string path, int name);

    [DllImport("libc", SetLastError = true)]
    public static extern nint listxattr(string path, byte[]? namebuf, nuint size, int options);

    [DllImport("libc", SetLastError = true)]
    public static extern nint getxattr(string path, string name, byte[]? value, nuint size, uint position, int options);

    [DllImport("libc", SetLastError = true)]
    public static extern int setxattr(string path, string name, byte[] value, nuint size, uint position, int options);

    [DllImport("libc", SetLastError = true)]
    public static extern int getattrlist(string path, ref AttrList attrList, byte[] attrBuf, nuint attrBufSize, uint options);

    [DllImport("libc", SetLastError = true)]
    public static extern int utimensat(int fd, string path, Timespec[] times, int flag);

    [DllImport("libc", SetLastError = true)]
    public static extern int unlink(string path);

    [DllImport("libc")]
    public static extern nint strerror(int errnum);

    public static string StrError(int errno)
    {
        var ptr = strerror(errno);
        return ptr == 0 ? $"errno {errno}" : Marshal.PtrToStringUTF8(ptr) ?? $"errno {errno}";
    }

    public static string ReadFixedUtf8(ReadOnlySpan<byte> bytes)
    {
        var len = bytes.IndexOf((byte)0);
        if (len < 0)
        {
            len = bytes.Length;
        }

        return Encoding.UTF8.GetString(bytes[..len]);
    }
}
