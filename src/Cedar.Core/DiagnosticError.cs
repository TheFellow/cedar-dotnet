namespace Cedar.Core;

/// <summary>
/// Details the PolicyId within a PolicySet, the Position within the text document if applicable,
/// and the resulting error message.
/// </summary>
/// <remarks>
/// The Cedar specification doesn't define a JSON encoding for DiagnosticError.
/// </remarks>
public sealed record DiagnosticError(PolicyId PolicyId, Position Position, string Message)
{
    public override string ToString()
    {
        return $"while evaluating policy `{PolicyId}`: {Message}";
    }
}
