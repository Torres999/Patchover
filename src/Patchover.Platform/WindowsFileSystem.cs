using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Patchover.Platform;

public sealed class WindowsFileSystem : IFileSystem
{
    private const ushort SIfdir = 0x4000;
    private const ushort SIfreg = 0x8000;
    private const ushort SIflnk = 0xA000;

    public FileSnapshot Lstat(string path)
    {
        var native = Win32Native.NativePath(path);
        if (!Win32Native.GetFileAttributesEx(native, 0, out var data))
        {
            var error = Marshal.GetLastPInvokeError();
            if (error is Win32Native.ErrorFileNotFound or Win32Native.ErrorPathNotFound)
            {
                return new FileSnapshot { Path = path, Kind = FileKind.Missing };
            }

            throw new NativeException(path, "读取文件信息", error);
        }

        using var handle = OpenNoFollow(native, path, "读取文件信息");
        if (!Win32Native.GetFileInformationByHandle(handle, out var info))
        {
            throw NativeException.FromLastWin32(path, "读取文件信息");
        }

        var reparseTag = 0u;
        if ((info.DwFileAttributes & Win32Native.FileAttributeReparsePoint) != 0)
        {
            if (!Win32Native.GetFileInformationByHandleEx(
                    handle,
                    Win32Native.FileAttributeTagInfo,
                    out var tag,
                    (uint)Marshal.SizeOf<Win32Native.FileAttributeTagInfoData>()))
            {
                throw NativeException.FromLastWin32(path, "读取文件信息");
            }

            reparseTag = tag.ReparseTag;
        }

        var kind = KindFromAttributes(info.DwFileAttributes, reparseTag);
        string? linkTarget = null;
        if (kind == FileKind.SymbolicLink)
        {
            linkTarget = ReadLink(path);
        }

        var size = kind == FileKind.SymbolicLink
            ? Encoding.UTF8.GetByteCount(linkTarget ?? "")
            : ((long)info.NFileSizeHigh << 32) | info.NFileSizeLow;
        var fileId = ((ulong)info.NFileIndexHigh << 32) | info.NFileIndexLow;
        var mode = ModeFrom(kind, info.DwFileAttributes);

        return new FileSnapshot
        {
            Path = path,
            Kind = kind,
            Size = size,
            MtimeNs = Win32Native.ToUnixNs(info.FtLastWriteTime),
            CtimeNs = Win32Native.ToUnixNs(info.FtCreationTime),
            DeviceId = unchecked((int)info.DwVolumeSerialNumber),
            FileId = fileId,
            Mode = mode,
            LinkTarget = linkTarget,
        };
    }

    public bool ExistsNoFollow(string path) => Lstat(path).Kind != FileKind.Missing;

    public string RealPath(string path)
    {
        var native = Win32Native.NativePath(path);
        using var handle = Win32Native.CreateFile(
            native,
            Win32Native.FileReadAttributes,
            Win32Native.FileShareRead | Win32Native.FileShareWrite | Win32Native.FileShareDelete,
            0,
            Win32Native.OpenExisting,
            Win32Native.FileFlagBackupSemantics,
            0);
        if (handle.IsInvalid)
        {
            throw NativeException.FromLastWin32(path, "解析真实路径");
        }

        var buffer = new StringBuilder(512);
        var length = Win32Native.GetFinalPathNameByHandle(
            handle,
            buffer,
            (uint)buffer.Capacity,
            Win32Native.FileNameNormalized | Win32Native.VolumeNameDos);
        if (length == 0)
        {
            throw NativeException.FromLastWin32(path, "解析真实路径");
        }

        if (length >= buffer.Capacity)
        {
            buffer.Capacity = (int)length + 1;
            length = Win32Native.GetFinalPathNameByHandle(
                handle,
                buffer,
                (uint)buffer.Capacity,
                Win32Native.FileNameNormalized | Win32Native.VolumeNameDos);
            if (length == 0)
            {
                throw NativeException.FromLastWin32(path, "解析真实路径");
            }
        }

        return PathUtil.TrimTrailingSeparators(Win32Native.StripNativePrefix(buffer.ToString()));
    }

    public IReadOnlyList<DirectoryEntry> ListDirectory(string path)
    {
        var pattern = Win32Native.NativePath(path).TrimEnd('\\') + @"\*";
        var handle = Win32Native.FindFirstFile(pattern, out var data);
        if (handle == Win32Native.InvalidHandleValue)
        {
            throw NativeException.FromLastWin32(path, "打开目录");
        }

        try
        {
            var entries = new List<DirectoryEntry>();
            do
            {
                var name = data.CFileName;
                if (name is "." or "..")
                {
                    continue;
                }

                entries.Add(new DirectoryEntry(name, KindFromFindData(data)));
            }
            while (Win32Native.FindNextFile(handle, out data));

            var error = Marshal.GetLastPInvokeError();
            if (error != Win32Native.ErrorNoMoreFiles)
            {
                throw new NativeException(path, "读取目录", error);
            }

            return entries;
        }
        finally
        {
            Win32Native.FindClose(handle);
        }
    }

    public VolumeInfo GetVolumeInfo(string path)
    {
        var real = ExistsNoFollow(path) ? RealPath(path) : Path.GetFullPath(path);
        var mount = Path.GetPathRoot(real) ?? real;
        if (!mount.EndsWith(Path.DirectorySeparatorChar))
        {
            mount += Path.DirectorySeparatorChar;
        }

        var volumeName = new StringBuilder(261);
        var fsName = new StringBuilder(261);
        if (!Win32Native.GetVolumeInformation(
                mount,
                volumeName,
                volumeName.Capacity,
                out var serial,
                out _,
                out _,
                fsName,
                fsName.Capacity))
        {
            throw NativeException.FromLastWin32(path, "读取卷信息");
        }

        if (!Win32Native.GetDiskFreeSpaceEx(mount, out var available, out _, out _))
        {
            throw NativeException.FromLastWin32(path, "读取卷信息");
        }

        var driveType = Win32Native.GetDriveType(mount);
        var local = driveType is not (Win32Native.DriveRemote or Win32Native.DriveUnknown or Win32Native.DriveNoRootDir);
        var type = fsName.ToString();
        var typeKey = type.ToLowerInvariant();
        var snapshot = Lstat(real);
        var caseSensitive = IsCaseSensitive(real);
        var cache = local && typeKey is "ntfs" or "refs";

        return new VolumeInfo
        {
            MountPoint = mount,
            FileSystemType = type,
            IsLocal = local,
            CaseSensitive = caseSensitive,
            NormalizationInsensitive = false,
            SupportsHashCache = cache,
            DeviceId = snapshot.Kind == FileKind.Missing ? unchecked((int)serial) : snapshot.DeviceId,
            VolumeId = $"{serial:x8}:{mount}",
            AvailableBytes = available > long.MaxValue ? long.MaxValue : (long)available,
        };
    }

    public bool IsVolumeRoot(string realPath)
    {
        var trimmed = PathUtil.TrimTrailingSeparators(realPath);
        var root = Path.GetPathRoot(trimmed);
        return !string.IsNullOrEmpty(root) && PathUtil.EqualsPath(trimmed, root);
    }

    public void Rename(string from, string to)
    {
        try
        {
            if (ShouldMoveAsDirectory(from))
            {
                Directory.Move(from, to);
            }
            else
            {
                File.Move(from, to);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw Wrap(from, "改名", ex);
        }
    }

    public void Unlink(string path)
    {
        var snap = Lstat(path);
        if (snap.Kind == FileKind.Missing)
        {
            return;
        }

        try
        {
            ClearReadOnly(path);
            if (snap.Kind == FileKind.Directory)
            {
                Directory.Delete(path);
                return;
            }

            if (snap.Kind == FileKind.SymbolicLink && IsDirectoryLink(path))
            {
                Directory.Delete(path);
                return;
            }

            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw Wrap(path, "删除临时文件", ex);
        }
    }

    public string ReadLink(string path)
    {
        try
        {
            var target = new FileInfo(path).LinkTarget ?? new DirectoryInfo(path).LinkTarget;
            if (string.IsNullOrEmpty(target))
            {
                throw new NativeException(path, "读取符号链接", Win32Native.ErrorCantAccessFile);
            }

            return StripLinkPrefix(target);
        }
        catch (NativeException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw Wrap(path, "读取符号链接", ex);
        }
    }

    public void CreateSymlink(string target, string path, bool directory)
    {
        var flags = Win32Native.SymbolicLinkFlagAllowUnprivilegedCreate;
        if (directory || TargetLooksLikeDirectory(target, path))
        {
            flags |= Win32Native.SymbolicLinkFlagDirectory;
        }

        if (!Win32Native.CreateSymbolicLink(Win32Native.NativePath(path), target, flags))
        {
            throw NativeException.FromLastWin32(path, "创建符号链接");
        }
    }

    public void SetMode(string path, ushort mode, bool noFollow)
    {
        _ = noFollow;
        var snap = Lstat(path);
        if (snap.Kind is FileKind.Missing or FileKind.Directory or FileKind.SymbolicLink)
        {
            return;
        }

        try
        {
            var attributes = File.GetAttributes(path);
            var writable = (mode & 0x80) != 0;
            attributes = writable
                ? attributes & ~FileAttributes.ReadOnly
                : attributes | FileAttributes.ReadOnly;
            File.SetAttributes(path, attributes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw Wrap(path, "设置权限", ex);
        }
    }

    public void SetMtime(string path, long mtimeNs)
    {
        try
        {
            var utc = DateTime.UnixEpoch.AddTicks(mtimeNs / 100);
            var snap = Lstat(path);
            if (snap.Kind == FileKind.Directory)
            {
                Directory.SetLastWriteTimeUtc(path, utc);
            }
            else
            {
                File.SetLastWriteTimeUtc(path, utc);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentOutOfRangeException)
        {
            throw Wrap(path, "设置修改时间", ex);
        }
    }

    public IReadOnlyDictionary<string, byte[]> ReadXattrs(string path)
    {
        _ = path;
        return new Dictionary<string, byte[]>();
    }

    public void WriteXattrs(string path, IReadOnlyDictionary<string, byte[]> attrs)
    {
        _ = path;
        _ = attrs;
    }

    public void CopyMetadata(string source, string destination, FileKind kind)
    {
        var snap = Lstat(source);
        if (kind != FileKind.SymbolicLink)
        {
            SetMode(destination, snap.Mode, noFollow: false);
        }

        if (kind == FileKind.RegularFile)
        {
            SetMtime(destination, snap.MtimeNs);
        }
    }

    private static SafeFileHandle OpenNoFollow(string native, string path, string operation)
    {
        var handle = Win32Native.CreateFile(
            native,
            Win32Native.FileReadAttributes,
            Win32Native.FileShareRead | Win32Native.FileShareWrite | Win32Native.FileShareDelete,
            0,
            Win32Native.OpenExisting,
            Win32Native.FileFlagBackupSemantics | Win32Native.FileFlagOpenReparsePoint,
            0);
        if (handle.IsInvalid)
        {
            throw NativeException.FromLastWin32(path, operation);
        }

        return handle;
    }

    private bool IsCaseSensitive(string path)
    {
        try
        {
            using var handle = OpenNoFollow(Win32Native.NativePath(path), path, "读取卷信息");
            if (Win32Native.GetFileCaseSensitiveInfo(
                    handle,
                    Win32Native.FileCaseSensitiveInfo,
                    out var info,
                    (uint)Marshal.SizeOf<Win32Native.FileCaseSensitiveInfoData>()))
            {
                return (info.Flags & Win32Native.FileCsFlagCaseSensitiveDir) != 0;
            }
        }
        catch (NativeException)
        {
            // Older volumes do not expose per-directory case flags.
        }

        return false;
    }

    private static FileKind KindFromAttributes(uint attributes, uint reparseTag)
    {
        if (Win32Native.IsLinkReparse(attributes, reparseTag))
        {
            return FileKind.SymbolicLink;
        }

        if ((attributes & Win32Native.FileAttributeDirectory) != 0)
        {
            return FileKind.Directory;
        }

        if ((attributes & Win32Native.FileAttributeDevice) != 0)
        {
            return FileKind.Special;
        }

        return FileKind.RegularFile;
    }

    private static FileKind KindFromFindData(Win32Native.Win32FindData data)
    {
        var tag = (data.DwFileAttributes & Win32Native.FileAttributeReparsePoint) != 0 ? data.DwReserved0 : 0;
        return KindFromAttributes(data.DwFileAttributes, tag);
    }

    private static ushort ModeFrom(FileKind kind, uint attributes)
    {
        var readOnly = (attributes & Win32Native.FileAttributeReadonly) != 0;
        return kind switch
        {
            FileKind.Directory => (ushort)(SIfdir | 0x1ED),
            FileKind.SymbolicLink => (ushort)(SIflnk | 0x1FF),
            FileKind.RegularFile => (ushort)(SIfreg | (readOnly ? 0x124 : 0x1A4)),
            _ => 0,
        };
    }

    private bool ShouldMoveAsDirectory(string path)
    {
        var snap = Lstat(path);
        return snap.Kind == FileKind.Directory || (snap.Kind == FileKind.SymbolicLink && IsDirectoryLink(path));
    }

    private static bool IsDirectoryLink(string path)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.Directory) != 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool TargetLooksLikeDirectory(string target, string linkPath)
    {
        try
        {
            var resolved = Path.IsPathRooted(target)
                ? target
                : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(linkPath))!, target));
            return Directory.Exists(resolved);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }

    private static string StripLinkPrefix(string target)
    {
        if (target.StartsWith(@"\??\", StringComparison.Ordinal))
        {
            target = target[4..];
        }

        return Win32Native.StripNativePrefix(target);
    }

    public static void ClearReadOnly(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReadOnly) != 0)
            {
                File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best-effort: the following delete reports the real failure.
        }
    }

    public static void ClearReadOnlyTree(string path)
    {
        if (!Directory.Exists(path))
        {
            if (File.Exists(path))
            {
                ClearReadOnly(path);
            }

            return;
        }

        foreach (var entry in Directory.EnumerateFileSystemEntries(path, "*", SearchOption.AllDirectories))
        {
            ClearReadOnly(entry);
        }

        ClearReadOnly(path);
    }

    private static NativeException Wrap(string path, string operation, Exception ex)
    {
        var error = ex is UnauthorizedAccessException
            ? Win32Native.ErrorAccessDenied
            : Marshal.GetHRForException(ex) & 0xFFFF;
        if (error == 0)
        {
            error = Win32Native.ErrorAccessDenied;
        }

        return new NativeException(path, operation, error);
    }
}
