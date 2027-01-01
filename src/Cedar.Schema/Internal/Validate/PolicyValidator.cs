using System;
using System.Collections.Generic;
using System.Linq;
using Cedar.Ast.Internal;
using Cedar.Core;
using Cedar.Types;

namespace Cedar.Schema.Internal.Validate;

internal record ValidationIssue(string Message);

internal sealed record TypeIncompatIssue(string Message) : ValidationIssue(Message);

internal sealed record UnsafeTagAccessIssue(string Message, bool UsesPrincipal, bool UsesResource) : ValidationIssue(Message);

internal sealed record InvalidEnumEntityIssue(string Message) : ValidationIssue(Message)
{
    internal static InvalidEnumEntityIssue For(EntityUid uid) =>
        new($"entity `{uid}` is of an enumerated entity type, but `{uid.Id.MarshalCedar()}` is not declared as a valid eid");
}

internal static class PolicyValidator
{
    internal static ValidationResult ValidatePolicy(string policyId, PolicyAst ast, SchemaValidator validator)
    {
        List<ValidationIssue> issues = [];

        (EntityType[]? principalTypes, List<ValidationIssue> principalErrors) = ScopeValidator.ValidatePrincipalScope(ast.PrincipalScope, validator);
        issues.AddRange(principalErrors);

        (EntityUid[]? actionUids, List<ValidationIssue> actionErrors) = ScopeValidator.ValidateAndGetActionUids(ast.ActionScope, validator);
        issues.AddRange(actionErrors);

        (EntityType[]? resourceTypes, List<ValidationIssue> resourceErrors) = ScopeValidator.ValidateResourceScope(ast.ResourceScope, validator);
        issues.AddRange(resourceErrors);

        issues.AddRange(ValidateEnumEntities(ast, validator));

        ValidationIssue? actionApplicationError = ScopeValidator.ValidateActionApplication(principalTypes, resourceTypes, actionUids, validator);
        if (actionApplicationError is not null)
        {
            issues.Add(actionApplicationError);
        }

        if (validator.IsStrict && ast.ActionScope is ScopeInSet scopeInSet && scopeInSet.Entities.Length == 0)
        {
            issues.Add(new ValidationIssue("empty set literals are forbidden in policies"));
        }

        List<RequestEnvironment> environments = RequestEnvironment.FilterForPolicy(
            validator.RequestEnvironments,
            principalTypes,
            resourceTypes,
            actionUids);

        if (environments.Count > 0 && ast.Conditions.Length > 0 && (validator.IsStrict || actionApplicationError is null))
        {
            TypeChecker typeChecker = new(validator);
            issues.AddRange(typeChecker.TypecheckConditions(environments, ast.Conditions));
        }

        if (issues.Count == 0)
        {
            return ValidationResult.Success;
        }

        List<string> errors = [];
        foreach (ValidationIssue issue in issues)
        {
            if (issue is TypeIncompatIssue || string.IsNullOrEmpty(policyId))
            {
                errors.Add(issue.Message);
            }
            else if (issue is InvalidEnumEntityIssue)
            {
                errors.Add($"for policy `{policyId}`: {issue.Message}");
            }
            else
            {
                errors.Add($"for policy `{policyId}`, {issue.Message}");
            }
        }

        return ValidationResult.Failure(errors);
    }

    // Check every occurrence independently of scope narrowing and typechecking,
    // including conditions with no matching request environment or dead branches.
    private static List<ValidationIssue> ValidateEnumEntities(PolicyAst ast, SchemaValidator validator)
    {
        List<ValidationIssue> issues = [];
        foreach (IScope scope in new[] { ast.PrincipalScope, ast.ResourceScope })
        {
            switch (scope)
            {
                case ScopeEq eq:
                    CheckEnumEntity(eq.Entity, validator, issues);
                    break;
                case ScopeIn inScope:
                    CheckEnumEntity(inScope.Entity, validator, issues);
                    break;
                case ScopeIsIn isIn:
                    CheckEnumEntity(isIn.Entity, validator, issues);
                    break;
            }
        }

        foreach (INode condition in ast.Conditions)
        {
            CollectEnumIssues(condition, validator, issues);
        }

        return issues;
    }

    private static void CheckEnumEntity(EntityUid uid, SchemaValidator validator, List<ValidationIssue> issues)
    {
        if (validator.Schema.Enums.TryGetValue(uid.Type, out ResolvedEnum? enumType) && !enumType.Values.Contains(uid))
        {
            issues.Add(InvalidEnumEntityIssue.For(uid));
        }
    }

    private static void CollectEnumIssues(INode node, SchemaValidator validator, List<ValidationIssue> issues)
    {
        switch (node)
        {
            case NodeValue { Value: EntityUid uid }:
                CheckEnumEntity(uid, validator, issues);
                break;
            case NodeIfThenElse ite:
                CollectEnumIssues(ite.If, validator, issues);
                CollectEnumIssues(ite.Then, validator, issues);
                CollectEnumIssues(ite.Else, validator, issues);
                break;
            case NodeExtensionCall call:
                foreach (INode arg in call.Args)
                {
                    CollectEnumIssues(arg, validator, issues);
                }
                break;
            case NodeRecord record:
                foreach (NodeRecordElement element in record.Elements)
                {
                    CollectEnumIssues(element.Value, validator, issues);
                }
                break;
            case NodeSet set:
                foreach (INode element in set.Elements)
                {
                    CollectEnumIssues(element, validator, issues);
                }
                break;
            case NodeAnd and:
                CollectEnumIssues(and.Left, validator, issues);
                CollectEnumIssues(and.Right, validator, issues);
                break;
            case NodeOr or:
                CollectEnumIssues(or.Left, validator, issues);
                CollectEnumIssues(or.Right, validator, issues);
                break;
            case NodeEquals equals:
                CollectEnumIssues(equals.Left, validator, issues);
                CollectEnumIssues(equals.Right, validator, issues);
                break;
            case NodeNotEquals notEquals:
                CollectEnumIssues(notEquals.Left, validator, issues);
                CollectEnumIssues(notEquals.Right, validator, issues);
                break;
            case NodeLessThan lessThan:
                CollectEnumIssues(lessThan.Left, validator, issues);
                CollectEnumIssues(lessThan.Right, validator, issues);
                break;
            case NodeLessThanOrEqual lessThanOrEqual:
                CollectEnumIssues(lessThanOrEqual.Left, validator, issues);
                CollectEnumIssues(lessThanOrEqual.Right, validator, issues);
                break;
            case NodeGreaterThan greaterThan:
                CollectEnumIssues(greaterThan.Left, validator, issues);
                CollectEnumIssues(greaterThan.Right, validator, issues);
                break;
            case NodeGreaterThanOrEqual greaterThanOrEqual:
                CollectEnumIssues(greaterThanOrEqual.Left, validator, issues);
                CollectEnumIssues(greaterThanOrEqual.Right, validator, issues);
                break;
            case NodeAdd add:
                CollectEnumIssues(add.Left, validator, issues);
                CollectEnumIssues(add.Right, validator, issues);
                break;
            case NodeSub sub:
                CollectEnumIssues(sub.Left, validator, issues);
                CollectEnumIssues(sub.Right, validator, issues);
                break;
            case NodeMult mult:
                CollectEnumIssues(mult.Left, validator, issues);
                CollectEnumIssues(mult.Right, validator, issues);
                break;
            case NodeIn inNode:
                CollectEnumIssues(inNode.Left, validator, issues);
                CollectEnumIssues(inNode.Right, validator, issues);
                break;
            case NodeContains contains:
                CollectEnumIssues(contains.Left, validator, issues);
                CollectEnumIssues(contains.Right, validator, issues);
                break;
            case NodeContainsAll containsAll:
                CollectEnumIssues(containsAll.Left, validator, issues);
                CollectEnumIssues(containsAll.Right, validator, issues);
                break;
            case NodeContainsAny containsAny:
                CollectEnumIssues(containsAny.Left, validator, issues);
                CollectEnumIssues(containsAny.Right, validator, issues);
                break;
            case NodeHasTag hasTag:
                CollectEnumIssues(hasTag.Left, validator, issues);
                CollectEnumIssues(hasTag.Right, validator, issues);
                break;
            case NodeGetTag getTag:
                CollectEnumIssues(getTag.Left, validator, issues);
                CollectEnumIssues(getTag.Right, validator, issues);
                break;
            case NodeNegate negate:
                CollectEnumIssues(negate.Arg, validator, issues);
                break;
            case NodeNot not:
                CollectEnumIssues(not.Arg, validator, issues);
                break;
            case NodeIsEmpty isEmpty:
                CollectEnumIssues(isEmpty.Arg, validator, issues);
                break;
            case NodeHas has:
                CollectEnumIssues(has.Arg, validator, issues);
                break;
            case NodeAccess access:
                CollectEnumIssues(access.Arg, validator, issues);
                CollectEnumIssues(access.Attribute, validator, issues);
                break;
            case NodeLike like:
                CollectEnumIssues(like.Arg, validator, issues);
                break;
            case NodeIs isNode:
                CollectEnumIssues(isNode.Left, validator, issues);
                break;
            case NodeIsIn isIn:
                CollectEnumIssues(isIn.Left, validator, issues);
                CollectEnumIssues(isIn.Entity, validator, issues);
                break;
        }
    }
}
