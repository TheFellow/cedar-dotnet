using System;
using System.Diagnostics.CodeAnalysis;

namespace Cedar.Types;

/// <summary>
/// The key of a policy annotation, e.g. in <c>@id("p1")</c> the key is <c>id</c>.
/// </summary>
/// <remarks>
/// Prefer <see cref="Parse"/> or <see cref="TryParse"/>. The constructor checks only that the value is non-empty,
/// so a key built from arbitrary text may write out as Cedar that means something other than intended.
/// </remarks>
public readonly record struct AnnotationKey
{
    private readonly string? _value;

    /// <summary>Initializes an annotation key without validating its identifier syntax.</summary>
    /// <param name="value">The non-empty annotation key.</param>
    public AnnotationKey(string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        _value = value;
    }

    /// <summary>Gets the annotation key text.</summary>
    public string Value => _value ?? string.Empty;

    /// <inheritdoc/>
    public override string ToString()
    {
        return Value;
    }

    /// <summary>
    /// Parses a single Cedar identifier as an annotation key. Reserved words are valid annotation keys.
    /// </summary>
    /// <param name="value">The annotation key text.</param>
    /// <returns>The parsed annotation key.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormatException"><paramref name="value"/> is not a single Cedar identifier.</exception>
    public static AnnotationKey Parse(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!TryParse(value, out AnnotationKey result))
        {
            throw new FormatException($"invalid annotation key: \"{value}\"");
        }

        return result;
    }

    /// <summary>
    /// Attempts to parse a single Cedar identifier as an annotation key. Reserved words are valid annotation keys.
    /// </summary>
    /// <param name="value">The annotation key text.</param>
    /// <param name="result">The parsed key, or the default key when parsing fails.</param>
    /// <returns><see langword="true"/> when <paramref name="value"/> is a valid annotation key.</returns>
    public static bool TryParse([NotNullWhen(true)] string? value, out AnnotationKey result)
    {
        if (value is null || !IsAnyIdent(value))
        {
            result = default;
            return false;
        }

        result = new AnnotationKey(value);
        return true;
    }

    /// <summary>Converts the former annotation-key type to an <see cref="AnnotationKey"/>.</summary>
    /// <param name="ident">The identifier to convert.</param>
    /// <returns>The equivalent annotation key.</returns>
    public static implicit operator AnnotationKey(Ident ident)
    {
        return ident.Value is null ? default : new AnnotationKey(ident.Value);
    }

    private static bool IsAnyIdent(string value)
    {
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            bool valid = c == '_'
                || (c >= 'a' && c <= 'z')
                || (c >= 'A' && c <= 'Z')
                || (i > 0 && c >= '0' && c <= '9');
            if (!valid)
            {
                return false;
            }
        }

        return value.Length > 0;
    }
}
