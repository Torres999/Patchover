using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Patchover.Platform;

internal static class Win32Native
{
    public const int ErrorFileNotFound = 2;
    public const int ErrorPathNotFound = 3;
    public const int ErrorAccessDenied = 5;
    public const int ErrorNoMoreFiles = 18;
    public const int ErrorSharingViolation = 32;
    public const int ErrorLockViolation = 33;
    public const int ErrorHandleDiskFull = 39;
    public const int ErrorDiskFull = 112;
    public const int ErrorAlreadyExists = 183;
    public const int ErrorPrivilegeNotHeld = 1314;
    public const int ErrorCantAccessFile = 1920;

    public const uint FileAttributeReadonly = 0x00000001;
    public const uint FileAttributeDirectory = 0x00000010;
    public const uint FileAttributeReparsePoint = 0x00000400;
    public const uint FileAttributeDevice = 0x00000040;

    public const uint IoReparseTagMountPoint = 0xA0000003;
    public const uint IoReparseTagSymlink = 0xA000000C;

    public const uint GenericRead = 0x80000000;
    public const uint FileReadAttributes = 0x0080;
    public const uint FileShareRead = 0x00000001;
    public const uint FileShareWrite = 0x00000002;
    public const uint FileShareDelete = 0x00000004;
    public const uint OpenExisting = 3;
    public const uint FileFlagBackupSemantics = 0x02000000;
    public const uint FileFlagOpenReparsePoint = 0x00200000;
    public const uint FileNameNormalized = 0x0;
    public const uint VolumeNameDos = 0x0;
    public const int FileAttributeTagInfo = 9;
    public const int FileCaseSensitiveInfo = 23;
    public const uint FileCsFlagCaseSensitiveDir = 0x00000001;
    public const uint SymbolicLinkFlagDirectory = 0x1;
    public const uint SymbolicLinkFlagAllowUnprivilegedCreate = 0x2;
    public const uint DriveUnknown = 0;
    public const uint DriveNoRootDir = 1;
    public const uint DriveRemote = 4;
    public const int FormatMessageFromSystem = 0x00001000;
    public const int FormatMessageIgnoreInserts = 0x00000200;
    public static readonly nint InvalidHandleValue = new(-1);

    [StructLayout(LayoutKind.Sequential)]
    public struct FileTime
    {
        public uint DwLowDateTime;
        public uint DwHighDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Win32FileAttributeData
    {
        public uint DwFileAttributes;
        public FileTime FtCreationTime;
        public FileTime FtLastAccessTime;
        public FileTime FtLastWriteTime;
        public uint NFileSizeHigh;
        public uint NFileSizeLow;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ByHandleFileInformation
    {
        public uint DwFileAttributes;
        public FileTime FtCreationTime;
        public FileTime FtLastAccessTime;
        public FileTime FtLastWriteTime;
        public uint DwVolumeSerialNumber;
        public uint NFileSizeHigh;
        public uint NFileSizeLow;
        public uint NNumberOfLinks;
        public uint NFileIndexHigh;
        public uint NFileIndexLow;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FileAttributeTagInfoData
    {
        public uint FileAttributes;
        public uint ReparseTag;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FileCaseSensitiveInfoData
    {
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct Win32FindData
    {
        public uint DwFileAttributes;
        public FileTime FtCreationTime;
        public FileTime FtLastAccessTime;
        public FileTime FtLastWriteTime;
        public uint NFileSizeHigh;
        public uint NFileSizeLow;
        public uint DwReserved0;
        public uint DwReserved1;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string CFileName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)]
        public string CAlternateFileName;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool GetFileAttributesEx(string lpFileName, int fInfoLevelId, out Win32FileAttributeData lpFileInformation);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern SafeFileHandle CreateFile(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        nint lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        nint hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool GetFileInformationByHandle(SafeFileHandle hFile, out ByHandleFileInformation lpFileInformation);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool GetFileInformationByHandleEx(
        SafeFileHandle hFile,
        int fileInformationClass,
        out FileAttributeTagInfoData lpFileInformation,
        uint dwBufferSize);

    [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "GetFileInformationByHandleEx")]
    public static extern bool GetFileCaseSensitiveInfo(
        SafeFileHandle hFile,
        int fileInformationClass,
        out FileCaseSensitiveInfoData lpFileInformation,
        uint dwBufferSize);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern uint GetFinalPathNameByHandle(
        SafeFileHandle hFile,
        StringBuilder lpszFilePath,
        uint cchFilePath,
        uint dwFlags);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern nint FindFirstFile(string lpFileName, out Win32FindData lpFindFileData);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool FindNextFile(nint hFindFile, out Win32FindData lpFindFileData);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool FindClose(nint hFindFile);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool GetVolumeInformation(
        string lpRootPathName,
        StringBuilder lpVolumeNameBuffer,
        int nVolumeNameSize,
        out uint lpVolumeSerialNumber,
        out uint lpMaximumComponentLength,
        out uint lpFileSystemFlags,
        StringBuilder lpFileSystemNameBuffer,
        int nFileSystemNameSize);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool GetDiskFreeSpaceEx(
        string lpDirectoryName,
        out ulong lpFreeBytesAvailable,
        out ulong lpTotalNumberOfBytes,
        out ulong lpTotalNumberOfFreeBytes);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    public static extern uint GetDriveType(string lpRootPathName);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool CreateSymbolicLink(string lpSymlinkFileName, string lpTargetFileName, uint dwFlags);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern uint FormatMessage(
        int dwFlags,
        nint lpSource,
        int dwMessageId,
        int dwLanguageId,
        StringBuilder lpBuffer,
        int nSize,
        nint arguments);

    public static string FormatError(int error)
    {
        var buffer = new StringBuilder(512);
        var length = FormatMessage(
            FormatMessageFromSystem | FormatMessageIgnoreInserts,
            0,
            error,
            0,
            buffer,
            buffer.Capacity,
            0);
        if (length == 0)
        {
            return $"Win32 {error}";
        }

        return buffer.ToString().Trim();
    }

    public static long ToUnixNs(FileTime time)
    {
        var ticks = ((long)time.DwHighDateTime << 32) | time.DwLowDateTime;
        const long epoch = 116444736000000000L;
        if (ticks <= epoch)
        {
            return 0;
        }

        return (ticks - epoch) * 100L;
    }

    public static string NativePath(string path)
    {
        var full = Path.GetFullPath(path);
        if (full.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            return full;
        }

        if (full.StartsWith(@"\\", StringComparison.Ordinal))
        {
            return @"\\?\UNC\" + full[2..];
        }

        return @"\\?\" + full;
    }

    public static string StripNativePrefix(string path)
    {
        if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
        {
            return @"\\" + path[8..];
        }

        if (path.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            return path[4..];
        }

        return path;
    }

    public static bool IsLinkReparse(uint attributes, uint reparseTag) =>
        (attributes & FileAttributeReparsePoint) != 0
        && reparseTag is IoReparseTagSymlink or IoReparseTagMountPoint;
}
