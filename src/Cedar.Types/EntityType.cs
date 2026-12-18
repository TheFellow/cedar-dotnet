using System;
using System.Diagnostics.CodeAnalysis;
using Cedar.Types.Internal;

namespace Cedar.Types;

/// <summary>The type portion of an entity UID.</summary>
/// <remarks>
/// Prefer <see cref="Parse"/> or <see cref="TryParse"/>, or explicitly convert a <see cref="CedarPath"/>
/// obtained from <see cref="CedarPath.Parse"/>. The constructor doesn't validate, so an entity type built from
/// arbitrary text may write out as Cedar that means something other than intended.
/// </remarks>
public readonly record struct EntityType
{
    /// <summary>Initializes an entity type without validating its syntax.</summary>
    /// <param name="value">The entity type text.</param>
    public EntityType(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Value = value;
    }

    public string Value { get; }

    /// <summary>Parses a sequence of Cedar identifiers as an entity type.</summary>
    /// <param name="value">The entity type text.</param>
    /// <returns>The parsed entity type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormatException"><paramref name="value"/> is not a valid Cedar path.</exception>
    public static EntityType Parse(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!TryParse(value, out EntityType result))
        {
            throw new FormatException($"invalid entity type: \"{value}\"");
        }

        return result;
    }

    /// <summary>Attempts to parse a sequence of Cedar identifiers as an entity type.</summary>
    /// <param name="value">The entity type text.</param>
    /// <param name="result">The parsed entity type, or the default entity type when parsing fails.</param>
    /// <returns><see langword="true"/> when <paramref name="value"/> is a valid Cedar path.</returns>
    public static bool TryParse([NotNullWhen(true)] string? value, out EntityType result)
    {
        if (value is null || !CedarPathSyntax.IsPath(value))
        {
            result = default;
            return false;
        }

        result = new EntityType(value);
        return true;
    }

    /// <summary>Converts a Cedar path to an entity type.</summary>
    /// <param name="path">The path to convert.</param>
    /// <returns>The equivalent entity type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is the default path.</exception>
    public static explicit operator EntityType(CedarPath path)
    {
        return new EntityType(path.Value);
    }

    public override string ToString()
    {
        return Value;
    }
}
