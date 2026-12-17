namespace Cedar.Core;

/// <summary>
/// Details the PolicyId within a PolicySet and the Position within the text document, if applicable.
/// </summary>
/// <remarks>
/// The Cedar specification doesn't define a JSON encoding for DiagnosticReason.
/// </remarks>
public sealed record DiagnosticReason(PolicyId PolicyId, Position Position);
