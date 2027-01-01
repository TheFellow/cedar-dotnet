using System;
using System.Linq;
using Cedar.Core;
using Cedar.Schema.Internal.Validate;
using Cedar.Types;

namespace Cedar.Schema;

public sealed partial class SchemaValidator
{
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

        ValidationResult principalResult = ValidateRequestEntityType(request.Principal, "principal");
        if (!principalResult.IsValid)
        {
            return principalResult;
        }

        if (!action.AppliesTo.Principals.Contains(request.Principal.Type))
        {
            return ValidationResult.Failure($"principal type `{request.Principal.Type}` is not valid for `{request.Action}`");
        }

        ValidationResult resourceResult = ValidateRequestEntityType(request.Resource, "resource");
        if (!resourceResult.IsValid)
        {
            return resourceResult;
        }

        if (!action.AppliesTo.Resources.Contains(request.Resource.Type))
        {
            return ValidationResult.Failure($"resource type `{request.Resource.Type}` is not valid for `{request.Action}`");
        }

        CedarRecord context = request.Context ?? new CedarRecord();
        (bool _, string? error, InvalidEnumEntityError? enumError, UndeclaredActionError? actionError) =
            ValueChecker.CheckRecord(context, action.AppliesTo.Context, _schema.Enums, _schema.Actions);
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
            return ValidationResult.Failure($"context `{FormatContextRecord(context)}` is not valid for `{request.Action}`");
        }

        return ValidationResult.Success;
    }

    private ValidationResult ValidateRequestEntityType(EntityUid uid, string role)
    {
        if (_schema.Enums.TryGetValue(uid.Type, out ResolvedEnum? enumType))
        {
            return enumType.Validate(uid) is { } error ? ValidationResult.Failure(error.Message) : ValidationResult.Success;
        }

        if (_schema.Entities.ContainsKey(uid.Type))
        {
            return ValidationResult.Success;
        }

        return ValidationResult.Failure($"{role} type `{uid.Type}` is not declared in the schema");
    }

    private static string FormatContextRecord(CedarRecord record)
    {
        return record.MarshalCedar();
    }
}
