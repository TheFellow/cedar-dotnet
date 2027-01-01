using System;
using System.Collections.Generic;
using System.Linq;
using Cedar.Types;
using Xunit;

namespace Cedar.Schema.Tests;

public sealed class SchemaResolverTests
{
    [Fact]
    public void Resolve_EntityShapeTypeReference()
    {
        SchemaDocument document = new()
        {
            Namespaces = new Dictionary<string, NamespaceDecl>(StringComparer.Ordinal)
            {
                ["NS"] = new()
                {
                    Entities = new Dictionary<Ident, EntityDecl>
                    {
                        [new Ident("User")] = new() { ShapeType = new TypeRef("Profile") }
                    },
                    CommonTypes = new Dictionary<Ident, CommonTypeDecl>
                    {
                        [new Ident("Profile")] = new()
                        {
                            Type = new RecordType
                            {
                                Attributes = new Dictionary<string, AttributeDecl>(StringComparer.Ordinal)
                                {
                                    ["name"] = new() { Type = new TypeRef("String") }
                                }
                            }
                        }
                    }
                }
            }
        };

        ResolvedSchema resolved = document.Resolve();

        Assert.IsType<ResolvedStringType>(resolved.Entities[new EntityType("NS::User")].Shape.Attributes["name"].Type);
    }

    [Fact]
    public void Resolve_EntityShapeTypeReferenceNonRecord_Throws()
    {
        SchemaDocument document = new()
        {
            GlobalNamespace = new NamespaceDecl
            {
                Entities = new Dictionary<Ident, EntityDecl>
                {
                    [new Ident("User")] = new() { ShapeType = new TypeRef("NotARecord") }
                },
                CommonTypes = new Dictionary<Ident, CommonTypeDecl>
                {
                    [new Ident("NotARecord")] = new() { Type = new StringType() }
                }
            }
        };

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => document.Resolve());

        Assert.Equal("entity \"User\" shape must resolve to a record type", exception.Message);
    }

    [Theory]
    [InlineData("""{"":{"commonTypes":{"UserShape":{"type":"Record","attributes":{"name":{"type":"String"}}}},"entityTypes":{"User":{"shape":{"type":"UserShape"}}},"actions":{}}}""", false, false)]
    [InlineData("""{"":{"commonTypes":{"UserShape":{"type":"Record","attributes":{"name":{"type":"String"}}}},"entityTypes":{"User":{"shape":{"type":"EntityOrCommon","name":"UserShape"}}},"actions":{}}}""", false, false)]
    [InlineData("""{"":{"entityTypes":{"User":{"shape":{"type":"Record","attributes":{"name":{"type":"String"}}}}},"actions":{}}}""", false, true)]
    [InlineData("""{"":{"entityTypes":{"User":{"shape":{"type":"String"}}},"actions":{}}}""", true, false)]
    [InlineData("""{"":{"entityTypes":{"User":{"shape":{"type":"Set","element":{"type":"String"}}}},"actions":{}}}""", true, false)]
    public void ResolveJson_EntityShapes(string json, bool wantError, bool wantInline)
    {
        SchemaDocument document = SchemaDocument.UnmarshalJson(json);
        EntityDecl entity = document.GlobalNamespace.Entities[new Ident("User")];
        if (wantInline)
        {
            Assert.Single(Assert.IsType<RecordType>(entity.Shape).Attributes);
            Assert.Null(entity.ShapeType);
        }
        else
        {
            Assert.Null(entity.Shape);
            Assert.NotNull(entity.ShapeType);
        }

        if (wantError)
        {
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => document.Resolve());
            Assert.Equal("entity \"User\" shape must resolve to a record type", exception.Message);
            return;
        }

        ResolvedSchema resolved = document.Resolve();
        ResolvedRecordType shape = resolved.Entities[new EntityType("User")].Shape;
        Assert.Single(shape.Attributes);
        Assert.IsType<ResolvedStringType>(shape.Attributes["name"].Type);

        ResolvedSchema roundTripped = SchemaDocument.UnmarshalJson(document.MarshalJson()).Resolve();
        ResolvedRecordType roundTrippedShape = roundTripped.Entities[new EntityType("User")].Shape;
        Assert.Single(roundTrippedShape.Attributes);
        Assert.IsType<ResolvedStringType>(roundTrippedShape.Attributes["name"].Type);
    }

    [Fact]
    public void Resolve_EntityShapeUndefinedReference_PrefixesError()
    {
        const string json = """{"NS":{"entityTypes":{"User":{"shape":{"type":"Missing"}}},"actions":{}}}""";
        SchemaDocument document = SchemaDocument.UnmarshalJson(json);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => document.Resolve());

        Assert.StartsWith("entity \"NS::User\" shape: ", exception.Message, StringComparison.Ordinal);
        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    [Fact]
    public void Resolve_ActionHasCorrectEntityUid()
    {
        SchemaDocument document = SchemaDocument.UnmarshalCedar("action view;");

        ResolvedSchema resolved = document.Resolve();
        ResolvedAction action = Assert.Single(resolved.Actions).Value;

        Assert.Equal(new EntityUid(new EntityType("Action"), new CedarString("view")), action.Entity.Uid);
        Assert.Empty(action.Entity.Parents);
    }

    [Fact]
    public void Resolve_ActionParentsStoredAsEntityUidSet()
    {
        SchemaDocument document = SchemaDocument.UnmarshalCedar("action edit in [view];\naction view;");

        ResolvedSchema resolved = document.Resolve();
        ResolvedAction action = resolved.Actions[new EntityUid(new EntityType("Action"), new CedarString("edit"))];
        EntityUid expectedParent = new(new EntityType("Action"), new CedarString("view"));

        Assert.True(action.Entity.Parents.Contains(expectedParent));
        Assert.Equal(expectedParent, Assert.Single(action.Entity.Parents));
    }

    [Fact]
    public void Resolve_ActionWithQualifiedParent()
    {
        const string cedar =
            """
            namespace NS {
            	action view;
            	action edit in [NS::Action::"view"];
            }
            """;

        SchemaDocument document = SchemaDocument.UnmarshalCedar(cedar);

        ResolvedSchema resolved = document.Resolve();
        ResolvedAction action = resolved.Actions[new EntityUid(new EntityType("NS::Action"), new CedarString("edit"))];
        EntityUid expectedParent = new(new EntityType("NS::Action"), new CedarString("view"));

        Assert.True(action.Entity.Parents.Contains(expectedParent));
        Assert.Equal(expectedParent, Assert.Single(action.Entity.Parents));
    }

    [Fact]
    public void Resolve_UnqualifiedActionTypedParentPrefersCurrentNamespace()
    {
        const string cedar =
            """
            namespace NS {
                action readOnly;
                action view in [Action::"readOnly"];
            }
            """;

        ResolvedSchema resolved = SchemaDocument.UnmarshalCedar(cedar).Resolve();
        ResolvedAction action = resolved.Actions[new EntityUid(new EntityType("NS::Action"), new CedarString("view"))];

        Assert.Equal(
            new EntityUid(new EntityType("NS::Action"), new CedarString("readOnly")),
            Assert.Single(action.Entity.Parents));
    }

    [Fact]
    public void Resolve_BareActionParentPrefersCurrentNamespace()
    {
        const string cedar =
            """
            namespace NS {
                action readOnly;
                action view in [readOnly];
            }
            """;

        ResolvedSchema resolved = SchemaDocument.UnmarshalCedar(cedar).Resolve();
        ResolvedAction action = resolved.Actions[new EntityUid(new EntityType("NS::Action"), new CedarString("view"))];

        Assert.Equal(
            new EntityUid(new EntityType("NS::Action"), new CedarString("readOnly")),
            Assert.Single(action.Entity.Parents));
    }

    [Fact]
    public void Resolve_ActionParentFallsBackToEmptyNamespace()
    {
        const string cedar =
            """
            action readOnly;

            namespace NS {
                action view in [Action::"readOnly", readOnly];
            }
            """;

        ResolvedSchema resolved = SchemaDocument.UnmarshalCedar(cedar).Resolve();
        ResolvedAction action = resolved.Actions[new EntityUid(new EntityType("NS::Action"), new CedarString("view"))];

        Assert.Equal(
            new EntityUid(new EntityType("Action"), new CedarString("readOnly")),
            Assert.Single(action.Entity.Parents));
    }

    [Fact]
    public void Resolve_UnqualifiedActionParentUndefinedEverywhereThrows()
    {
        const string cedar =
            """
            namespace NS {
                action view in [Action::"missing"];
            }
            """;

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => SchemaDocument.UnmarshalCedar(cedar).Resolve());

        Assert.Contains("undefined parent action", exception.Message, StringComparison.Ordinal);
        Assert.Contains("NS::Action", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_QualifiedForeignActionParentUsedAsWritten()
    {
        const string cedar =
            """
            namespace Other {
                action edit;
            }

            namespace NS {
                action view in [Other::Action::"edit"];
            }
            """;

        ResolvedSchema resolved = SchemaDocument.UnmarshalCedar(cedar).Resolve();
        ResolvedAction action = resolved.Actions[new EntityUid(new EntityType("NS::Action"), new CedarString("view"))];

        Assert.Equal(
            new EntityUid(new EntityType("Other::Action"), new CedarString("edit")),
            Assert.Single(action.Entity.Parents));
    }

    [Fact]
    public void Resolve_EmptyNamespaceActionTypedParent()
    {
        ResolvedSchema resolved = SchemaDocument.UnmarshalCedar(
            "action global; action view in [Action::\"global\"];").Resolve();
        ResolvedAction action = resolved.Actions[new EntityUid(new EntityType("Action"), new CedarString("view"))];

        Assert.Equal(
            new EntityUid(new EntityType("Action"), new CedarString("global")),
            Assert.Single(action.Entity.Parents));
    }

    [Fact]
    public void Resolve_JsonUnqualifiedActionParentPrefersCurrentNamespace()
    {
        const string json =
            """
            {
              "NS": {
                "entityTypes": {},
                "actions": {
                  "readOnly": {},
                  "view": {
                    "memberOf": [{ "type": "Action", "id": "readOnly" }]
                  }
                }
              }
            }
            """;

        ResolvedSchema resolved = SchemaDocument.UnmarshalJson(json).Resolve();
        ResolvedAction action = resolved.Actions[new EntityUid(new EntityType("NS::Action"), new CedarString("view"))];

        Assert.Equal(
            new EntityUid(new EntityType("NS::Action"), new CedarString("readOnly")),
            Assert.Single(action.Entity.Parents));
    }

    [Fact]
    public void Resolve_UndefinedParentThrows()
    {
        SchemaDocument document = SchemaDocument.UnmarshalCedar("action edit in [ghost];");

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => document.Resolve());

        Assert.Contains("undefined parent action", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_CycleDetected()
    {
        SchemaDocument document = SchemaDocument.UnmarshalCedar("action a in [b];\naction b in [a];");

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => document.Resolve());

        Assert.Contains("cycle detected in action hierarchy", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_ResolvesEntitiesEnumsAndNamespaces()
    {
        const string cedar =
            """
            entity Group;
            entity User in [Group] {
                name: String,
            };

            entity Role enum ["admin", "user"];

            namespace App {
                entity Document in [User] {
                    owner: User,
                };

                entity Status enum ["draft", "live"];
            }
            """;

        ResolvedSchema resolved = SchemaDocument.UnmarshalCedar(cedar).Resolve();

        ResolvedEntity user = resolved.Entities[new EntityType("User")];
        Assert.Equal(new EntityType("Group"), Assert.Single(user.ParentTypes));
        Assert.IsType<ResolvedStringType>(user.Shape.Attributes["name"].Type);

        ResolvedEnum role = resolved.Enums[new EntityType("Role")];
        Assert.Equal(
            [new EntityUid(new EntityType("Role"), new CedarString("admin")), new EntityUid(new EntityType("Role"), new CedarString("user"))],
            role.Values);

        ResolvedEntity document = resolved.Entities[new EntityType("App::Document")];
        Assert.Equal(new EntityType("User"), Assert.Single(document.ParentTypes));
        Assert.Equal(new EntityType("User"), Assert.IsType<ResolvedEntityType>(document.Shape.Attributes["owner"].Type).Name);

        ResolvedNamespace ns = resolved.Namespaces["App"];
        Assert.Equal("App", ns.Name);
        Assert.Empty(ns.Annotations);
    }

    [Fact]
    public void ResolvedEnum_Validate()
    {
        EntityType status = new("Status");
        ResolvedEnum enumType = new()
        {
            Name = status,
            Values = [new EntityUid(status, new CedarString("active"))],
        };

        Assert.Null(enumType.Validate(new EntityUid(status, new CedarString("active"))));

        EntityUid uid = new(status, new CedarString("o'k"));
        InvalidEnumEntityError? error = enumType.Validate(uid);
        Assert.NotNull(error);
        Assert.Equal(uid, error.Uid);
        Assert.Equal(
            "entity `Status::\"o\\'k\"` is of an enumerated entity type, but `\"o\\'k\"` is not declared as a valid eid",
            error.Message);
        Assert.Equal(error.Message, error.ToString());
    }

    [Fact]
    public void ResolvedEnum_LargeDeclarationPreservesOrderedValuesAndValidatesFullUid()
    {
        string[] ids = [.. Enumerable.Range(0, 32).Select(i => $"id{i}")];
        string schema = "namespace App { entity Role enum [" + string.Join(", ", ids.Select(id => $"\"{id}\"")) + "]; }";
        EntityType type = new("App::Role");
        ResolvedEnum resolved = SchemaDocument.UnmarshalCedar(schema).Resolve().Enums[type];
        EntityUid last = new(type, new CedarString(ids[^1]));
        EntityUid otherType = new(new EntityType("Other::Role"), last.Id);

        Assert.Equal(ids, resolved.Values.Select(uid => uid.Id.Value));
        Assert.Null(resolved.Validate(last));
        Assert.NotNull(resolved.Validate(otherType));
        Assert.NotNull(resolved.Validate(new EntityUid(type, new CedarString("ID31"))));

        List<EntityUid> replacement = [];
        ResolvedEnum copy = resolved with { Values = replacement };
        Assert.NotNull(copy.Validate(last));
        replacement.Add(last);
        Assert.Null(copy.Validate(last));
    }

    [Fact]
    public void Resolve_InlinesCommonTypesAndResolvesActionContextPath()
    {
        const string cedar =
            """
            type Address = {
                street: String,
                zip: Long,
            };

            type Context = {
                requester: User,
                addr: Address,
            };

            entity User;
            entity Photo {
                metadata: Address,
            };

            action view appliesTo {
                principal: User,
                resource: Photo,
                context: Context,
            };
            """;

        ResolvedSchema resolved = SchemaDocument.UnmarshalCedar(cedar).Resolve();

        ResolvedRecordType metadata = Assert.IsType<ResolvedRecordType>(resolved.Entities[new EntityType("Photo")].Shape.Attributes["metadata"].Type);
        Assert.IsType<ResolvedStringType>(metadata.Attributes["street"].Type);
        Assert.IsType<ResolvedLongType>(metadata.Attributes["zip"].Type);

        ResolvedAppliesTo appliesTo = Assert.IsType<ResolvedAppliesTo>(resolved.Actions[new EntityUid(new EntityType("Action"), new CedarString("view"))].AppliesTo);
        ResolvedRecordType context = appliesTo.Context;
        Assert.Equal(new EntityType("User"), Assert.IsType<ResolvedEntityType>(context.Attributes["requester"].Type).Name);

        ResolvedRecordType address = Assert.IsType<ResolvedRecordType>(context.Attributes["addr"].Type);
        Assert.IsType<ResolvedStringType>(address.Attributes["street"].Type);
        Assert.IsType<ResolvedLongType>(address.Attributes["zip"].Type);
    }

    [Fact]
    public void Resolve_ResolvesCrossNamespaceParentsAndBareFallback()
    {
        const string cedar =
            """
            entity User;

            namespace App {
                entity Team;

                entity Document in [User, Team] {
                    owner: User,
                    team: Team,
                };
            }
            """;

        ResolvedSchema resolved = SchemaDocument.UnmarshalCedar(cedar).Resolve();

        ResolvedEntity document = resolved.Entities[new EntityType("App::Document")];
        Assert.Equal([new EntityType("User"), new EntityType("App::Team")], document.ParentTypes);
        Assert.Equal(new EntityType("User"), Assert.IsType<ResolvedEntityType>(document.Shape.Attributes["owner"].Type).Name);
        Assert.Equal(new EntityType("App::Team"), Assert.IsType<ResolvedEntityType>(document.Shape.Attributes["team"].Type).Name);
    }

    [Fact]
    public void Resolve_ResolvesExtensionTypesInEntityAndContext()
    {
        const string cedar =
            """
            entity User {
                ip: ipaddr,
                amount: decimal,
                ts: datetime,
                ttl: duration,
            };

            entity Document;

            action view appliesTo {
                principal: User,
                resource: Document,
                context: {
                    sourceIp: ipaddr,
                }
            };
            """;

        ResolvedSchema resolved = SchemaDocument.UnmarshalCedar(cedar).Resolve();

        ResolvedEntity user = resolved.Entities[new EntityType("User")];
        Assert.Equal("ipaddr", Assert.IsType<ResolvedExtensionType>(user.Shape.Attributes["ip"].Type).Name.Value);
        Assert.Equal("decimal", Assert.IsType<ResolvedExtensionType>(user.Shape.Attributes["amount"].Type).Name.Value);
        Assert.Equal("datetime", Assert.IsType<ResolvedExtensionType>(user.Shape.Attributes["ts"].Type).Name.Value);
        Assert.Equal("duration", Assert.IsType<ResolvedExtensionType>(user.Shape.Attributes["ttl"].Type).Name.Value);

        ResolvedAction action = resolved.Actions[new EntityUid(new EntityType("Action"), new CedarString("view"))];
        Assert.Equal("ipaddr", Assert.IsType<ResolvedExtensionType>(action.AppliesTo!.Context.Attributes["sourceIp"].Type).Name.Value);
    }

    [Fact]
    public void Resolve_ShadowingRejectsNamespacedType()
    {
        const string cedar =
            """
            entity User;

            namespace App {
                entity User;
            }
            """;

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => SchemaDocument.UnmarshalCedar(cedar).Resolve());

        Assert.Contains("illegally shadows", exception.Message, StringComparison.Ordinal);
        Assert.Contains("App::User", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_ShadowingRejectsNamespacedAction()
    {
        const string cedar =
            """
            action view;

            namespace App {
                action view;
            }
            """;

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => SchemaDocument.UnmarshalCedar(cedar).Resolve());

        Assert.Contains("illegally shadows", exception.Message, StringComparison.Ordinal);
        Assert.Contains("App::Action", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_CommonTypeCycleDetected()
    {
        const string cedar =
            """
            type A = B;
            type B = C;
            type C = A;
            """;

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => SchemaDocument.UnmarshalCedar(cedar).Resolve());

        Assert.Contains("cycle detected in common type definitions", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_QualifiedTypeReferencePrefersNamespacedCommonTypeThenBareEntity()
    {
        const string cedar =
            """
            entity User;

            namespace App {
                type LocalShape = {
                    kind: Long,
                };

                entity Doc {
                    local: LocalShape,
                    owner: User,
                };
            }
            """;

        ResolvedSchema resolved = SchemaDocument.UnmarshalCedar(cedar).Resolve();

        ResolvedEntity doc = resolved.Entities[new EntityType("App::Doc")];
        ResolvedRecordType local = Assert.IsType<ResolvedRecordType>(doc.Shape.Attributes["local"].Type);
        Assert.IsType<ResolvedLongType>(local.Attributes["kind"].Type);
        Assert.Equal(new EntityType("User"), Assert.IsType<ResolvedEntityType>(doc.Shape.Attributes["owner"].Type).Name);
    }

    [Fact]
    public void Resolve_ActionTypeInAttributesTagsAndContext()
    {
        const string cedar =
            """
            entity Staff { grants: Set<Action> } tags Action;
            action "read" appliesTo { principal: Staff, resource: Staff, context: { grant: Action } };
            """;

        ResolvedSchema resolved = SchemaDocument.UnmarshalCedar(cedar).Resolve();

        ResolvedEntityType actionType = new(new EntityType("Action"));
        ResolvedEntity staff = Assert.Single(resolved.Entities).Value;
        Assert.Equal(new ResolvedSetType(actionType), staff.Shape.Attributes["grants"].Type);
        Assert.Equal(actionType, staff.Tags);
        ResolvedAppliesTo appliesTo = Assert.IsType<ResolvedAppliesTo>(Assert.Single(resolved.Actions).Value.AppliesTo);
        Assert.Equal(actionType, appliesTo.Context.Attributes["grant"].Type);
    }

    [Theory]
    [InlineData("action \"root\"; namespace App { entity Staff { grant: Action }; action \"read\"; }", "App::Action")]
    [InlineData("action \"read\"; namespace App { entity Staff { grant: Action }; }", "Action")]
    [InlineData("namespace App { entity Staff { grant: Other::Action }; action \"local\"; } namespace Other { action \"read\"; }", "Other::Action")]
    [InlineData("type Action = Long; namespace App { entity Staff { grant: Action }; action \"read\"; }", "App::Action")]
    [InlineData("type Action = App::T; namespace App { action \"read\"; type T = Action; entity Staff { grant: T }; }", "App::Action")]
    public void Resolve_SelectsActionTypeForValueReference(string cedar, string expectedType)
    {
        ResolvedSchema resolved = SchemaDocument.UnmarshalCedar(cedar).Resolve();

        ResolvedEntity staff = resolved.Entities[new EntityType("App::Staff")];
        Assert.Equal(new ResolvedEntityType(new EntityType(expectedType)), staff.Shape.Attributes["grant"].Type);
    }

    [Fact]
    public void Resolve_LocalCommonTypeTakesPrecedenceOverImplicitActionType()
    {
        const string cedar = """
            namespace App {
                type Action = Long;
                entity Staff { grant: Action };
                action "read";
            }
            """;

        ResolvedSchema resolved = SchemaDocument.UnmarshalCedar(cedar).Resolve();

        ResolvedEntity staff = resolved.Entities[new EntityType("App::Staff")];
        Assert.IsType<ResolvedLongType>(staff.Shape.Attributes["grant"].Type);
    }

    [Fact]
    public void Resolve_ExplicitJsonEntityReferenceUsesNamespaceActionType()
    {
        const string json = """
            {
              "": { "actions": { "root": {} }, "entityTypes": {} },
              "App": {
                "actions": { "read": {} },
                "entityTypes": {
                  "Staff": {
                    "shape": {
                      "type": "Record",
                      "attributes": { "grant": { "type": "Entity", "name": "Action" } }
                    }
                  }
                }
              }
            }
            """;

        ResolvedSchema resolved = SchemaDocument.UnmarshalJson(json).Resolve();

        ResolvedEntity staff = resolved.Entities[new EntityType("App::Staff")];
        Assert.Equal(new ResolvedEntityType(new EntityType("App::Action")), staff.Shape.Attributes["grant"].Type);
    }

    [Theory]
    [InlineData("entity Staff { grant: Action };", "undefined type \"Action\"")]
    [InlineData("action \"read\"; namespace Empty {} entity Staff { grant: Empty::Action };", "undefined type \"Empty::Action\"")]
    [InlineData("namespace Other { action \"read\"; } namespace App { entity Staff { grant: Action }; }", "undefined type \"Action\"")]
    [InlineData("entity Staff in Action; action \"read\";", "undefined entity type \"Action\"")]
    [InlineData("entity Endpoint; action \"read\" appliesTo { principal: Action, resource: Endpoint };", "principal: undefined entity type \"Action\"")]
    [InlineData("entity Staff; action \"read\" appliesTo { principal: Staff, resource: Action };", "resource: undefined entity type \"Action\"")]
    public void Resolve_RejectsUnknownActionTypesAndActionEntityRoles(string cedar, string message)
    {
        SchemaDocument schema = SchemaDocument.UnmarshalCedar(cedar);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => schema.Resolve());

        Assert.Contains(message, exception.Message, StringComparison.Ordinal);
    }
}
