using System;
using System.Collections.Generic;
using System.Linq;
using Cedar.Types;

namespace Cedar.Schema;

public sealed record ResolvedNamespace(string Name)
{
    public IReadOnlyList<SchemaAnnotation> Annotations { get; init; }
        = Array.Empty<SchemaAnnotation>();
}

public sealed record ResolvedEntity
{
    public required EntityType Name { get; init; }

    public IReadOnlyList<SchemaAnnotation> Annotations { get; init; }
        = Array.Empty<SchemaAnnotation>();

    public IReadOnlyList<EntityType> ParentTypes { get; init; }
        = Array.Empty<EntityType>();

    public ResolvedRecordType Shape { get; init; } = new();

    public ResolvedType? Tags { get; init; }
}

public sealed record ResolvedEnum
{
    public required EntityType Name { get; init; }

    public IReadOnlyList<SchemaAnnotation> Annotations { get; init; }
        = Array.Empty<SchemaAnnotation>();

    public IReadOnlyList<EntityUid> Values { get; init; }
        = Array.Empty<EntityUid>();

    /// <summary>
    /// Returns an <see cref="InvalidEnumEntityError"/> if <paramref name="uid"/> isn't
    /// one of the enum's declared values; otherwise <see langword="null"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="uid"/> is null.</exception>
    public InvalidEnumEntityError? Validate(EntityUid uid)
    {
        ArgumentNullException.ThrowIfNull(uid);
        return Values.Contains(uid) ? null : new InvalidEnumEntityError(uid);
    }
}

/// <summary>
/// Reports an entity UID whose type is an enumerated entity type but whose ID is
/// not one of the declared values.
/// </summary>
/// <param name="Uid">The entity UID that failed validation.</param>
public sealed record InvalidEnumEntityError(EntityUid Uid)
{
    /// <summary>
    /// Gets the validation error message, with the entity UID and ID escaped as Cedar literals.
    /// </summary>
    public string Message =>
        $"entity `{Uid}` is of an enumerated entity type, but `{Uid.Id.MarshalCedar()}` is not declared as a valid eid";

    /// <summary>
    /// Returns the validation error message.
    /// </summary>
    public override string ToString() => Message;
}

public sealed record ResolvedAppliesTo
{
    public IReadOnlyList<EntityType> Principals { get; init; }
        = Array.Empty<EntityType>();

    public IReadOnlyList<EntityType> Resources { get; init; }
        = Array.Empty<EntityType>();

    public ResolvedRecordType Context { get; init; } = new();
}

public sealed record ResolvedAction
{
    public required Entity Entity { get; init; }

    public IReadOnlyList<SchemaAnnotation> Annotations { get; init; } = Array.Empty<SchemaAnnotation>();

    public ResolvedAppliesTo? AppliesTo { get; init; }
}

public sealed record ResolvedSchema
{
    public IReadOnlyDictionary<EntityUid, ResolvedAction> Actions { get; init; } = new Dictionary<EntityUid, ResolvedAction>();

    public IReadOnlyDictionary<EntityType, ResolvedEntity> Entities { get; init; } = new Dictionary<EntityType, ResolvedEntity>();

    public IReadOnlyDictionary<EntityType, ResolvedEnum> Enums { get; init; } = new Dictionary<EntityType, ResolvedEnum>();

    public IReadOnlyDictionary<string, ResolvedNamespace> Namespaces { get; init; } = new Dictionary<string, ResolvedNamespace>(StringComparer.Ordinal);
}
