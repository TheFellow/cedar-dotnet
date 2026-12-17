using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Cedar.Core.Internal.Rust;

namespace Cedar.Types.Internal;

internal static class EntityUidCedarParser
{
    private static readonly ImmutableHashSet<string> ReservedIdentifiers = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "true",
        "false",
        "if",
        "then",
        "else",
        "in",
        "like",
        "has",
        "is",
        "__cedar");

    internal static bool TryParse(string input, out string type, out string id)
    {
        int position = 0;
        List<string> segments = [];
        type = string.Empty;
        id = string.Empty;

        if (!SkipTrivia(input, ref position) || !TryScanIdentifier(input, ref position, out string segment))
        {
            return false;
        }

        segments.Add(segment);

        while (true)
        {
            if (!SkipTrivia(input, ref position) || position + 1 >= input.Length ||
                input[position] != ':' || input[position + 1] != ':')
            {
                return false;
            }

            position += 2;
            if (!SkipTrivia(input, ref position))
            {
                return false;
            }

            if (TryScanIdentifier(input, ref position, out segment))
            {
                segments.Add(segment);
                continue;
            }

            if (!TryScanString(input, ref position, out string quoted) ||
                !SkipTrivia(input, ref position) || position != input.Length)
            {
                return false;
            }

            try
            {
                id = RustStringHelper.Unquote(quoted);
                type = string.Join("::", segments);
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }
    }

    private static bool SkipTrivia(string input, ref int position)
    {
        while (position < input.Length)
        {
            char current = input[position];
            if (current is ' ' or '\t' or '\r' or '\n')
            {
                position++;
                continue;
            }

            if (current == '/' && position + 1 < input.Length && input[position + 1] == '/')
            {
                position += 2;
                while (position < input.Length && input[position] != '\n')
                {
                    position++;
                }

                continue;
            }

            if (current == '/' && position + 1 < input.Length && input[position + 1] == '*')
            {
                position += 2;
                bool terminated = false;
                while (position + 1 < input.Length)
                {
                    if (input[position] == '*' && input[position + 1] == '/')
                    {
                        position += 2;
                        terminated = true;
                        break;
                    }

                    position++;
                }

                if (!terminated)
                {
                    return false;
                }

                continue;
            }

            break;
        }

        return true;
    }

    private static bool TryScanIdentifier(string input, ref int position, out string identifier)
    {
        identifier = string.Empty;
        if (position >= input.Length || !IsIdentifierStart(input[position]))
        {
            return false;
        }

        int start = position++;
        while (position < input.Length && IsIdentifierPart(input[position]))
        {
            position++;
        }

        identifier = input[start..position];
        if (ReservedIdentifiers.Contains(identifier))
        {
            position = start;
            identifier = string.Empty;
            return false;
        }

        return true;
    }

    private static bool TryScanString(string input, ref int position, out string quoted)
    {
        quoted = string.Empty;
        if (position >= input.Length || input[position] != '"')
        {
            return false;
        }

        int start = position++;
        while (position < input.Length)
        {
            char current = input[position++];
            if (current == '"')
            {
                quoted = input[start..position];
                return true;
            }

            if (current is '\n' or '\r')
            {
                return false;
            }

            if (current == '\\')
            {
                if (position >= input.Length)
                {
                    return false;
                }

                position++;
            }
        }

        return false;
    }

    private static bool IsIdentifierStart(char value)
    {
        return value == '_' || value is >= 'A' and <= 'Z' || value is >= 'a' and <= 'z';
    }

    private static bool IsIdentifierPart(char value)
    {
        return IsIdentifierStart(value) || value is >= '0' and <= '9';
    }
}
