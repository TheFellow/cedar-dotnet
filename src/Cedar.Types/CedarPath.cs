using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Cedar.Types.Internal;

namespace Cedar.Types;

/// <summary>A sequence of Cedar identifiers separated by <c>::</c>.</summary>
/// <remarks>
/// Prefer <see cref="Parse"/> or <see cref="TryParse"/>. The constructor and <see cref="FromSegments"/>
/// don't validate, so a path built from arbitrary text may write out as Cedar that means something other than intended.
/// </remarks>
public readonly record struct CedarPath
{
    /// <summary>Initializes a path without validating its syntax.</summary>
    /// <param name="value">The path text.</param>
    public CedarPath(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Value = value;
    }

    public string Value { get; }

    public static CedarPath FromSegments(IEnumerable<string> segments)
    {
        ArgumentNullException.ThrowIfNull(segments);

        return new CedarPath(string.Join("::", segments));
    }

    /// <summary>Parses a sequence of Cedar identifiers as a path.</summary>
    /// <param name="value">The path text.</param>
    /// <returns>The parsed path.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormatException"><paramref name="value"/> is not a valid Cedar path.</exception>
    public static CedarPath Parse(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!TryParse(value, out CedarPath result))
        {
            throw new FormatException($"invalid path: \"{value}\"");
        }

        return result;
    }

    /// <summary>Attempts to parse a sequence of Cedar identifiers as a path.</summary>
    /// <param name="value">The path text.</param>
    /// <param name="result">The parsed path, or the default path when parsing fails.</param>
    /// <returns><see langword="true"/> when <paramref name="value"/> is a valid Cedar path.</returns>
    public static bool TryParse([NotNullWhen(true)] string? value, out CedarPath result)
    {
        if (value is null || !CedarPathSyntax.IsPath(value))
        {
            result = default;
            return false;
        }

        result = new CedarPath(value);
        return true;
    }

    public override string ToString()
    {
        return Value;
    }
}
