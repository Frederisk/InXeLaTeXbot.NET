namespace InXeLaTeXbot.Infrastructure;

/// <summary>
/// C# counterpart of Python's <c>ValueError</c>, used to signal invalid expressions
/// and LaTeX compilation errors in the same places the Python implementation did.
/// </summary>
public sealed class ValueException : Exception {
    public ValueException(String message) : base(message) {
    }
}
