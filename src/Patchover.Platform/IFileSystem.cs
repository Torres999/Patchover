namespace Patchover.Platform;

public interface IFileSystem
{
    FileSnapshot Lstat(string path);
    bool ExistsNoFollow(string path);
    string RealPath(string path);
    IReadOnlyList<DirectoryEntry> ListDirectory(string path);
    VolumeInfo GetVolumeInfo(string path);
    bool IsVolumeRoot(string realPath);
    void Rename(string from, string to);
    void Unlink(string path);
    string ReadLink(string path);
    void CreateSymlink(string target, string path, bool directory);
    void SetMode(string path, ushort mode, bool noFollow);
    void SetMtime(string path, long mtimeNs);
    IReadOnlyDictionary<string, byte[]> ReadXattrs(string path);
    void WriteXattrs(string path, IReadOnlyDictionary<string, byte[]> attrs);
    void CopyMetadata(string source, string destination, FileKind kind);
}
