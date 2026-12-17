using System.Collections.Generic;
using Cedar.Ast.Internal;
using Cedar.Schema.Internal.Validate;
using Cedar.Types;
using Xunit;

namespace Cedar.Schema.Tests;

public sealed class CapabilitySetTests
{
    [Fact]
    public void Create_StartsEmpty()
    {
        INode context = Var("context");

        Assert.False(CapabilitySet.Create().HasAttribute(context, "token"));
        Assert.False(CapabilitySet.Create().HasTag(context, Str("token")));
    }

    [Fact]
    public void Add_ReturnsNewSetWithoutMutatingOriginal()
    {
        CapabilitySet original = CapabilitySet.Create();

        CapabilitySet updated = original.AddAttribute(Var("context"), "token");

        Assert.NotSame(original, updated);
        Assert.False(original.HasAttribute(Var("context"), "token"));
        Assert.True(updated.HasAttribute(Var("context"), "token"));
    }

    [Fact]
    public void AttributeCapabilitiesMatchStructuralExpressions()
    {
        CapabilitySet capabilities = CapabilitySet.Create().AddAttribute(Access(Var("principal"), "a"), "b");

        Assert.True(capabilities.HasAttribute(Access(Var("principal"), "a"), "b"));
        Assert.False(capabilities.HasAttribute(Access(Var("resource"), "a"), "b"));
    }

    [Fact]
    public void AttributeAndTagCapabilitiesAreSeparate()
    {
        INode principal = Var("principal");
        CapabilitySet attribute = CapabilitySet.Create().AddAttribute(principal, "x");
        CapabilitySet tag = CapabilitySet.Create().AddTag(principal, Str("x"));

        Assert.False(attribute.HasTag(principal, Str("x")));
        Assert.False(tag.HasAttribute(principal, "x"));
    }

    [Fact]
    public void TagCapabilitiesMatchNonLiteralExpressions()
    {
        CapabilitySet capabilities = CapabilitySet.Create().AddTag(Var("principal"), Access(Var("context"), "key"));

        Assert.True(capabilities.HasTag(Var("principal"), Access(Var("context"), "key")));
    }

    [Fact]
    public void TagCapabilitiesIgnoreRecordLiteralOrder()
    {
        INode first = Record(("a", Long(1)), ("b", Long(2)));
        INode second = Record(("b", Long(2)), ("a", Long(1)));

        Assert.True(CapabilitySet.Create().AddTag(Var("principal"), first).HasTag(Var("principal"), second));
    }

    [Fact]
    public void Merge_UnionsBothCapabilityKindsWithoutDuplicatingThem()
    {
        CapabilitySet left = CapabilitySet.Create().AddAttribute(Var("context"), "token");
        CapabilitySet right = CapabilitySet.Create().AddTag(Var("principal"), Str("manager"));

        CapabilitySet merged = left.Merge(right).Merge(left).Merge(right);

        Assert.True(merged.HasAttribute(Var("context"), "token"));
        Assert.True(merged.HasTag(Var("principal"), Str("manager")));
    }

    [Fact]
    public void Intersect_KeepsOnlySharedCapabilitiesOfEachKind()
    {
        CapabilitySet left = CapabilitySet.Create()
            .AddAttribute(Var("context"), "shared")
            .AddAttribute(Var("context"), "left")
            .AddTag(Var("principal"), Str("shared"))
            .AddTag(Var("principal"), Str("left"));
        CapabilitySet right = CapabilitySet.Create()
            .AddAttribute(Var("context"), "shared")
            .AddAttribute(Var("context"), "right")
            .AddTag(Var("principal"), Str("shared"))
            .AddTag(Var("principal"), Str("right"));

        CapabilitySet intersection = left.Intersect(right);

        Assert.True(intersection.HasAttribute(Var("context"), "shared"));
        Assert.True(intersection.HasTag(Var("principal"), Str("shared")));
        Assert.False(intersection.HasAttribute(Var("context"), "left"));
        Assert.False(intersection.HasTag(Var("principal"), Str("right")));
    }

    [Fact]
    public void Intersect_WithNoOverlapReturnsEmptySet()
    {
        CapabilitySet left = CapabilitySet.Create().AddAttribute(Var("context"), "token").AddTag(Var("principal"), Str("a"));
        CapabilitySet right = CapabilitySet.Create().AddAttribute(Var("context"), "other").AddTag(Var("principal"), Str("b"));

        CapabilitySet intersection = left.Intersect(right);

        Assert.False(intersection.HasAttribute(Var("context"), "token"));
        Assert.False(intersection.HasTag(Var("principal"), Str("a")));
    }

    private static NodeVariable Var(string name) => new(new CedarString(name));

    private static NodeValue Str(string value) => new(new CedarString(value));

    private static NodeValue Long(long value) => new(new CedarLong(value));

    private static NodeAccess Access(INode arg, string attr) => new(arg, Str(attr));

    private static NodeRecord Record(params (string Key, INode Value)[] elements)
    {
        List<NodeRecordElement> result = [];
        foreach ((string key, INode value) in elements)
        {
            result.Add(new NodeRecordElement(new CedarString(key), value));
        }

        return new NodeRecord([.. result]);
    }
}
