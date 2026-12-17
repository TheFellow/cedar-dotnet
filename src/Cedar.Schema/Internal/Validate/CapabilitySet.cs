using System.Collections.Immutable;
using System.Linq;
using Cedar.Ast.Internal;
using Cedar.Types;

namespace Cedar.Schema.Internal.Validate;

internal readonly record struct Capability(INode On, INode Val)
{
    public bool Matches(Capability other)
    {
        return NodeEquality.Equal(On, other.On) && NodeEquality.Equal(Val, other.Val);
    }
}

internal sealed class CapabilitySet
{
    private readonly ImmutableArray<Capability> _attrs;
    private readonly ImmutableArray<Capability> _tags;

    private CapabilitySet(ImmutableArray<Capability> attrs, ImmutableArray<Capability> tags)
    {
        _attrs = attrs;
        _tags = tags;
    }

    public static CapabilitySet Create()
    {
        return new CapabilitySet(ImmutableArray<Capability>.Empty, ImmutableArray<Capability>.Empty);
    }

    public CapabilitySet AddAttribute(INode on, string attr)
    {
        Capability capability = new(on, new NodeValue(new CedarString(attr)));
        return _attrs.Any(capability.Matches) ? this : new CapabilitySet(_attrs.Add(capability), _tags);
    }

    public bool HasAttribute(INode on, string attr)
    {
        Capability capability = new(on, new NodeValue(new CedarString(attr)));
        return _attrs.Any(capability.Matches);
    }

    public CapabilitySet AddTag(INode on, INode tag)
    {
        Capability capability = new(on, tag);
        return _tags.Any(capability.Matches) ? this : new CapabilitySet(_attrs, _tags.Add(capability));
    }

    public bool HasTag(INode on, INode tag)
    {
        Capability capability = new(on, tag);
        return _tags.Any(capability.Matches);
    }

    public CapabilitySet Merge(CapabilitySet other)
    {
        CapabilitySet result = this;
        foreach (Capability capability in other._attrs)
        {
            if (!result._attrs.Any(capability.Matches))
            {
                result = new CapabilitySet(result._attrs.Add(capability), result._tags);
            }
        }

        foreach (Capability capability in other._tags)
        {
            if (!result._tags.Any(capability.Matches))
            {
                result = new CapabilitySet(result._attrs, result._tags.Add(capability));
            }
        }

        return result;
    }

    public CapabilitySet Intersect(CapabilitySet other)
    {
        return new CapabilitySet(
            [.. _attrs.Where(capability => other._attrs.Any(capability.Matches))],
            [.. _tags.Where(capability => other._tags.Any(capability.Matches))]);
    }
}
