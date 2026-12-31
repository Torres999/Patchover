namespace Patchover.Core;

/// <summary>差异类型（设计文档第 4 节）。</summary>
public enum DiffKind
{
    Added,
    Modified,
    Extra,
    TypeConflict,
    Same,
}
