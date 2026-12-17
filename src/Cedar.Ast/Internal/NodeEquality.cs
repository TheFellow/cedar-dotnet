using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Cedar.Ast.Internal;

internal static class NodeEquality
{
    public static bool Equal(INode a, INode b)
    {
        return a switch
        {
            NodeEquals aa => b is NodeEquals bb && Equal(aa.Left, bb.Left) && Equal(aa.Right, bb.Right),
            NodeNotEquals aa => b is NodeNotEquals bb && Equal(aa.Left, bb.Left) && Equal(aa.Right, bb.Right),
            NodeLessThan aa => b is NodeLessThan bb && Equal(aa.Left, bb.Left) && Equal(aa.Right, bb.Right),
            NodeLessThanOrEqual aa => b is NodeLessThanOrEqual bb && Equal(aa.Left, bb.Left) && Equal(aa.Right, bb.Right),
            NodeGreaterThan aa => b is NodeGreaterThan bb && Equal(aa.Left, bb.Left) && Equal(aa.Right, bb.Right),
            NodeGreaterThanOrEqual aa => b is NodeGreaterThanOrEqual bb && Equal(aa.Left, bb.Left) && Equal(aa.Right, bb.Right),
            NodeAnd aa => b is NodeAnd bb && Equal(aa.Left, bb.Left) && Equal(aa.Right, bb.Right),
            NodeOr aa => b is NodeOr bb && Equal(aa.Left, bb.Left) && Equal(aa.Right, bb.Right),
            NodeNot aa => b is NodeNot bb && Equal(aa.Arg, bb.Arg),
            NodeNegate aa => b is NodeNegate bb && Equal(aa.Arg, bb.Arg),
            NodeAdd aa => b is NodeAdd bb && Equal(aa.Left, bb.Left) && Equal(aa.Right, bb.Right),
            NodeSub aa => b is NodeSub bb && Equal(aa.Left, bb.Left) && Equal(aa.Right, bb.Right),
            NodeMult aa => b is NodeMult bb && Equal(aa.Left, bb.Left) && Equal(aa.Right, bb.Right),
            NodeIn aa => b is NodeIn bb && Equal(aa.Left, bb.Left) && Equal(aa.Right, bb.Right),
            NodeIs aa => b is NodeIs bb && aa.EntityType == bb.EntityType && Equal(aa.Left, bb.Left),
            NodeIsIn aa => b is NodeIsIn bb && aa.EntityType == bb.EntityType && Equal(aa.Left, bb.Left) && Equal(aa.Entity, bb.Entity),
            NodeHas aa => b is NodeHas bb && string.Equals(aa.Attribute.Value, bb.Attribute.Value, StringComparison.Ordinal) && Equal(aa.Arg, bb.Arg),
            NodeHasTag aa => b is NodeHasTag bb && Equal(aa.Left, bb.Left) && Equal(aa.Right, bb.Right),
            NodeLike aa => b is NodeLike bb && Equal(aa.Arg, bb.Arg) && aa.Pattern.Equals(bb.Pattern),
            NodeIfThenElse aa => b is NodeIfThenElse bb && Equal(aa.If, bb.If) && Equal(aa.Then, bb.Then) && Equal(aa.Else, bb.Else),
            NodeAccess aa => b is NodeAccess bb && Equal(aa.Arg, bb.Arg) && Equal(aa.Attribute, bb.Attribute),
            NodeGetTag aa => b is NodeGetTag bb && Equal(aa.Left, bb.Left) && Equal(aa.Right, bb.Right),
            NodeContains aa => b is NodeContains bb && Equal(aa.Left, bb.Left) && Equal(aa.Right, bb.Right),
            NodeContainsAll aa => b is NodeContainsAll bb && Equal(aa.Left, bb.Left) && Equal(aa.Right, bb.Right),
            NodeContainsAny aa => b is NodeContainsAny bb && Equal(aa.Left, bb.Left) && Equal(aa.Right, bb.Right),
            NodeIsEmpty aa => b is NodeIsEmpty bb && Equal(aa.Arg, bb.Arg),
            NodeExtensionCall aa => b is NodeExtensionCall bb && aa.Name == bb.Name && EqualNodes(aa.Args, bb.Args),
            NodeValue aa => b is NodeValue bb && aa.Value.Equals(bb.Value),
            NodeVariable aa => b is NodeVariable bb && aa.Name == bb.Name,
            NodeRecord aa => b is NodeRecord bb && EqualRecords(aa, bb),
            NodeSet aa => b is NodeSet bb && EqualNodes(aa.Elements, bb.Elements),
            _ => throw new InvalidOperationException($"unknown node type {a?.GetType()}")
        };
    }

    private static bool EqualNodes(ImmutableArray<INode> a, ImmutableArray<INode> b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }

        for (int i = 0; i < a.Length; i++)
        {
            if (!Equal(a[i], b[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool EqualRecords(NodeRecord a, NodeRecord b)
    {
        if (a.Elements.Length != b.Elements.Length)
        {
            return false;
        }

        Dictionary<string, INode> bValues = new(StringComparer.Ordinal);
        foreach (NodeRecordElement element in b.Elements)
        {
            bValues[element.Key.Value] = element.Value;
        }

        foreach (NodeRecordElement element in a.Elements)
        {
            if (!bValues.TryGetValue(element.Key.Value, out INode? value) || !Equal(element.Value, value))
            {
                return false;
            }
        }

        return true;
    }
}
