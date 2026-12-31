namespace Patchover.Core;

public sealed class PatchoverException : Exception
{
    public PatchoverException(string message, ExitCode exitCode = ExitCode.Aborted, string? path = null, string? hint = null, Exception? inner = null)
        : base(message, inner)
    {
        ExitCode = exitCode;
        Path = path;
        Hint = hint;
    }

    public ExitCode ExitCode { get; }
    public string? Path { get; }
    public string? Hint { get; }
}
