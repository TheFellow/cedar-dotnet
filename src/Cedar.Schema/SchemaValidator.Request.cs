using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Cedar.Core;
using Cedar.Schema.Internal.Validate;
using Cedar.Types;

namespace Cedar.Schema;

public sealed partial class SchemaValidator
{
    private static readonly CedarRecord EmptyContext = new();

    /// <summary>
    /// Validates a request against its action's applicability and context schema,
    /// including declared IDs for enum principals, resources and context values.
    /// Context values must also reference declared actions.
    /// Actions without applicability constraints accept any request.
    /// </summary>
    public ValidationResult ValidateRequest(Request request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!_schema.Actions.TryGetValue(request.Action, out ResolvedAction? action))
        {
            return ValidationResult.Failure($"action `{request.Action}` does not exist in the supplied schema");
        }

        if (action.AppliesTo is null)
        {
            return ValidationResult.Success;
        }

        string? error = ValidateRequestEntity(request.Principal, action.AppliesTo.Principals, "principal", request.Action)
            ?? ValidateRequestEntity(request.Resource, action.AppliesTo.Resources, "resource", request.Action);
        if (error is not null)
        {
            return ValidationResult.Failure(error);
        }

        CedarRecord context = request.Context ?? EmptyContext;
        if (context.Count == 0 && action.AppliesTo.Context.Attributes.Count == 0)
        {
            return ValidationResult.Success;
        }

        return ValidateRequestContext(request.Action, context, action.AppliesTo.Context);
    }

    private ValidationResult ValidateRequestContext(EntityUid action, CedarRecord context, ResolvedRecordType expected)
    {
        (bool _, string? error, InvalidEnumEntityError? enumError, UndeclaredActionError? actionError) =
            ValueChecker.CheckRecord(context, expected, _schema.Enums, _schema.Actions);
        if (enumError is not null)
        {
            return ValidationResult.Failure(enumError.Message);
        }

        // Rust reports these as if they were the request's own action.
        if (actionError is not null)
        {
            return ValidationResult.Failure($"request's action `{actionError.Uid}` is not declared in the schema");
        }

        if (error is not null)
        {
            return ValidationResult.Failure($"context `{FormatContextRecord(context)}` is not valid for `{action}`");
        }

        return ValidationResult.Success;
    }

    private string? ValidateRequestEntity(EntityUid uid, IReadOnlyList<EntityType> applicableTypes, string role, EntityUid action)
    {
        if (_schema.Enums.TryGetValue(uid.Type, out ResolvedEnum? enumType))
        {
            if (enumType.Validate(uid) is { } error)
            {
                return error.Message;
            }
        }
        else if (!_schema.Entities.ContainsKey(uid.Type))
        {
            return $"{role} type `{uid.Type}` is not declared in the schema";
        }

        bool applies = applicableTypes is ImmutableArray<EntityType> types
            ? types.AsSpan().Contains(uid.Type)
            : applicableTypes.Contains(uid.Type);
        return applies ? null : $"{role} type `{uid.Type}` is not valid for `{action}`";
    }

    private static string FormatContextRecord(CedarRecord record)
    {
        return record.MarshalCedar();
    }
}
