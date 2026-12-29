namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Pins the validator seam of <c>fn:doc</c> with a fake validator (#3145, slice 1).</summary>
public class DocumentSchemaValidationTests
{
    private const string Uri = "http://example.test/doc.xml";
    private const string Part = "http://example.test/part.xsd";
    private const string Strict = $"doc('{Uri}', map{{'xsd-validation': 'strict'}})";
    private const string IsTyped = $"data({Strict}/r) instance of xs:integer";

    private static DocumentsHarness.FakeResolver Resolver() =>
        new DocumentsHarness.FakeResolver().Add(Uri, "<r>7</r>").Add(Part, "<s/>");

    private static XPathEvaluationContext Context(
        IXPathDocumentValidator? validator,
        IXPathResourceResolver? resolver = null
    )
    {
        var context = new XPathEvaluationContext { ResourceResolver = resolver ?? Resolver() };
        context.Host.DocumentValidator = validator;
        return context;
    }

    private static string Run(string expression, XPathEvaluationContext context) =>
        DocumentsHarness.Run(expression, context, XPathVersion.V40);

    [Test]
    public async Task WithXsdValidation_DefaultsToSkipAndKeepsTheInstanceWhenUnchanged()
    {
        var options = XPathDocumentLoadOptions.Default;

        await Assert.That(options.XsdValidation).IsEqualTo(XPathSchemaValidation.Skip);
        await Assert.That(options.WithXsdValidation(XPathSchemaValidation.Skip)).IsSameReferenceAs(options);
        await Assert
            .That(options.WithXsdValidation(XPathSchemaValidation.Lax).XsdValidation)
            .IsEqualTo(XPathSchemaValidation.Lax);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => options.WithXsdValidation((XPathSchemaValidation)3));
    }

    [Test]
    [Arguments("strict", XPathSchemaValidation.Strict)]
    [Arguments("lax", XPathSchemaValidation.Lax)]
    public async Task Doc_WithAValidator_PassesTheModeAndNoHintResolver(string mode, XPathSchemaValidation expected)
    {
        var validator = new FakeValidator();
        using var context = Context(validator);

        var result = Run($"string(doc('{Uri}', map{{'xsd-validation': '{mode}'}}))", context);

        await Assert.That(result).IsEqualTo("7");
        await Assert.That(validator.Modes).IsEquivalentTo(new[] { expected });
        await Assert.That(validator.Hints).IsNull();
    }

    [Test]
    public async Task Doc_WithoutValidation_NeverCallsTheValidator()
    {
        var validator = new FakeValidator();
        using var context = Context(validator);

        _ = Run($"doc('{Uri}')", context);

        await Assert.That(validator.Modes).IsEmpty();
    }

    [Test]
    public async Task Doc_WithAnInvalidDocument_RaisesAndRemembersFODC0014()
    {
        var validator = new FakeValidator { Valid = false };
        var resolver = Resolver();
        using var context = Context(validator, resolver);

        var first = Run(Strict, context);
        var second = Run(Strict, context);

        await Assert.That(first).IsEqualTo("error:FODC0014");
        await Assert.That(second).IsEqualTo("error:FODC0014");
        await Assert.That(validator.Modes.Count).IsEqualTo(1);
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task Doc_WithAValidatedDocument_ReadsItsTypes()
    {
        using var context = Context(new FakeValidator());

        await Assert.That(Run(IsTyped, context)).IsEqualTo("true");
        await Assert.That(Run($"data(doc('{Uri}')/r) instance of xs:integer", context)).IsEqualTo("false");
    }

    [Test]
    public async Task Types_AreReadByAnotherContextThatHoldsTheValidator()
    {
        var validator = new FakeValidator();
        using var first = Context(validator);
        _ = Run(Strict, first);
        var node = XdmItem.FromNode(new XPathNode(validator.Last!.Document.Document));
        using var typed = Context(validator);
        typed.SetContextItem(node);
        using var untyped = Context(null);
        untyped.SetContextItem(node);

        await Assert.That(Run("data(r) instance of xs:integer", typed)).IsEqualTo("true");
        await Assert.That(Run("data(r) instance of xs:integer", untyped)).IsEqualTo("false");
    }

    [Test]
    public async Task TypedDocument_TakesPrecedenceForTheNodesItAnnotates()
    {
        using var context = Context(new FakeValidator());
        context.TypedDocument = new FakeTypes(XdmItem.FromString("typed"));

        await Assert.That(Run($"string(data({Strict}/r))", context)).IsEqualTo("typed");
    }

    [Test]
    public async Task Doc_WithHintsWithoutTrustExternal_HandsOverAResolverThatDenies()
    {
        var validator = new FakeValidator { Request = Part };
        var resolver = Resolver();
        using var context = Context(validator, resolver);

        _ = Run($"doc('{Uri}', map{{'xsd-validation': 'strict', 'use-xsi-schema-location': true()}})", context);

        await Assert.That(validator.HintStatus).IsEqualTo(ResourceStatus.Denied);
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task Doc_WithHintsAndTrustExternal_CountsTheRequestsAgainstTheLimit()
    {
        var validator = new FakeValidator { Request = Part };
        var resolver = Resolver();
        using var context = Context(validator, resolver);
        context.MaxExternalResources = 2;
        const string Options =
            "'xsd-validation': 'strict', 'use-xsi-schema-location': true(), 'trust-external': true()";

        _ = Run($"doc('{Uri}', map{{{Options}}})", context);
        await Assert.That(validator.HintStatus).IsEqualTo(ResourceStatus.Found);

        _ = Run($"doc('{Uri}', map{{{Options}, 'retain-location': true()}})", context);
        await Assert.That(resolver.Calls).IsEqualTo(2);
    }

    [Test]
    public async Task WithXsdType_ImpliesStrictAndSeparatesThePoolKey()
    {
        var one = XPathDocumentLoadOptions.Default.WithXsdType(new XPathQName("urn:x", "t"));
        var other = XPathDocumentLoadOptions.Default.WithXsdType(new XPathQName("urn:x", "u"));
        var strict = XPathDocumentLoadOptions.Default.WithXsdValidation(XPathSchemaValidation.Strict);

        await Assert.That(one.XsdValidation).IsEqualTo(XPathSchemaValidation.Strict);
        await Assert.That(one.CacheKey).IsNotEqualTo(strict.CacheKey);
        await Assert.That(one.CacheKey).IsNotEqualTo(other.CacheKey);
        await Assert.That(one.WithXsdType(new XPathQName("urn:x", "t"))).IsSameReferenceAs(one);
        await Assert.That(one.WithXsdValidation(XPathSchemaValidation.Strict).XsdType).IsNull();
        await Assert.That(one.WithXsdValidation(XPathSchemaValidation.Skip).CacheKey).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Doc_WithATypeAndAValidatorThatCannotAssessTypes_IsFODC0009AndNeverStrict()
    {
        var validator = new FakeValidator();
        using var context = Context(validator);

        var result = Run($"doc('{Uri}', map{{'xsd-validation': 'type Q{{urn:x}}t'}})", context);

        await Assert.That(result).IsEqualTo("error:FODC0009");
        await Assert.That(validator.Modes).IsEmpty();
    }

    [Test]
    [Arguments("type t")]
    [Arguments("type")]
    [Arguments("type Q{urn:x}")]
    [Arguments("type Q{urn:x}a:b")]
    [Arguments("type Q{http://www.w3.org/2001/XMLSchema}untyped")]
    [Arguments("type Q{http://www.w3.org/2001/XMLSchema}untypedAtomic")]
    public async Task Doc_WithAMalformedTypeMode_IsFODC0008(string mode)
    {
        using var context = Context(new TypedValidator());

        await Assert.That(Run($"doc('{Uri}', map{{'xsd-validation': '{mode}'}})", context)).IsEqualTo("error:FODC0008");
    }

    [Test]
    public async Task Doc_WithATypeTheSchemaDoesNotDefine_IsFODC0008()
    {
        var validator = new TypedValidator();
        using var context = Context(validator);

        var result = Run($"doc('{Uri}', map{{'xsd-validation': 'type Q{{urn:x}}nope'}})", context);

        await Assert.That(result).IsEqualTo("error:FODC0008");
        await Assert.That(validator.Types).IsEmpty();
    }

    [Test]
    public async Task Doc_WithATypeAndATypedValidator_PassesTheTypeAndPoolsPerType()
    {
        var validator = new TypedValidator();
        using var context = Context(validator);
        const string Known = "doc('" + Uri + "', map{'xsd-validation': 'type Q{urn:x}t'})";
        const string Another = "doc('" + Uri + "', map{'xsd-validation': 'type Q{urn:x}u'})";

        _ = Run(Known, context);
        _ = Run(Known, context);
        await Assert.That(string.Join("|", validator.Types)).IsEqualTo("Q{urn:x}t");

        _ = Run(Another, context);
        _ = Run(Strict, context);
        await Assert.That(string.Join("|", validator.Types)).IsEqualTo("Q{urn:x}t|Q{urn:x}u|");
    }

    [Test]
    public async Task Clear_EmptiesTheSlot()
    {
        using var context = Context(new FakeValidator());

        context.Host.Clear();

        await Assert.That(context.Host.DocumentValidator).IsNull();
        await Assert.That(Run(Strict, context)).IsEqualTo("error:FODC0009");
    }

    private sealed class FakeValidator : IXPathDocumentValidator
    {
        internal bool Valid { get; init; } = true;

        internal string? Request { get; init; }

        internal List<XPathSchemaValidation> Modes { get; } = [];

        internal IResourceResolver? Hints { get; private set; }

        internal ResourceStatus? HintStatus { get; private set; }

        internal XPathValidatedDocument? Last { get; private set; }

        public XPathValidatedDocument? Validate(
            XmlDocumentTree document,
            XPathDocumentLoadOptions options,
            IResourceResolver? hintResolver,
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            Modes.Add(options.XsdValidation);
            Hints = hintResolver;
            if (Request is not null && hintResolver is not null)
            {
                var request = new ResourceRequest(ResourceKind.XPathDocument, Request, null, Request);
                using var result = hintResolver.Resolve(in request, cancellationToken);
                HintStatus = result.Status;
            }

            return Valid ? Last = new XPathValidatedDocument(document, new FakeTypes(XdmItem.FromInteger(7))) : null;
        }
    }

    // A validator that can assess types; it knows the types t and u of urn:x and records the type of every validation.
    private sealed class TypedValidator : IXPathTypedDocumentValidator
    {
        internal List<string?> Types { get; } = [];

        public bool HasType(string namespaceName, string localName) =>
            namespaceName == "urn:x" && localName is "t" or "u";

        public XPathValidatedDocument? Validate(
            XmlDocumentTree document,
            XPathDocumentLoadOptions options,
            IResourceResolver? hintResolver,
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            Types.Add(options.XsdType is { } type ? $"Q{{{type.NamespaceName}}}{type.LocalName}" : null);
            return new XPathValidatedDocument(document, new FakeTypes(XdmItem.FromInteger(7)));
        }
    }

    // Annotates every element as xs:integer with one fixed typed value.
    private sealed class FakeTypes(XdmItem value) : IXPathTypedDocument
    {
        public bool TryGetTypeAnnotation(in XPathNode node, out XdmTypeId type)
        {
            type = XdmTypeId.XsInteger;
            return node.Kind == XdmNodeKind.Element;
        }

        public bool TryGetTypedValue(in XPathNode node, out XdmSequence typedValue)
        {
            typedValue = XdmSequence.Create(value);
            return node.Kind == XdmNodeKind.Element;
        }

        public bool HasTypedValue(in XPathNode node) => true;

        public bool IsNilled(in XPathNode node) => false;
    }
}
