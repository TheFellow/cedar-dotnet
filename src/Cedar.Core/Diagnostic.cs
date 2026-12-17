using System.Collections.Immutable;

namespace Cedar.Core;

/// <summary>
/// Details the errors and reasons for an authorization decision.
/// </summary>
/// <remarks>
/// The Cedar specification doesn't define a JSON encoding for Diagnostic.
/// </remarks>
public sealed record Diagnostic(ImmutableArray<DiagnosticReason> Reasons, ImmutableArray<DiagnosticError> Errors)
{
    public Diagnostic()
        : this(ImmutableArray<DiagnosticReason>.Empty, ImmutableArray<DiagnosticError>.Empty)
    {
    }

    public static Diagnostic Empty { get; } = new();
}
