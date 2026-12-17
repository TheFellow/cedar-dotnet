using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using Cedar.Ast.Internal;
using Cedar.Core.Internal.Json;

namespace Cedar.Core;

public sealed class PolicySet : IPolicyIterator
{
    private static readonly JsonElement EmptyObject = JsonElement.Parse("{}");
    private static readonly JsonElement EmptyArray = JsonElement.Parse("[]");
    private static readonly JsonSerializerOptions PolicySetDecodeOptions =
        new(PolicyJsonSerializerOptions.Instance) { AllowDuplicateProperties = false };

    private readonly ConcurrentDictionary<PolicyId, Policy> _policies;

    public PolicySet()
    {
        _policies = new ConcurrentDictionary<PolicyId, Policy>();
    }

    public IEnumerable<Policy> Policies => _policies.Values;

    public void Add(PolicyId id, Policy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        _policies[id] = policy;
    }

    /// <summary>
    /// Inserts or replaces the policy with the given ID.
    /// To assign custom policy IDs, create an empty <see cref="PolicySet" /> and call
    /// <see cref="UpsertPolicy(PolicyId, Policy)" /> for each policy individually.
    /// </summary>
    public void UpsertPolicy(PolicyId id, Policy policy) => Add(id, policy);

    /// <summary>
    /// Inserts or replaces all policies from <paramref name="source" /> into this <see cref="PolicySet" />.
    /// Policies already present in this set with matching IDs are overwritten by the source policies.
    /// </summary>
    public void UpsertPolicySet(PolicySet source)
    {
        ArgumentNullException.ThrowIfNull(source);

        foreach (KeyValuePair<PolicyId, Policy> entry in source.All())
        {
            UpsertPolicy(entry.Key, entry.Value);
        }
    }

    public Policy? Get(PolicyId id)
    {
        return _policies.TryGetValue(id, out Policy? policy) ? policy : null;
    }

    public bool Remove(PolicyId id)
    {
        return _policies.TryRemove(id, out _);
    }

    public IEnumerable<KeyValuePair<PolicyId, Policy>> All()
    {
        return _policies;
    }

    /// <summary>
    /// Returns a snapshot copy of all policies in this <see cref="PolicySet" />,
    /// keyed by their <see cref="PolicyId" />.
    /// </summary>
    public IReadOnlyDictionary<PolicyId, Policy> Map()
    {
        return new Dictionary<PolicyId, Policy>(_policies);
    }

    public string MarshalCedar()
    {
        List<PolicyId> ids = [.. _policies.Keys];
        ids.Sort(static (left, right) => StringComparer.Ordinal.Compare(left.Value, right.Value));

        StringBuilder builder = new();
        for (int i = 0; i < ids.Count; i++)
        {
            if (!_policies.TryGetValue(ids[i], out Policy? policy) || policy is null)
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.AppendLine();
                builder.AppendLine();
            }

            builder.Append(policy.MarshalCedar());
        }

        return builder.ToString();
    }

    public string MarshalJson()
    {
        SortedDictionary<string, PolicyJsonModel?> models = new(StringComparer.Ordinal);
        foreach (KeyValuePair<PolicyId, Policy> entry in _policies)
        {
            models[entry.Key.Value] = PolicyJsonModel.FromAst(entry.Value.Ast);
        }

        PolicySetJsonModel payload = new()
        {
            StaticPolicies = models,
            Templates = EmptyObject,
            TemplateLinks = EmptyArray
        };

        return JsonSerializer.Serialize(payload, PolicyJsonSerializerOptions.Instance);
    }

    public static PolicySet UnmarshalCedarWithIds(IEnumerable<KeyValuePair<string, string>> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        PolicySet result = new();
        foreach (KeyValuePair<string, string> entry in entries)
        {
            result.Add(new PolicyId(entry.Key), Policy.UnmarshalCedar(entry.Value));
        }

        return result;
    }

    public static PolicySet ParseCedar(string cedarText)
    {
        ArgumentException.ThrowIfNullOrEmpty(cedarText);

        Policy[] policies = PolicyList.ParseCedar(cedarText);
        PolicySet result = new();

        for (int i = 0; i < policies.Length; i++)
        {
            result.Add(new PolicyId($"policy{i}"), policies[i]);
        }

        return result;
    }

    public static PolicySet ParseCedarFile(string filename, string cedarText)
    {
        ArgumentException.ThrowIfNullOrEmpty(filename);
        ArgumentException.ThrowIfNullOrEmpty(cedarText);

        Policy[] policies = PolicyList.ParseCedar(cedarText);
        PolicySet result = new();

        for (int i = 0; i < policies.Length; i++)
        {
            Policy policy = policies[i];
            Position position = policy.Position;
            PolicyAst ast = policy.Ast with
            {
                Position = new Position(filename, position.Offset, position.Line, position.Column)
            };

            result.Add(new PolicyId($"policy{i}"), new Policy(ast));
        }

        return result;
    }

    public static PolicySet UnmarshalJson(string json)
    {
        ArgumentException.ThrowIfNullOrEmpty(json);

        PolicySetJsonModel payload = JsonSerializer.Deserialize<PolicySetJsonModel>(json, PolicySetDecodeOptions)
            ?? throw new JsonException("Policy set JSON deserialized to null.");
        payload.Validate();

        PolicySet set = new();
        foreach (KeyValuePair<string, PolicyJsonModel?> entry in payload.StaticPolicies!)
        {
            set.Add(new PolicyId(entry.Key), new Policy(entry.Value!.ToAst()));
        }

        return set;
    }

    /// <summary>
    /// Creates a <see cref="PolicySet" /> from an existing collection of policies,
    /// assigning sequential IDs: <c>policy0</c>, <c>policy1</c>, and so on.
    /// </summary>
    public static PolicySet FromPolicies(IEnumerable<Policy> policies)
    {
        ArgumentNullException.ThrowIfNull(policies);

        PolicySet result = new();
        int i = 0;
        foreach (Policy policy in policies)
        {
            result.Add(new PolicyId($"policy{i}"), policy);
            i++;
        }

        return result;
    }
}
