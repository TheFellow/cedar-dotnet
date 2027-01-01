using System;
using System.Collections.Generic;
using Cedar.Types;

namespace Cedar.Schema.Internal.Validate;

internal static class ValueChecker
{
    internal const string DeserializationPrefix = "[deser] ";

    internal static (bool IsDeserError, string? Error, InvalidEnumEntityError? EnumError, UndeclaredActionError? ActionError) CheckValue(
        ICedarData value, ResolvedType expected, IReadOnlyDictionary<EntityType, ResolvedEnum> enums,
        IReadOnlyDictionary<EntityUid, ResolvedAction> actions)
    {
        return expected switch
        {
            ResolvedStringType => value is CedarString ? (false, null, null, null) : (false, $"expected String, got {value.GetType().Name}", null, null),
            ResolvedLongType => value is CedarLong ? (false, null, null, null) : (false, $"expected Long, got {value.GetType().Name}", null, null),
            ResolvedBoolType => value is CedarBool ? (false, null, null, null) : (false, $"expected Boolean, got {value.GetType().Name}", null, null),
            ResolvedEntityType entityType => CheckEntityValue(value, entityType, enums, actions),
            ResolvedSetType setType => CheckSet(value, setType, enums, actions),
            ResolvedRecordType recordType => value is CedarRecord record
                ? CheckRecord(record, recordType, enums, actions)
                : (true, $"expected Record, got {value.GetType().Name}", null, null),
            ResolvedExtensionType extensionType => WithoutTypedError(CheckExtensionValue(value, extensionType)),
            _ => (false, $"unsupported resolved type {expected.GetType().Name}", null, null)
        };
    }

    internal static (bool IsDeserError, string? Error, InvalidEnumEntityError? EnumError, UndeclaredActionError? ActionError) CheckRecord(
        CedarRecord record, ResolvedRecordType expected, IReadOnlyDictionary<EntityType, ResolvedEnum> enums,
        IReadOnlyDictionary<EntityUid, ResolvedAction> actions)
    {
        foreach ((string name, ResolvedAttribute attribute) in expected.Attributes)
        {
            if (!record.TryGetValue(new CedarString(name), out ICedarData? value))
            {
                if (!attribute.Optional)
                {
                    return (false, $"missing required attribute \"{name}\"", null, null);
                }

                continue;
            }

            (bool isDeserError, string? error, InvalidEnumEntityError? enumError, UndeclaredActionError? actionError) = CheckValue(value, attribute.Type, enums, actions);
            if (error is not null)
            {
                return (isDeserError, $"attribute \"{name}\": {error}", enumError, actionError);
            }
        }

        foreach (KeyValuePair<CedarString, ICedarData> entry in record)
        {
            if (!expected.Attributes.ContainsKey(entry.Key.Value))
            {
                return (true, $"unexpected attribute \"{entry.Key.Value}\"", null, null);
            }
        }

        return (false, null, null, null);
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

    private static (bool IsDeserError, string? Error, InvalidEnumEntityError? EnumError, UndeclaredActionError? ActionError) WithoutTypedError(
        (bool IsDeserError, string? Error) result)
    {
        return (result.IsDeserError, result.Error, null, null);
    }

    private static (bool IsDeserError, string? Error, InvalidEnumEntityError? EnumError, UndeclaredActionError? ActionError) CheckEntityValue(
        ICedarData value, ResolvedEntityType expected, IReadOnlyDictionary<EntityType, ResolvedEnum> enums,
        IReadOnlyDictionary<EntityUid, ResolvedAction> actions)
    {
        if (value is not EntityUid uid)
        {
            return (true, $"expected EntityUID, got {value.GetType().Name}", null, null);
        }

        if (uid.Type != expected.Name)
        {
            return (false, $"expected entity type \"{expected.Name}\", got \"{uid.Type}\"", null, null);
        }

        if (CedarTypeOps.IsActionEntity(uid.Type) && !actions.ContainsKey(uid))
        {
            UndeclaredActionError actionError = new(uid);
            return (false, actionError.Message, null, actionError);
        }

        if (enums.TryGetValue(uid.Type, out ResolvedEnum? enumType) && enumType.Validate(uid) is { } enumError)
        {
            return (false, enumError.Message, enumError, null);
        }

        return (false, null, null, null);
    }

    private static (bool IsDeserError, string? Error, InvalidEnumEntityError? EnumError, UndeclaredActionError? ActionError) CheckSet(
        ICedarData value, ResolvedSetType expected, IReadOnlyDictionary<EntityType, ResolvedEnum> enums,
        IReadOnlyDictionary<EntityUid, ResolvedAction> actions)
    {
        if (value is not CedarSet set)
        {
            return (true, $"expected Set, got {value.GetType().Name}", null, null);
        }

        foreach (ICedarData element in set)
        {
            (bool isDeserError, string? error, InvalidEnumEntityError? enumError, UndeclaredActionError? actionError) = CheckValue(element, expected.Element, enums, actions);
            if (error is not null)
            {
                return (isDeserError, $"set element: {error}", enumError, actionError);
            }
        }

        return (false, null, null, null);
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

internal sealed record UndeclaredActionError(EntityUid Uid)
{
    public string Message =>
        $"found action entity `{Uid}`, but it was not declared as an action in the schema";

    public override string ToString() => Message;
}
