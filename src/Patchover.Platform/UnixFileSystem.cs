using System.Runtime.InteropServices;
using System.Text;

namespace Patchover.Platform;

public sealed class UnixFileSystem : IFileSystem
{
    public FileSnapshot Lstat(string path)
    {
        if (MacNative.lstat(path, out var st) != 0)
        {
            var errno = Marshal.GetLastPInvokeError();
            if (errno == MacNative.Enoent)
            {
                return new FileSnapshot { Path = path, Kind = FileKind.Missing };
            }

            throw new NativeException(path, "读取文件信息", errno);
        }

        var kind = KindFromMode(st.StMode);
        string? linkTarget = null;
        if (kind == FileKind.SymbolicLink)
        {
            linkTarget = ReadLink(path);
        }

        return new FileSnapshot
        {
            Path = path,
            Kind = kind,
            Size = kind == FileKind.SymbolicLink ? Encoding.UTF8.GetByteCount(linkTarget ?? "") : st.StSize,
            MtimeNs = ToNs(st.StMtimespec),
            CtimeNs = ToNs(st.StCtimespec),
            DeviceId = st.StDev,
            FileId = st.StIno,
            Mode = st.StMode,
            LinkTarget = linkTarget,
        };
    }

    public bool ExistsNoFollow(string path) => Lstat(path).Kind != FileKind.Missing;

    public string RealPath(string path)
    {
        var ptr = MacNative.realpath(path, 0);
        if (ptr == 0)
        {
            throw new NativeException(path, "解析真实路径", Marshal.GetLastPInvokeError());
        }

        try
        {
            return Marshal.PtrToStringUTF8(ptr) ?? throw new IOException($"无法解析真实路径：{path}");
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }
    }

    public IReadOnlyList<DirectoryEntry> ListDirectory(string path)
    {
        var dir = MacNative.opendir(path);
        if (dir == 0)
        {
            throw new NativeException(path, "打开目录", Marshal.GetLastPInvokeError());
        }

        try
        {
            var entries = new List<DirectoryEntry>();
            while (true)
            {
                Marshal.SetLastPInvokeError(0);
                var ent = MacNative.readdir(dir);
                if (ent == 0)
                {
                    var errno = Marshal.GetLastPInvokeError();
                    if (errno != 0)
                    {
                        throw new NativeException(path, "读取目录", errno);
                    }

                    break;
                }

                var namlen = Marshal.ReadInt16(ent, 18);
                var type = Marshal.ReadByte(ent, 20);
                var namePtr = ent + 21;
                var name = Marshal.PtrToStringUTF8(namePtr, namlen) ?? "";
                if (name is "." or "..")
                {
                    continue;
                }

                entries.Add(new DirectoryEntry(name, KindFromDirent(type)));
            }

            return entries;
        }
        finally
        {
            MacNative.closedir(dir);
        }
    }

    public VolumeInfo GetVolumeInfo(string path)
    {
        if (MacNative.statfs(path, out var fs) != 0)
        {
            throw new NativeException(path, "读取卷信息", Marshal.GetLastPInvokeError());
        }

        string fsType;
        string mount;
        unsafe
        {
            fsType = ReadFixed(fs.FFstypename, 16);
            mount = ReadFixed(fs.FMntonname, 1024);
        }

        var snapshot = Lstat(path);
        var caseSensitive = MacNative.pathconf(path, MacNative.PcCaseSensitive) == 1;
        var local = (fs.FFlags & MacNative.MntLocal) != 0;
        var type = fsType.ToLowerInvariant();
        var cache = local && type is "apfs" or "hfs";
        var normInsensitive = type is "apfs" or "hfs";
        var uuid = TryGetVolumeUuid(path) ?? $"{snapshot.DeviceId:x}:{mount}";
        var available = checked((long)fs.FBavail * fs.FBsize);

        return new VolumeInfo
        {
            MountPoint = mount,
            FileSystemType = fsType,
            IsLocal = local,
            CaseSensitive = caseSensitive,
            NormalizationInsensitive = normInsensitive,
            SupportsHashCache = cache,
            DeviceId = snapshot.DeviceId,
            VolumeId = uuid,
            AvailableBytes = available,
        };
    }

    public bool IsVolumeRoot(string realPath)
    {
        var volume = GetVolumeInfo(realPath);
        var mount = RealPath(volume.MountPoint);
        return string.Equals(TrimSlash(realPath), TrimSlash(mount), StringComparison.Ordinal);
    }

    public void Rename(string from, string to)
    {
        if (MacNative.rename(from, to) != 0)
        {
            throw new NativeException(from, "改名", Marshal.GetLastPInvokeError());
        }
    }

    public void Unlink(string path)
    {
        if (MacNative.unlink(path) != 0)
        {
            var errno = Marshal.GetLastPInvokeError();
            if (errno != MacNative.Enoent)
            {
                throw new NativeException(path, "删除临时文件", errno);
            }
        }
    }

    public string ReadLink(string path)
    {
        var buf = new byte[1024];
        var n = MacNative.readlink(path, buf, (nuint)buf.Length);
        if (n < 0)
        {
            throw new NativeException(path, "读取符号链接", Marshal.GetLastPInvokeError());
        }

        if (n == buf.Length)
        {
            buf = new byte[4096];
            n = MacNative.readlink(path, buf, (nuint)buf.Length);
            if (n < 0)
            {
                throw new NativeException(path, "读取符号链接", Marshal.GetLastPInvokeError());
            }
        }

        return Encoding.UTF8.GetString(buf, 0, (int)n);
    }

    public void CreateSymlink(string target, string path, bool directory)
    {
        _ = directory;
        if (MacNative.symlink(target, path) != 0)
        {
            throw new NativeException(path, "创建符号链接", Marshal.GetLastPInvokeError());
        }
    }

    public void SetMode(string path, ushort mode, bool noFollow)
    {
        var perm = (ushort)(mode & 0x0FFF);
        var rc = noFollow ? MacNative.lchmod(path, perm) : MacNative.chmod(path, perm);
        if (rc != 0)
        {
            throw new NativeException(path, "设置权限", Marshal.GetLastPInvokeError());
        }
    }

    public void SetMtime(string path, long mtimeNs)
    {
        var times = new MacNative.Timespec[2];
        times[0] = new MacNative.Timespec { TvSec = 0, TvNsec = -2 }; // UTIME_OMIT
        times[1] = new MacNative.Timespec
        {
            TvSec = mtimeNs / 1_000_000_000L,
            TvNsec = mtimeNs % 1_000_000_000L,
        };
        if (MacNative.utimensat(MacNative.AtFdCwd, path, times, 0) != 0)
        {
            throw new NativeException(path, "设置修改时间", Marshal.GetLastPInvokeError());
        }
    }

    public IReadOnlyDictionary<string, byte[]> ReadXattrs(string path)
    {
        var size = MacNative.listxattr(path, null, 0, MacNative.XattrNoFollow);
        if (size < 0)
        {
            var errno = Marshal.GetLastPInvokeError();
            // some filesystems do not support xattr
            if (errno is 45 or 93) // ENOTSUP / EOPNOTSUPP-ish; Darwin ENOTSUP=45, EOPNOTSUPP=102
            {
                return new Dictionary<string, byte[]>();
            }

            if (errno == 102)
            {
                return new Dictionary<string, byte[]>();
            }

            throw new NativeException(path, "列出扩展属性", errno);
        }

        if (size == 0)
        {
            return new Dictionary<string, byte[]>();
        }

        var namesBuf = new byte[size];
        size = MacNative.listxattr(path, namesBuf, (nuint)namesBuf.Length, MacNative.XattrNoFollow);
        if (size < 0)
        {
            throw new NativeException(path, "列出扩展属性", Marshal.GetLastPInvokeError());
        }

        var result = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var start = 0;
        for (var i = 0; i < namesBuf.Length; i++)
        {
            if (namesBuf[i] != 0)
            {
                continue;
            }

            var name = Encoding.UTF8.GetString(namesBuf, start, i - start);
            start = i + 1;
            if (name.Length == 0)
            {
                continue;
            }

            var valueSize = MacNative.getxattr(path, name, null, 0, 0, MacNative.XattrNoFollow);
            if (valueSize < 0)
            {
                throw new NativeException(path, $"读取扩展属性 {name}", Marshal.GetLastPInvokeError());
            }

            var value = new byte[valueSize];
            if (valueSize > 0)
            {
                var got = MacNative.getxattr(path, name, value, (nuint)value.Length, 0, MacNative.XattrNoFollow);
                if (got < 0)
                {
                    throw new NativeException(path, $"读取扩展属性 {name}", Marshal.GetLastPInvokeError());
                }
            }

            result[name] = value;
        }

        return result;
    }

    public void WriteXattrs(string path, IReadOnlyDictionary<string, byte[]> attrs)
    {
        foreach (var (name, value) in attrs)
        {
            if (MacNative.setxattr(path, name, value, (nuint)value.Length, 0, MacNative.XattrNoFollow) != 0)
            {
                var errno = Marshal.GetLastPInvokeError();
                if (errno is 45 or 102)
                {
                    return;
                }

                throw new NativeException(path, $"写入扩展属性 {name}", errno);
            }
        }
    }

    public void CopyMetadata(string source, string destination, FileKind kind)
    {
        var snap = Lstat(source);
        WriteXattrs(destination, ReadXattrs(source));
        if (kind != FileKind.SymbolicLink)
        {
            SetMode(destination, snap.Mode, noFollow: false);
        }

        if (kind == FileKind.RegularFile)
        {
            SetMtime(destination, snap.MtimeNs);
        }
    }

    private string? TryGetVolumeUuid(string path)
    {
        var attrList = new MacNative.AttrList
        {
            BitmapCount = MacNative.AttrBitMapCount,
            VolAttr = MacNative.AttrVolInfo | MacNative.AttrVolUuid,
        };
        var buf = new byte[4 + 16 + 16];
        if (MacNative.getattrlist(path, ref attrList, buf, (nuint)buf.Length, 0) != 0)
        {
            return null;
        }

        // buffer: uint32 length, then uuid_t
        var uuid = new byte[16];
        Buffer.BlockCopy(buf, 4, uuid, 0, 16);
        if (uuid.All(b => b == 0))
        {
            return null;
        }

        return Convert.ToHexString(uuid);
    }

    private static unsafe string ReadFixed(byte* ptr, int len)
    {
        var span = new ReadOnlySpan<byte>(ptr, len);
        return MacNative.ReadFixedUtf8(span);
    }

    private static FileKind KindFromMode(ushort mode) => (mode & MacNative.SIfmt) switch
    {
        MacNative.SIfreg => FileKind.RegularFile,
        MacNative.SIfdir => FileKind.Directory,
        MacNative.SIflnk => FileKind.SymbolicLink,
        _ => FileKind.Special,
    };

    private static FileKind KindFromDirent(byte type) => type switch
    {
        MacNative.DtReg => FileKind.RegularFile,
        MacNative.DtDir => FileKind.Directory,
        MacNative.DtLnk => FileKind.SymbolicLink,
        MacNative.DtUnknown => FileKind.Missing,
        _ => FileKind.Special,
    };

    private static long ToNs(MacNative.Timespec ts) => ts.TvSec * 1_000_000_000L + ts.TvNsec;

    private static string TrimSlash(string path) =>
        path.Length > 1 ? path.TrimEnd('/') : path;
}
