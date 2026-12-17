using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Cedar.Ast.Internal;
using Cedar.Types;
using Xunit;

namespace Cedar.Tests.Ast;

public sealed class NodeEqualityTests
{
    public static IEnumerable<object[]> EqualCases()
    {
        INode l1 = Long(1);
        INode l2 = Long(2);
        INode principal = Var("principal");
        INode contextKey = Access(Var("context"), "k");

        yield return ["differentChild", new NodeAdd(l1, l1), new NodeAdd(l1, l2), false];
        yield return ["differentIfThenElse", new NodeIfThenElse(l1, l1, l1), new NodeIfThenElse(l1, l1, l2), false];
        yield return ["differentAccess", Access(l1, "a"), Access(l1, "b"), false];
        yield return ["differentHasTag", new NodeHasTag(principal, Str("a")), new NodeHasTag(principal, Str("b")), false];
        yield return ["sameHasTagExpression", new NodeHasTag(principal, contextKey), new NodeHasTag(Var("principal"), Access(Var("context"), "k")), true];
        yield return ["differentLikePattern", new NodeLike(l1, new CedarPattern("a")), new NodeLike(l1, new CedarPattern("b")), false];
        yield return ["differentIsType", new NodeIs(l1, new CedarPath("T")), new NodeIs(l1, new CedarPath("U")), false];
        yield return ["differentIsInEntity", new NodeIsIn(l1, new CedarPath("T"), l1), new NodeIsIn(l1, new CedarPath("T"), l2), false];
        yield return ["differentExtensionName", Call("ip", l1), Call("decimal", l1), false];
        yield return ["differentExtensionArgs", Call("ip", l1), Call("ip", l1, l2), false];
        yield return ["differentValue", l1, l2, false];
        yield return ["differentValueType", l1, Str("1"), false];
        yield return ["equalRecordValues", RecordValue(("a", 1), ("b", 2)), RecordValue(("b", 2), ("a", 1)), true];
        yield return ["recordOrder", Record(("a", l1), ("b", l2)), Record(("b", l2), ("a", l1)), true];
        yield return ["recordLength", Record(("a", l1)), Record(("a", l1), ("b", l2)), false];
        yield return ["recordKey", Record(("a", l1)), Record(("b", l1)), false];
        yield return ["recordValue", Record(("a", l1)), Record(("a", l2)), false];
        yield return ["setOrder", new NodeSet([l1, l2]), new NodeSet([l2, l1]), false];
        yield return ["differentVariable", Var("principal"), Var("resource"), false];
    }

    [Fact]
    public void EqualNodeTypes()
    {
        ImmutableArray<INode> a = EqualTestNodes();
        ImmutableArray<INode> b = EqualTestNodes();

        for (int i = 0; i < a.Length; i++)
        {
            for (int j = 0; j < b.Length; j++)
            {
                Assert.Equal(i == j, NodeEquality.Equal(a[i], b[j]));
            }
        }
    }

    [Theory]
    [MemberData(nameof(EqualCases))]
    public void EqualComparesNodeContentsStructurally(string _, object a, object b, bool expected)
    {
        Assert.Equal(expected, NodeEquality.Equal(Assert.IsAssignableFrom<INode>(a), Assert.IsAssignableFrom<INode>(b)));
    }

    [Fact]
    public void EqualNullThrows()
    {
        Assert.Throws<InvalidOperationException>(() => NodeEquality.Equal(null!, null!));
    }

    private static ImmutableArray<INode> EqualTestNodes()
    {
        INode l1 = Long(1);
        INode l2 = Long(2);
        return
        [
            new NodeIfThenElse(l1, l2, l1),
            new NodeOr(l1, l2),
            new NodeAnd(l1, l2),
            new NodeLessThan(l1, l2),
            new NodeLessThanOrEqual(l1, l2),
            new NodeGreaterThan(l1, l2),
            new NodeGreaterThanOrEqual(l1, l2),
            new NodeNotEquals(l1, l2),
            new NodeEquals(l1, l2),
            new NodeIn(l1, l2),
            new NodeHas(l1, new CedarString("a")),
            new NodeHasTag(l1, l2),
            new NodeLike(l1, new CedarPattern("a", Wildcard.Instance)),
            new NodeIs(l1, new CedarPath("T")),
            new NodeIsIn(l1, new CedarPath("T"), l2),
            new NodeSub(l1, l2),
            new NodeAdd(l1, l2),
            new NodeMult(l1, l2),
            new NodeNegate(l1),
            new NodeNot(l1),
            Access(l1, "a"),
            new NodeGetTag(l1, l2),
            Call("ip", l1),
            new NodeContains(l1, l2),
            new NodeContainsAll(l1, l2),
            new NodeContainsAny(l1, l2),
            new NodeIsEmpty(l1),
            l1,
            Record(("a", l1)),
            new NodeSet([l1]),
            Var("principal")
        ];
    }

    private static NodeValue Long(long value) => new(new CedarLong(value));

    private static NodeValue Str(string value) => new(new CedarString(value));

    private static NodeVariable Var(string name) => new(new CedarString(name));

    private static NodeAccess Access(INode arg, string attr) => new(arg, Str(attr));

    private static NodeExtensionCall Call(string name, params INode[] args) => new(new CedarPath(name), [.. args]);

    private static NodeRecord Record(params (string Key, INode Value)[] elements)
    {
        return new NodeRecord([.. elements.Select(static element => new NodeRecordElement(new CedarString(element.Key), element.Value))]);
    }

    private static NodeValue RecordValue(params (string Key, long Value)[] elements)
    {
        Dictionary<CedarString, ICedarData> values = [];
        foreach ((string key, long value) in elements)
        {
            values.Add(new CedarString(key), new CedarLong(value));
        }

        return new NodeValue(new CedarRecord(values));
    }
}
