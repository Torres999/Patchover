namespace Patchover.Platform;

/// <summary>目标已存在时必须失败的改名（设计文档第 5 节）。</summary>
public interface IExclusiveRename
{
    /// <returns>目标已存在时返回 false，且不修改任何文件。</returns>
    bool TryRename(string source, string destination);
}
