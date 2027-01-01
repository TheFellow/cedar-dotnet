using System.Collections.Generic;
using Cedar.Schema.Internal.Validate;
using Cedar.Types;
using Xunit;

namespace Cedar.Schema.Tests;

public sealed class ValueCheckerTests
{
    private static readonly IReadOnlyDictionary<EntityType, ResolvedEnum> NoEnums = new Dictionary<EntityType, ResolvedEnum>();

    private static readonly IReadOnlyDictionary<EntityUid, ResolvedAction> NoActions = new Dictionary<EntityUid, ResolvedAction>();

    [Fact]
    public void CheckValue_AcceptsMatchingPrimitive()
    {
        (bool isDeserError, string? error, _, _) = ValueChecker.CheckValue(new Cedar.Types.CedarString("ok"), new ResolvedStringType(), NoEnums, NoActions);

        Assert.False(isDeserError);
        Assert.Null(error);
    }

    [Fact]
    public void CheckRecord_ReportsMissingRequiredAttribute()
    {
        ResolvedRecordType expected = new()
        {
            Attributes = new Dictionary<string, ResolvedAttribute>
            {
                ["name"] = new() { Type = new ResolvedStringType() }
            }
        };

        (bool isDeserError, string? error, _, _) = ValueChecker.CheckRecord(new CedarRecord(), expected, NoEnums, NoActions);

        Assert.False(isDeserError);
        Assert.Contains("missing required attribute", error);
    }

    [Fact]
    public void CheckRecord_ReportsUnexpectedAttributeAsDeserializationError()
    {
        ResolvedRecordType expected = new()
        {
            Attributes = new Dictionary<string, ResolvedAttribute>()
        };

        (bool isDeserError, string? error, _, _) = ValueChecker.CheckRecord(
            new CedarRecord(new Dictionary<Cedar.Types.CedarString, ICedarData> { [new Cedar.Types.CedarString("extra")] = new Cedar.Types.CedarLong(1) }),
            expected, NoEnums, NoActions);

        Assert.True(isDeserError);
        Assert.Contains("unexpected attribute", error);
    }

    [Fact]
    public void CheckExtensionValue_DistinguishesDeserializationAndConformanceErrors()
    {
        (bool wrongShapeDeser, string? wrongShapeError) = ValueChecker.CheckExtensionValue(new Cedar.Types.CedarString("x"), new ResolvedExtensionType(new Ident("ipaddr")));
        (bool wrongExtensionDeser, string? wrongExtensionError) = ValueChecker.CheckExtensionValue(CedarDecimal.Parse("1.0"), new ResolvedExtensionType(new Ident("ipaddr")));

        Assert.True(wrongShapeDeser);
        Assert.False(wrongExtensionDeser);
        Assert.NotNull(wrongShapeError);
        Assert.NotNull(wrongExtensionError);
    }

    [Fact]
    public void CheckRecord_ReportsFirstMissingRequiredAmongMultiple()
    {
        ResolvedRecordType expected = new()
        {
            Attributes = new Dictionary<string, ResolvedAttribute>
            {
                ["first"] = new() { Type = new ResolvedStringType() },
                ["second"] = new() { Type = new ResolvedLongType() }
            }
        };

        (bool isDeserError, string? error, _, _) = ValueChecker.CheckRecord(new CedarRecord(), expected, NoEnums, NoActions);

        Assert.False(isDeserError);
        Assert.Equal("missing required attribute \"first\"", error);
    }

    [Fact]
    public void CheckRecord_ReportsFirstUnexpectedAmongMultiple()
    {
        ResolvedRecordType expected = new()
        {
            Attributes = new Dictionary<string, ResolvedAttribute>()
        };

        CedarRecord record = Record(("zeta", new CedarLong(1)), ("alpha", new CedarLong(2)));

        (bool isDeserError, string? error, _, _) = ValueChecker.CheckRecord(record, expected, NoEnums, NoActions);

        Assert.True(isDeserError);
        Assert.Equal("unexpected attribute \"alpha\"", error);
    }

    [Fact]
    public void CheckRecord_ReportsMissingBeforeUnexpected()
    {
        ResolvedRecordType expected = new()
        {
            Attributes = new Dictionary<string, ResolvedAttribute>
            {
                ["name"] = new() { Type = new ResolvedStringType() }
            }
        };

        CedarRecord record = Record(("extra", new CedarLong(1)));

        (bool isDeserError, string? error, _, _) = ValueChecker.CheckRecord(record, expected, NoEnums, NoActions);

        Assert.False(isDeserError);
        Assert.Equal("missing required attribute \"name\"", error);
    }

    [Fact]
    public void CheckRecord_AcceptsOptionalMissingAttribute()
    {
        ResolvedRecordType expected = new()
        {
            Attributes = new Dictionary<string, ResolvedAttribute>
            {
                ["nick"] = new() { Type = new ResolvedStringType(), Optional = true }
            }
        };

        (bool isDeserError, string? error, _, _) = ValueChecker.CheckRecord(new CedarRecord(), expected, NoEnums, NoActions);

        Assert.False(isDeserError);
        Assert.Null(error);
    }

    [Fact]
    public void CheckRecord_ReportsNestedRecordTypeError()
    {
        ResolvedRecordType expected = new()
        {
            Attributes = new Dictionary<string, ResolvedAttribute>
            {
                ["profile"] = new()
                {
                    Type = new ResolvedRecordType
                    {
                        Attributes = new Dictionary<string, ResolvedAttribute>
                        {
                            ["active"] = new() { Type = new ResolvedBoolType() }
                        }
                    }
                }
            }
        };

        CedarRecord record = Record(("profile", Record(("active", new CedarString("yes")))));

        (bool isDeserError, string? error, _, _) = ValueChecker.CheckRecord(record, expected, NoEnums, NoActions);

        Assert.False(isDeserError);
        Assert.Equal("attribute \"profile\": attribute \"active\": expected Boolean, got CedarString", error);
    }

    [Fact]
    public void CheckRecord_ReportsAttributeTypeError()
    {
        ResolvedRecordType expected = new()
        {
            Attributes = new Dictionary<string, ResolvedAttribute>
            {
                ["name"] = new() { Type = new ResolvedStringType() }
            }
        };

        CedarRecord record = Record(("name", new CedarLong(1)));

        (bool isDeserError, string? error, _, _) = ValueChecker.CheckRecord(record, expected, NoEnums, NoActions);

        Assert.False(isDeserError);
        Assert.Equal("attribute \"name\": expected String, got CedarLong", error);
    }

    [Fact]
    public void CheckValue_AcceptsMatchingLong()
    {
        (bool isDeserError, string? error, _, _) = ValueChecker.CheckValue(new CedarLong(1), new ResolvedLongType(), NoEnums, NoActions);

        Assert.False(isDeserError);
        Assert.Null(error);
    }

    [Fact]
    public void CheckValue_AcceptsMatchingBool()
    {
        (bool isDeserError, string? error, _, _) = ValueChecker.CheckValue(CedarBool.True, new ResolvedBoolType(), NoEnums, NoActions);

        Assert.False(isDeserError);
        Assert.Null(error);
    }

    [Fact]
    public void CheckValue_RejectsPrimitiveMismatch()
    {
        (bool isDeserError, string? error, _, _) = ValueChecker.CheckValue(CedarBool.True, new ResolvedStringType(), NoEnums, NoActions);

        Assert.False(isDeserError);
        Assert.Equal("expected String, got CedarBool", error);
    }

    [Fact]
    public void CheckSet_RejectsNonSetValue()
    {
        (bool isDeserError, string? error, _, _) = ValueChecker.CheckValue(new CedarLong(1), new ResolvedSetType(new ResolvedLongType()), NoEnums, NoActions);

        Assert.True(isDeserError);
        Assert.Equal("expected Set, got CedarLong", error);
    }

    [Fact]
    public void CheckSet_RejectsElementTypeMismatch()
    {
        (bool isDeserError, string? error, _, _) = ValueChecker.CheckValue(new CedarSet(new CedarString("x")), new ResolvedSetType(new ResolvedLongType()), NoEnums, NoActions);

        Assert.False(isDeserError);
        Assert.Equal("set element: expected Long, got CedarString", error);
    }

    [Fact]
    public void CheckEntityValue_RejectsNonEntityUid()
    {
        (bool isDeserError, string? error, _, _) = ValueChecker.CheckValue(new CedarLong(1), new ResolvedEntityType(new EntityType("User")), NoEnums, NoActions);

        Assert.True(isDeserError);
        Assert.Equal("expected EntityUID, got CedarLong", error);
    }

    [Fact]
    public void CheckEntityValue_RejectsWrongEntityType()
    {
        (bool isDeserError, string? error, _, _) = ValueChecker.CheckValue(
            new EntityUid(new EntityType("Group"), new CedarString("ops")),
            new ResolvedEntityType(new EntityType("User")), NoEnums, NoActions);

        Assert.False(isDeserError);
        Assert.Equal("expected entity type \"User\", got \"Group\"", error);
    }

    [Fact]
    public void CheckExtensionValue_AcceptsMatchingDatetime()
    {
        (bool isDeserError, string? error) = ValueChecker.CheckExtensionValue(
            CedarDatetime.Parse("2024-01-01T00:00:00Z"),
            new ResolvedExtensionType(new Ident("datetime")));

        Assert.False(isDeserError);
        Assert.Null(error);
    }

    [Fact]
    public void CheckExtensionValue_AcceptsMatchingDuration()
    {
        (bool isDeserError, string? error) = ValueChecker.CheckExtensionValue(
            CedarDuration.Parse("1h30m"),
            new ResolvedExtensionType(new Ident("duration")));

        Assert.False(isDeserError);
        Assert.Null(error);
    }

    [Fact]
    public void CheckExtensionValue_RejectsDatetimeWhenDurationExpected()
    {
        (bool isDeserError, string? error) = ValueChecker.CheckExtensionValue(
            CedarDatetime.Parse("2024-01-01T00:00:00Z"),
            new ResolvedExtensionType(new Ident("duration")));

        Assert.False(isDeserError);
        Assert.Equal("expected Duration, got CedarDatetime", error);
    }

    [Fact]
    public void CheckExtensionValue_UnknownExtensionTypeReturnsNoError()
    {
        (bool isDeserError, string? error) = ValueChecker.CheckExtensionValue(
            new CedarString("x"),
            new ResolvedExtensionType(new Ident("mystery")));

        Assert.False(isDeserError);
        Assert.Null(error);
    }

    [Fact]
    public void CheckEntityValue_AcceptsDeclaredEnumId()
    {
        IReadOnlyDictionary<EntityType, ResolvedEnum> enums = StatusEnums();

        (bool isDeserError, string? error, InvalidEnumEntityError? enumError, _) = ValueChecker.CheckValue(
            Uid("Status", "active"), new ResolvedEntityType(new EntityType("Status")), enums, NoActions);

        Assert.False(isDeserError);
        Assert.Null(error);
        Assert.Null(enumError);
    }

    [Fact]
    public void CheckEntityValue_RejectsUndeclaredEnumId()
    {
        IReadOnlyDictionary<EntityType, ResolvedEnum> enums = StatusEnums();
        EntityUid uid = Uid("Status", "bogus");

        (bool isDeserError, string? error, InvalidEnumEntityError? enumError, _) = ValueChecker.CheckValue(
            uid, new ResolvedEntityType(new EntityType("Status")), enums, NoActions);

        Assert.False(isDeserError);
        Assert.Equal(EnumMsg("bogus"), error);
        Assert.Equal(new InvalidEnumEntityError(uid), enumError);
    }

    [Fact]
    public void CheckEntityValue_TypeMismatchReportedBeforeEnumCheck()
    {
        IReadOnlyDictionary<EntityType, ResolvedEnum> enums = StatusEnums();

        (bool isDeserError, string? error, InvalidEnumEntityError? enumError, _) = ValueChecker.CheckValue(
            Uid("Status", "bogus"), new ResolvedEntityType(new EntityType("Group")), enums, NoActions);

        Assert.False(isDeserError);
        Assert.Equal("expected entity type \"Group\", got \"Status\"", error);
        Assert.Null(enumError);
    }

    [Fact]
    public void CheckRecord_PreservesEnumErrorThroughAttributeAndSetWrapping()
    {
        IReadOnlyDictionary<EntityType, ResolvedEnum> enums = StatusEnums();
        EntityUid uid = Uid("Status", "bogus");
        ResolvedRecordType expected = new()
        {
            Attributes = new Dictionary<string, ResolvedAttribute>
            {
                ["s"] = new() { Type = new ResolvedSetType(new ResolvedEntityType(new EntityType("Status"))) }
            }
        };

        (bool isDeserError, string? error, InvalidEnumEntityError? enumError, _) = ValueChecker.CheckRecord(
            Record(("s", new CedarSet(uid))), expected, enums, NoActions);

        Assert.False(isDeserError);
        Assert.Equal("attribute \"s\": set element: " + EnumMsg("bogus"), error);
        Assert.Equal(new InvalidEnumEntityError(uid), enumError);
    }

    [Theory]
    [InlineData("Action", "read", "delete")]
    [InlineData("NS::Action", "view", "drop")]
    public void CheckEntityValue_RejectsUndeclaredActionId(string type, string declaredId, string undeclaredId)
    {
        EntityUid uid = Uid(type, undeclaredId);

        (bool isDeserError, string? error, InvalidEnumEntityError? enumError, UndeclaredActionError? actionError) =
            ValueChecker.CheckValue(uid, new ResolvedEntityType(uid.Type), NoEnums, DeclaredActions(Uid(type, declaredId)));

        Assert.False(isDeserError);
        Assert.Equal($"found action entity `{uid}`, but it was not declared as an action in the schema", error);
        Assert.Null(enumError);
        Assert.Equal(new UndeclaredActionError(uid), actionError);
        Assert.Equal(error, actionError!.ToString());
    }

    [Theory]
    [InlineData("Action", "read")]
    [InlineData("NS::Action", "view")]
    public void CheckEntityValue_AcceptsDeclaredActionId(string type, string id)
    {
        EntityUid uid = Uid(type, id);

        (bool isDeserError, string? error, InvalidEnumEntityError? enumError, UndeclaredActionError? actionError) =
            ValueChecker.CheckValue(uid, new ResolvedEntityType(uid.Type), NoEnums, DeclaredActions(uid));

        Assert.False(isDeserError);
        Assert.Null(error);
        Assert.Null(enumError);
        Assert.Null(actionError);
    }

    [Fact]
    public void CheckRecord_PreservesActionErrorThroughAttributeAndSetWrapping()
    {
        EntityUid uid = Uid("Action", "delete");
        ResolvedRecordType expected = new()
        {
            Attributes = new Dictionary<string, ResolvedAttribute>
            {
                ["a"] = new() { Type = new ResolvedSetType(new ResolvedEntityType(uid.Type)) }
            }
        };

        (bool isDeserError, string? error, InvalidEnumEntityError? enumError, UndeclaredActionError? actionError) =
            ValueChecker.CheckRecord(Record(("a", new CedarSet(uid))), expected, NoEnums, NoActions);

        Assert.False(isDeserError);
        Assert.Equal("attribute \"a\": set element: found action entity `Action::\"delete\"`, but it was not declared as an action in the schema", error);
        Assert.Null(enumError);
        Assert.Equal(new UndeclaredActionError(uid), actionError);
    }

    [Fact]
    public void CheckEntityValue_TypeMismatchReportedBeforeActionCheck()
    {
        (bool isDeserError, string? error, InvalidEnumEntityError? enumError, UndeclaredActionError? actionError) =
            ValueChecker.CheckValue(Uid("Action", "delete"), new ResolvedEntityType(new EntityType("User")), NoEnums, NoActions);

        Assert.False(isDeserError);
        Assert.Equal("expected entity type \"User\", got \"Action\"", error);
        Assert.Null(enumError);
        Assert.Null(actionError);
    }

    [Theory]
    [InlineData("Actions")]
    [InlineData("MyAction")]
    [InlineData("NS::Actions")]
    public void CheckEntityValue_DoesNotTreatSimilarTypeNamesAsActions(string type)
    {
        EntityUid uid = Uid(type, "any");

        (bool isDeserError, string? error, InvalidEnumEntityError? enumError, UndeclaredActionError? actionError) =
            ValueChecker.CheckValue(uid, new ResolvedEntityType(uid.Type), NoEnums, NoActions);

        Assert.False(isDeserError);
        Assert.Null(error);
        Assert.Null(enumError);
        Assert.Null(actionError);
    }

    private static IReadOnlyDictionary<EntityUid, ResolvedAction> DeclaredActions(EntityUid uid)
    {
        return new Dictionary<EntityUid, ResolvedAction>
        {
            [uid] = new() { Entity = new Entity(uid, new EntityUidSet(), new CedarRecord(), new CedarRecord()) }
        };
    }

    private static IReadOnlyDictionary<EntityType, ResolvedEnum> StatusEnums()
    {
        return new Dictionary<EntityType, ResolvedEnum>
        {
            [new EntityType("Status")] = new() { Name = new EntityType("Status"), Values = [Uid("Status", "active")] }
        };
    }

    private static EntityUid Uid(string type, string id)
    {
        return new EntityUid(new EntityType(type), new CedarString(id));
    }

    private static string EnumMsg(string id) =>
        $"entity `Status::\"{id}\"` is of an enumerated entity type, but `\"{id}\"` is not declared as a valid eid";

    private static CedarRecord Record(params (string Key, ICedarData Value)[] entries)
    {
        Dictionary<CedarString, ICedarData> values = [];
        foreach ((string key, ICedarData value) in entries)
        {
            values[new CedarString(key)] = value;
        }

        return new CedarRecord(values);
    }
}
