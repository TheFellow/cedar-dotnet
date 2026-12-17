using Cedar.Types;

namespace Cedar.Core;

/// <summary>
/// The Principal, Action, Resource, and Context portion of an authorization request.
/// </summary>
/// <remarks>
/// The Cedar specification doesn't define a JSON encoding for Request.
/// </remarks>
public sealed record Request(EntityUid Principal, EntityUid Action, EntityUid Resource, CedarRecord? Context);
