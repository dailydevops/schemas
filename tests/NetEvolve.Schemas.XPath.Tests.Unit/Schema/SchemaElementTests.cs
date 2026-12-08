namespace NetEvolve.Schemas.XPath.Tests.Unit.Schema;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>schema-element() and schema-attribute() in sequence type matching, with substitution groups (DEF-40, #52).</summary>
public class SchemaElementTests
{
    private static readonly FakeSchemaProvider Provider = new();

    private static readonly XPathStaticContext Statics = XPathStaticContext
        .Default.ToBuilder()
        .WithNamespace("ex", FakeSchemaProvider.Ns)
        .WithSchemaProvider(Provider)
        .Build();

    private sealed class Annotations(XdmTypeId element, XdmTypeId attribute, bool nilled = false) : IXPathTypedDocument
    {
        public bool TryGetTypeAnnotation(in XPathNode node, out XdmTypeId type)
        {
            type = node.Kind == XdmNodeKind.Element ? element : attribute;
            return node.Kind is XdmNodeKind.Element or XdmNodeKind.Attribute;
        }

        public bool TryGetTypedValue(in XPathNode node, out XdmSequence typedValue)
        {
            typedValue = XdmSequence.Empty;
            return false;
        }

        public bool HasTypedValue(in XPathNode node) => true;

        public bool IsNilled(in XPathNode node) => nilled && node.Kind == XdmNodeKind.Element;
    }

    private static XdmTypeId UserType(string local)
    {
        _ = XdmUserTypes.TryResolve(Provider, new XPathQName(FakeSchemaProvider.Ns, local), out var id, out _);
        return id;
    }

    // The root element is named by the first argument and carries an ex:level attribute.
    private static string Run(
        string expression,
        string root,
        XdmTypeId? element = null,
        XdmTypeId? attribute = null,
        bool nilled = false
    )
    {
        var result = XPathExpression.TryCompile(expression, Statics);
        if (!result.Success)
        {
            return $"error:{result.Diagnostic.Code}";
        }

        var typed = new Annotations(element ?? UserType("SmallPercent"), attribute ?? UserType("Percent"), nilled);
        using var context = new XPathEvaluationContext { TypedDocument = typed };
        var xml = $"<ex:{root} xmlns:ex=\"{FakeSchemaProvider.Ns}\" ex:level=\"7\"/>";
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load(xml)));
        return ApiFixture.Render(result.Expression!.Evaluate(context));
    }

    [Test]
    [Arguments("shape", "true")]
    [Arguments("circle", "true")]
    [Arguments("ring", "true")]
    [Arguments("label", "false")]
    [Arguments("unknown", "false")]
    public async Task SchemaElement_NameIsHeadOrMemberOfItsGroup_DecidesTheMatch(string root, string expected) =>
        await Assert.That(Run("/* instance of schema-element(ex:shape)", root)).IsEqualTo(expected);

    [Test]
    public async Task SchemaElement_TransitiveMember_MatchesTheIntermediateHeadToo() =>
        await Assert.That(Run("/* instance of schema-element(ex:circle)", "ring")).IsEqualTo("true");

    [Test]
    public async Task SchemaElement_MemberDoesNotMatchItsOwnSubstitutes() =>
        await Assert.That(Run("/* instance of schema-element(ex:ring)", "circle")).IsEqualTo("false");

    [Test]
    public async Task SchemaElement_BlockedSubstitution_OnlyTheHeadMatches()
    {
        await Assert
            .That(Run("/* instance of schema-element(ex:stone)", "stone", UserType("Percent")))
            .IsEqualTo("true");
        await Assert
            .That(Run("/* instance of schema-element(ex:stone)", "pebble", UserType("Percent")))
            .IsEqualTo("false");
    }

    [Test]
    public async Task SchemaElement_AnnotationDerivedFromDeclaredType_Matches()
    {
        await Assert
            .That(Run("/* instance of schema-element(ex:shape)", "circle", UserType("Percent")))
            .IsEqualTo("true");
        await Assert
            .That(Run("/* instance of schema-element(ex:shape)", "circle", UserType("SmallPercent")))
            .IsEqualTo("true");
    }

    [Test]
    public async Task SchemaElement_AnnotationNotDerivedFromDeclaredType_DoesNotMatch()
    {
        await Assert
            .That(Run("/* instance of schema-element(ex:circle)", "circle", UserType("Percent")))
            .IsEqualTo("false");
        await Assert.That(Run("/* instance of schema-element(ex:shape)", "shape", UserType("Code"))).IsEqualTo("false");
    }

    [Test]
    public async Task SchemaElement_UnannotatedElement_DoesNotMatchASimpleType() =>
        await Assert
            .That(Run("/* instance of schema-element(ex:shape)", "shape", XdmTypeId.Untyped))
            .IsEqualTo("false");

    [Test]
    public async Task SchemaElement_NilledElement_MatchesOnlyANillableDeclaration()
    {
        await Assert
            .That(Run("/* instance of schema-element(ex:shape)", "shape", UserType("Percent"), nilled: true))
            .IsEqualTo("false");
        await Assert
            .That(Run("/* instance of schema-element(ex:slot)", "slot", UserType("Percent"), nilled: true))
            .IsEqualTo("true");
    }

    [Test]
    public async Task SchemaElement_CyclicSubstitutionChain_DoesNotMatchAndTerminates() =>
        await Assert.That(Run("/* instance of schema-element(ex:shape)", "loopA")).IsEqualTo("false");

    [Test]
    public async Task SchemaElement_NonElementNode_DoesNotMatch() =>
        await Assert.That(Run("/*/@ex:level instance of schema-element(ex:shape)", "shape")).IsEqualTo("false");

    [Test]
    public async Task SchemaAttribute_DeclaredNameAndType_Matches() =>
        await Assert.That(Run("/*/@ex:level instance of schema-attribute(ex:level)", "shape")).IsEqualTo("true");

    [Test]
    public async Task SchemaAttribute_DerivedType_Matches() =>
        await Assert
            .That(
                Run("/*/@ex:level instance of schema-attribute(ex:level)", "shape", attribute: UserType("SmallPercent"))
            )
            .IsEqualTo("true");

    [Test]
    public async Task SchemaAttribute_OtherTypeOrUntyped_DoesNotMatch()
    {
        await Assert
            .That(Run("/*/@ex:level instance of schema-attribute(ex:level)", "shape", attribute: UserType("Code")))
            .IsEqualTo("false");
        await Assert
            .That(
                Run("/*/@ex:level instance of schema-attribute(ex:level)", "shape", attribute: XdmTypeId.UntypedAtomic)
            )
            .IsEqualTo("false");
    }

    [Test]
    public async Task SchemaAttribute_ElementNode_DoesNotMatch() =>
        await Assert.That(Run("/* instance of schema-attribute(ex:level)", "shape")).IsEqualTo("false");

    [Test]
    public async Task SchemaElement_TreatAs_FailsWhenTheItemDoesNotMatch()
    {
        await Assert.That(Run("count(/* treat as schema-element(ex:shape))", "circle")).IsEqualTo("1");
        await Assert.That(() => Run("/* treat as schema-element(ex:shape)", "label")).Throws<XPathException>();
    }

    [Test]
    [Arguments("/* instance of schema-element(ex:nope)")]
    [Arguments("/*/@ex:level instance of schema-attribute(ex:nope)")]
    [Arguments("/*/@ex:level instance of schema-attribute(ex:shape)")]
    public async Task UndeclaredName_IsAStaticError(string expression) =>
        await Assert.That(Run(expression, "shape")).IsEqualTo("error:XPST0008");

    [Test]
    public async Task UnboundPrefix_WinsOverTheUndeclaredNameError() =>
        await Assert.That(Run("/* instance of schema-element(zz:shape)", "shape")).IsEqualTo("error:XPST0081");

    [Test]
    public async Task NoProvider_IsAStaticError() =>
        await Assert
            .That(
                ApiFixture.Run(
                    "/* instance of schema-element(ex:shape)",
                    "<a/>",
                    ApiFixture.Builder().WithNamespace("ex", FakeSchemaProvider.Ns).Build()
                )
            )
            .IsEqualTo("error:XPST0008");
}
