using System;

namespace Cedar.Types.Internal;

internal static class CedarPathSyntax
{
    internal static bool IsReservedKeyword(string value)
    {
        return value is "true" or "false" or "if" or "then" or "else" or "in" or "like" or "has" or "is" or "__cedar";
    }

    internal static bool IsAnyIdent(string value)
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

    internal static bool IsIdent(string value)
    {
        return IsAnyIdent(value) && !IsReservedKeyword(value);
    }

    internal static bool IsPath(string? value)
    {
        if (value is null)
        {
            return false;
        }

        foreach (string part in value.Split("::", StringSplitOptions.None))
        {
            if (!IsIdent(part))
            {
                return false;
            }
        }

        return true;
    }
}
