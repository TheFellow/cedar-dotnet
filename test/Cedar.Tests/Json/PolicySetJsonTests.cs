using System;
using System.Text.Json;
using Cedar.Core;
using Xunit;

namespace Cedar.Tests.Json;

public sealed class PolicySetJsonTests
{
    private const string PermitAllJson = "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[]}";

    [Fact]
    public void MarshalJson_WritesEmptyTemplatesAndTemplateLinks()
    {
        PolicySet set = new();
        set.Add(new PolicyId("policy0"), Policy.UnmarshalCedar("permit(principal, action, resource);"));

        string json = set.MarshalJson();

        Assert.Equal($"{{\"staticPolicies\":{{\"policy0\":{PermitAllJson}}},\"templates\":{{}},\"templateLinks\":[]}}", json);
    }

    [Fact]
    public void MarshalJson_SortedById()
    {
        PolicySet set = new();
        set.Add(new PolicyId("c"), Policy.UnmarshalCedar("permit(principal, action, resource);"));
        set.Add(new PolicyId("a"), Policy.UnmarshalCedar("permit(principal, action, resource);"));
        set.Add(new PolicyId("b"), Policy.UnmarshalCedar("permit(principal, action, resource);"));

        string json = set.MarshalJson();

        Assert.Equal($"{{\"staticPolicies\":{{\"a\":{PermitAllJson},\"b\":{PermitAllJson},\"c\":{PermitAllJson}}},\"templates\":{{}},\"templateLinks\":[]}}", json);
    }

    [Fact]
    public void MarshalJson_WrapsPoliciesInStaticPoliciesObject()
    {
        PolicySet set = new();
        set.Add(new PolicyId("policy0"), Policy.UnmarshalCedar("permit(principal, action, resource);"));

        string json = set.MarshalJson();

        Assert.Contains("\"staticPolicies\":{", json, StringComparison.Ordinal);
        Assert.Contains("\"policy0\":{\"effect\":\"permit\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void MarshalJson_SortsPolicyIdsDeterministically()
    {
        PolicySet set = new();
        set.Add(new PolicyId("z"), Policy.UnmarshalCedar("permit(principal, action, resource);"));
        set.Add(new PolicyId("a"), Policy.UnmarshalCedar("forbid(principal, action, resource);"));

        string json = set.MarshalJson();

        Assert.True(json.IndexOf("\"a\"", StringComparison.Ordinal) < json.IndexOf("\"z\"", StringComparison.Ordinal));
    }

    [Fact]
    public void MarshalJson_IsStableAcrossCalls()
    {
        PolicySet set = new();
        set.Add(new PolicyId("b"), Policy.UnmarshalCedar("permit(principal, action, resource);"));
        set.Add(new PolicyId("a"), Policy.UnmarshalCedar("forbid(principal, action, resource);"));

        string first = set.MarshalJson();
        string second = set.MarshalJson();

        Assert.Equal(first, second);
    }

    [Fact]
    public void UnmarshalJson_ReadsPolicySet()
    {
        const string json = "{\"staticPolicies\":{\"p0\":{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"}},\"p1\":{\"effect\":\"forbid\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"}}}}";

        PolicySet set = PolicySet.UnmarshalJson(json);

        Assert.NotNull(set.Get(new PolicyId("p0")));
        Assert.NotNull(set.Get(new PolicyId("p1")));
        Assert.Equal(Effect.Permit, set.Get(new PolicyId("p0"))!.Effect);
        Assert.Equal(Effect.Forbid, set.Get(new PolicyId("p1"))!.Effect);
    }

    [Theory]
    [InlineData("{\"staticPolicies\":{\"p\":{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[]}}}")]
    [InlineData("{\"staticPolicies\":{\"p\":{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[]}},\"templates\":{},\"templateLinks\":[]}")]
    public void UnmarshalJson_AcceptsMissingOrEmptyTemplates(string json)
    {
        PolicySet set = PolicySet.UnmarshalJson(json);

        Assert.Single(set.Map());
        Assert.Equal(Effect.Permit, set.Get(new PolicyId("p"))!.Effect);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{\"templates\":{},\"templateLinks\":[]}")]
    [InlineData("{\"staticPolicies\":null}")]
    [InlineData("{\"staticPolicies\":{\"p\":null}}")]
    [InlineData("{\"staticPolicies\":{\"p\":{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":null}}}")]
    [InlineData("{\"staticPolicies\":{\"p\":{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[]},\"p\":{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[]}}}")]
    [InlineData("{\"staticPolicies\":{},\"x\":1}")]
    [InlineData("{\"staticPolicies\":{},\"templates\":null}")]
    [InlineData("{\"staticPolicies\":{},\"templateLinks\":null}")]
    [InlineData("{\"staticPolicies\":{},\"templates\":[]}")]
    [InlineData("{\"staticPolicies\":{},\"templateLinks\":{}}")]
    [InlineData("{\"staticPolicies\":{},\"templates\":{\"t\":{\"effect\":\"permit\",\"principal\":{\"op\":\"==\",\"slot\":\"?principal\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[]}},\"templateLinks\":[]}")]
    [InlineData("{\"staticPolicies\":{},\"templates\":{},\"templateLinks\":[{\"templateId\":\"t\",\"newId\":\"l\",\"values\":{\"?principal\":{\"type\":\"U\",\"id\":\"a\"}}}]}")]
    public void UnmarshalJson_RejectsInvalidPolicySet(string json)
    {
        Assert.Throws<JsonException>(() => PolicySet.UnmarshalJson(json));
    }

    [Fact]
    public void UnmarshalJson_EmptySetIsAllowed()
    {
        PolicySet set = PolicySet.UnmarshalJson("{\"staticPolicies\":{}}\n");

        Assert.Empty(set.All());
    }

    [Fact]
    public void RoundTrip_JsonToPolicySetToJson()
    {
        PolicySet original = new();
        original.Add(new PolicyId("p0"), Policy.UnmarshalCedar("permit(principal, action, resource) when { true };"));
        original.Add(new PolicyId("p1"), Policy.UnmarshalCedar("forbid(principal, action, resource) unless { false };"));

        PolicySet roundTripped = PolicySet.UnmarshalJson(original.MarshalJson());

        Assert.Equal(original.MarshalJson(), roundTripped.MarshalJson());
    }

    [Fact]
    public void UnmarshalJson_InvalidPayloadThrows()
    {
        Assert.Throws<JsonException>(() => PolicySet.UnmarshalJson("!@#$"));
    }

    [Fact]
    public void MarshalJson_ContainsNestedPolicyJson()
    {
        PolicySet set = new();
        set.Add(new PolicyId("p0"), Policy.UnmarshalCedar("permit(principal == User::\"alice\", action, resource) when { context.attr == \"v\" };"));

        using JsonDocument document = JsonDocument.Parse(set.MarshalJson());
        JsonElement policy = document.RootElement.GetProperty("staticPolicies").GetProperty("p0");

        Assert.Equal("permit", policy.GetProperty("effect").GetString());
        Assert.Equal("==", policy.GetProperty("principal").GetProperty("op").GetString());
        Assert.Equal("when", policy.GetProperty("conditions")[0].GetProperty("kind").GetString());
    }
}
