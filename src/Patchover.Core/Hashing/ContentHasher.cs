using System.Text;
using Blake3;
using Patchover.Platform;

namespace Patchover.Core.Hashing;

public static class ContentHasher
{
    public static string HashFile(string path, FileKind kind, string? linkTarget)
    {
        if (kind == FileKind.SymbolicLink)
        {
            return HashBytes(Encoding.UTF8.GetBytes(linkTarget ?? ""));
        }

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var hasher = Hasher.New();
        var buffer = new byte[64 * 1024];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            hasher.Update(buffer.AsSpan(0, read));
        }

        return hasher.Finalize().ToString();
    }

    public static string HashBytes(ReadOnlySpan<byte> data) => Hasher.Hash(data).ToString();
}
