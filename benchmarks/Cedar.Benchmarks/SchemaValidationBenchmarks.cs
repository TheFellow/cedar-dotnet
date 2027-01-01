using System;
using System.Collections.Generic;
using System.Linq;
using BenchmarkDotNet.Attributes;
using Cedar.Core;
using Cedar.Schema;
using Cedar.Types;

namespace Cedar.Benchmarks;

[MemoryDiagnoser]
public class SchemaValidationBenchmarks
{
    private const string EnumSchema = """
        entity Status enum ["active", "inactive"];
        entity Document;
        action view appliesTo { principal: Status, resource: Document, context: {} };
        """;
    private const string UserSchema = """
        entity User;
        action read appliesTo { principal: User, resource: User, context: {} };
        """;

    private readonly SchemaValidator _enumValidator = new(SchemaDocument.UnmarshalCedar(EnumSchema).Resolve());
    private readonly SchemaValidator _userValidator = new(SchemaDocument.UnmarshalCedar(UserSchema).Resolve());
    private readonly SchemaValidator _contextValidator = new(SchemaDocument.UnmarshalCedar("""
        entity User;
        entity Status enum ["draft", "active"];
        action read appliesTo { principal: User, resource: User, context: { status: Status } };
        """).Resolve());
    private readonly SchemaDocument _largeEnumDocument;
    private readonly SchemaValidator _largeEnumValidator;

    private readonly Policy _enumPolicy = Policy.UnmarshalCedar("""
        permit(principal == Status::"active", action == Action::"view", resource is Document);
        """);
    private readonly Policy _userPolicy = Policy.UnmarshalCedar("""
        permit(principal, action == Action::"read", resource)
        when { principal == User::"a" || principal == User::"b" };
        """);
    private readonly Entity _active = StatusEntity("active");
    private readonly Entity _last = StatusEntity("s127");
    private readonly Entity _missing = StatusEntity("absent");
    private readonly Request _enumRequest = new(
        Uid("Status", "active"), Uid("Action", "view"), Uid("Document", "doc1"), new CedarRecord());
    private readonly Request _withoutContext = new(
        Uid("User", "a"), Uid("Action", "read"), Uid("User", "b"), null);
    private readonly Request _withContext = new(
        Uid("User", "a"), Uid("Action", "read"), Uid("User", "b"),
        new CedarRecord(new Dictionary<CedarString, ICedarData> { [new("status")] = Uid("Status", "active") }));

    public SchemaValidationBenchmarks()
    {
        string ids = string.Join(",", Enumerable.Range(0, 128).Select(i => $"\"s{i}\""));
        string declaration = $"entity Status enum [{ids}];";
        _largeEnumDocument = SchemaDocument.UnmarshalCedar(declaration);
        _largeEnumValidator = new SchemaValidator(SchemaDocument.UnmarshalCedar(declaration + UserSchema).Resolve());
    }

    private static EntityUid Uid(string type, string id) => new(new EntityType(type), new CedarString(id));

    private static Entity StatusEntity(string id) =>
        new(Uid("Status", id), new EntityUidSet(), new CedarRecord(), new CedarRecord());

    [GlobalSetup]
    public void VerifyFixtures()
    {
        if (!ValidatePolicy().IsValid || !ValidateRequest().IsValid || !ValidateEntity().IsValid ||
            !EntityLastOf128().IsValid || EntityMissingFrom128().IsValid || !PolicyWithoutEnums().IsValid ||
            !RequestWithoutContext().IsValid || !RequestWithEnumInContext().IsValid)
        {
            throw new InvalidOperationException("Unexpected validation result for a schema benchmark fixture.");
        }
    }

    [Benchmark]
    public ValidationResult ValidatePolicy() => _enumValidator.ValidatePolicy("p", _enumPolicy);

    [Benchmark]
    public ValidationResult ValidateRequest() => _enumValidator.ValidateRequest(_enumRequest);

    [Benchmark]
    public ValidationResult ValidateEntity() => _enumValidator.ValidateEntity(_active);

    [Benchmark]
    public ValidationResult EntityLastOf128() => _largeEnumValidator.ValidateEntity(_last);

    [Benchmark]
    public ValidationResult EntityMissingFrom128() => _largeEnumValidator.ValidateEntity(_missing);

    [Benchmark]
    public ValidationResult RequestWithoutContext() => _userValidator.ValidateRequest(_withoutContext);

    [Benchmark]
    public ValidationResult RequestWithEnumInContext() => _contextValidator.ValidateRequest(_withContext);

    [Benchmark]
    public ValidationResult PolicyWithoutEnums() => _userValidator.ValidatePolicy("p", _userPolicy);

    [Benchmark]
    public ResolvedSchema ParseAndResolveSchema() => SchemaDocument.UnmarshalCedar(EnumSchema).Resolve();

    [Benchmark]
    public ResolvedSchema Resolve128() => _largeEnumDocument.Resolve();
}
