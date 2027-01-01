using System;
using System.Collections.Generic;
using Cedar.Types;

namespace Cedar.Schema.Internal.Validate;

internal static class ValueChecker
{
    internal const string DeserializationPrefix = "[deser] ";

    internal static (bool IsDeserError, string? Error, InvalidEnumEntityError? EnumError) CheckValue(
        ICedarData value, ResolvedType expected, IReadOnlyDictionary<EntityType, ResolvedEnum> enums)
    {
        return expected switch
        {
            ResolvedStringType => value is CedarString ? (false, null, null) : (false, $"expected String, got {value.GetType().Name}", null),
            ResolvedLongType => value is CedarLong ? (false, null, null) : (false, $"expected Long, got {value.GetType().Name}", null),
            ResolvedBoolType => value is CedarBool ? (false, null, null) : (false, $"expected Boolean, got {value.GetType().Name}", null),
            ResolvedEntityType entityType => CheckEntityValue(value, entityType, enums),
            ResolvedSetType setType => CheckSet(value, setType, enums),
            ResolvedRecordType recordType => value is CedarRecord record
                ? CheckRecord(record, recordType, enums)
                : (true, $"expected Record, got {value.GetType().Name}", null),
            ResolvedExtensionType extensionType => WithoutEnum(CheckExtensionValue(value, extensionType)),
            _ => (false, $"unsupported resolved type {expected.GetType().Name}", null)
        };
    }

    internal static (bool IsDeserError, string? Error, InvalidEnumEntityError? EnumError) CheckRecord(
        CedarRecord record, ResolvedRecordType expected, IReadOnlyDictionary<EntityType, ResolvedEnum> enums)
    {
        foreach ((string name, ResolvedAttribute attribute) in expected.Attributes)
        {
            if (!record.TryGetValue(new CedarString(name), out ICedarData? value))
            {
                if (!attribute.Optional)
                {
                    return (false, $"missing required attribute \"{name}\"", null);
                }

                continue;
            }

            (bool isDeserError, string? error, InvalidEnumEntityError? enumError) = CheckValue(value, attribute.Type, enums);
            if (error is not null)
            {
                return (isDeserError, $"attribute \"{name}\": {error}", enumError);
            }
        }

        foreach (KeyValuePair<CedarString, ICedarData> entry in record)
        {
            if (!expected.Attributes.ContainsKey(entry.Key.Value))
            {
                return (true, $"unexpected attribute \"{entry.Key.Value}\"", null);
            }
        }

        return (false, null, null);
    }

    internal static (bool IsDeserError, string? Error) CheckExtensionValue(ICedarData value, ResolvedExtensionType expected)
    {
        return expected.Name.Value switch
        {
            "ipaddr" => CheckExtensionValue<CedarIpAddress>("IPAddr", value),
            "decimal" => CheckExtensionValue<CedarDecimal>("Decimal", value),
            "datetime" => CheckExtensionValue<CedarDatetime>("Datetime", value),
            "duration" => CheckExtensionValue<CedarDuration>("Duration", value),
            _ => (false, null)
        };
    }

    internal static string PrefixError(bool isDeserError, string error)
    {
        return isDeserError ? DeserializationPrefix + error : error;
    }

    private static (bool IsDeserError, string? Error, InvalidEnumEntityError? EnumError) WithoutEnum(
        (bool IsDeserError, string? Error) result)
    {
        return (result.IsDeserError, result.Error, null);
    }

    private static (bool IsDeserError, string? Error, InvalidEnumEntityError? EnumError) CheckEntityValue(
        ICedarData value, ResolvedEntityType expected, IReadOnlyDictionary<EntityType, ResolvedEnum> enums)
    {
        if (value is not EntityUid uid)
        {
            return (true, $"expected EntityUID, got {value.GetType().Name}", null);
        }

        if (uid.Type != expected.Name)
        {
            return (false, $"expected entity type \"{expected.Name}\", got \"{uid.Type}\"", null);
        }

        if (enums.TryGetValue(uid.Type, out ResolvedEnum? enumType) && enumType.Validate(uid) is { } enumError)
        {
            return (false, enumError.Message, enumError);
        }

        return (false, null, null);
    }

    private static (bool IsDeserError, string? Error, InvalidEnumEntityError? EnumError) CheckSet(
        ICedarData value, ResolvedSetType expected, IReadOnlyDictionary<EntityType, ResolvedEnum> enums)
    {
        if (value is not CedarSet set)
        {
            return (true, $"expected Set, got {value.GetType().Name}", null);
        }

        foreach (ICedarData element in set)
        {
            (bool isDeserError, string? error, InvalidEnumEntityError? enumError) = CheckValue(element, expected.Element, enums);
            if (error is not null)
            {
                return (isDeserError, $"set element: {error}", enumError);
            }
        }

        return (false, null, null);
    }

    private static (bool IsDeserError, string? Error) CheckExtensionValue<TExtension>(string expectedName, ICedarData value)
        where TExtension : class, ICedarData
    {
        if (value is TExtension)
        {
            return (false, null);
        }

        string message = $"expected {expectedName}, got {value.GetType().Name}";
        return value is CedarIpAddress or CedarDecimal or CedarDatetime or CedarDuration
            ? (false, message)
            : (true, message);
    }
}
