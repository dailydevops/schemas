namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The <c>xsd-validation</c> option of <c>fn:parse-xml</c> (XPath 4.0 Functions and Operators, qt4cg/qtspecs commit f0c99407) over the
/// validator seam of #3145, with a fake validator and synthetic documents (#3232).
/// </summary>
/// <remarks>
/// The pinned draft defines the option for <c>fn:parse-xml</c> only; <c>fn:parse-xml-fragment</c> has no <c>xsd-validation</c> option and no
/// options form that this slice adds.
/// </remarks>
public class ParseXmlSchemaValidationTests
{
    private const string Strict = "parse-xml('<r>7</r>', map{'xsd-validation': 'strict'})";

    private static XPathEvaluationContext Context(IXPathDocumentValidator? validator)
    {
        var context = new XPathEvaluationContext();
        context.Host.DocumentValidator = validator;
        return context;
    }

    private static string Run(string expression, XPathEvaluationContext context) =>
        DocumentsHarness.Run(expression, context, XPathVersion.V40);

    [Test]
    [Arguments("strict", XPathSchemaValidation.Strict)]
    [Arguments("lax", XPathSchemaValidation.Lax)]
    public async Task ParseXml_WithAValidator_PassesTheModeAndNoSchemaHints(string mode, XPathSchemaValidation expected)
    {
        var validator = new FakeValidator();
        using var context = Context(validator);

        var result = Run($"string(parse-xml('<r>7</r>', map{{'xsd-validation': '{mode}'}}))", context);

        await Assert.That(result).IsEqualTo("7");
        await Assert.That(validator.Modes).IsEquivalentTo(new[] { expected });
        await Assert.That(validator.Hints).IsNull();
    }

    [Test]
    public async Task ParseXml_WithSkipOrNoOption_NeverCallsTheValidator()
    {
        var validator = new FakeValidator();
        using var context = Context(validator);

        _ = Run("parse-xml('<r/>', map{'xsd-validation': 'skip'})", context);
        _ = Run("parse-xml('<r/>', map{})", context);
        _ = Run("parse-xml('<r/>', ())", context);
        _ = Run("parse-xml('<r/>')", context);

        await Assert.That(validator.Modes).IsEmpty();
    }

    [Test]
    public async Task ParseXml_WithAValidatedDocument_ReadsItsTypes()
    {
        using var context = Context(new FakeValidator());

        await Assert.That(Run($"data({Strict}/r) instance of xs:integer", context)).IsEqualTo("true");
        await Assert.That(Run("data(parse-xml('<r>7</r>')/r) instance of xs:integer", context)).IsEqualTo("false");
    }

    [Test]
    public async Task ParseXml_WithAnInvalidDocument_RaisesFODC0014()
    {
        using var context = Context(new FakeValidator { Valid = false });

        await Assert.That(Run(Strict, context)).IsEqualTo("error:FODC0014");
    }

    [Test]
    public async Task ParseXml_WithoutAValidator_RaisesFODC0009()
    {
        using var context = Context(null);

        await Assert.That(Run(Strict, context)).IsEqualTo("error:FODC0009");
        await Assert.That(Run("parse-xml('<r/>', map{'xsd-validation': 'lax'})", context)).IsEqualTo("error:FODC0009");
    }

    [Test]
    public async Task ParseXml_WithATypeModeAndAValidatorThatCannotAssessTypes_RaisesFODC0009()
    {
        var validator = new FakeValidator();
        using var context = Context(validator);

        var result = Run("parse-xml('<r/>', map{'xsd-validation': 'type Q{urn:synthetic}t'})", context);

        await Assert.That(result).IsEqualTo("error:FODC0009");
        await Assert.That(validator.Modes).IsEmpty();
    }

    [Test]
    public async Task ParseXml_WithATypeModeAndNoValidator_RaisesFODC0009()
    {
        using var context = Context(null);

        var result = Run("parse-xml('<r/>', map{'xsd-validation': 'type Q{urn:synthetic}t'})", context);

        await Assert.That(result).IsEqualTo("error:FODC0009");
    }

    [Test]
    public async Task ParseXml_WithAKnownType_HandsTheTypeToTheValidator()
    {
        var validator = new FakeTypedValidator();
        using var context = Context(validator);

        var result = Run("string(parse-xml('<r>7</r>', map{'xsd-validation': 'type Q{urn:synthetic}t'}))", context);

        await Assert.That(result).IsEqualTo("7");
        await Assert.That(validator.Types).IsEquivalentTo(new[] { ("urn:synthetic", "t") });
        await Assert.That(validator.Hints).IsNull();
    }

    [Test]
    public async Task ParseXml_WithAKnownType_ReadsTheTypesOfTheDocument()
    {
        using var context = Context(new FakeTypedValidator());

        var result = Run(
            "data(parse-xml('<r>7</r>', map{'xsd-validation': 'type Q{urn:synthetic}t'})/r) instance of xs:integer",
            context
        );

        await Assert.That(result).IsEqualTo("true");
    }

    [Test]
    public async Task ParseXml_WithAnUnknownType_RaisesFODC0008BeforeTheValidatorRuns()
    {
        var validator = new FakeTypedValidator();
        using var context = Context(validator);

        var result = Run("parse-xml('<r/>', map{'xsd-validation': 'type Q{urn:synthetic}nope'})", context);

        await Assert.That(result).IsEqualTo("error:FODC0008");
        await Assert.That(validator.Types).IsEmpty();
    }

    [Test]
    public async Task ParseXml_WithATypeAndAnInvalidDocument_RaisesFODC0014()
    {
        using var context = Context(new FakeTypedValidator { Valid = false });

        var result = Run("parse-xml('<r/>', map{'xsd-validation': 'type Q{urn:synthetic}t'})", context);

        await Assert.That(result).IsEqualTo("error:FODC0014");
    }

    [Test]
    public async Task ParseXml_WithATypeAndMalformedContent_RaisesFODC0006BeforeTheValidatorRuns()
    {
        var validator = new FakeTypedValidator();
        using var context = Context(validator);

        var result = Run("parse-xml('<r>', map{'xsd-validation': 'type Q{urn:synthetic}t'})", context);

        await Assert.That(result).IsEqualTo("error:FODC0006");
        await Assert.That(validator.Types).IsEmpty();
    }

    [Test]
    public async Task ParseXml_WithATypeAndTheEmptyValue_GivesTheEmptySequenceWithoutValidating()
    {
        var validator = new FakeTypedValidator();
        using var context = Context(validator);

        var result = Run("count(parse-xml((), map{'xsd-validation': 'type Q{urn:synthetic}t'}))", context);

        await Assert.That(result).IsEqualTo("0");
        await Assert.That(validator.Types).IsEmpty();
    }

    [Test]
    public async Task ParseXml_WithATypeAndHintsRequested_HandsOverAResolverThatDenies()
    {
        var validator = new FakeTypedValidator { Request = "http://example.test/part.xsd" };
        using var context = Context(validator);

        _ = Run(
            "parse-xml('<r/>', map{'xsd-validation': 'type Q{urn:synthetic}t', 'use-xsi-schema-location': true()})",
            context
        );

        await Assert.That(validator.HintStatus).IsEqualTo(ResourceStatus.Denied);
    }

    [Test]
    public async Task ParseXmlFragment_WithATypeMode_StaysXPTY0004()
    {
        using var context = Context(new FakeTypedValidator());

        var result = Run("parse-xml-fragment('<r/>', map{'xsd-validation': 'type Q{urn:synthetic}t'})", context);

        await Assert.That(result).IsEqualTo("error:XPTY0004");
    }

    [Test]
    [Arguments("map{'xsd-validation': 'full'}", "error:FODC0008")]
    [Arguments("map{'xsd-validation': 'type'}", "error:FODC0008")]
    [Arguments("map{'xsd-validation': 1}", "error:XPTY0004")]
    [Arguments("map{'no-such-option': true()}", "error:XPTY0004")]
    [Arguments("1", "error:XPTY0004")]
    public async Task ParseXml_WithAnInvalidOption_RaisesTheOptionError(string options, string expected)
    {
        using var context = Context(new FakeValidator());

        await Assert.That(Run($"parse-xml('<r/>', {options})", context)).IsEqualTo(expected);
    }

    [Test]
    public async Task ParseXml_WithMalformedContent_RaisesFODC0006BeforeTheValidatorRuns()
    {
        var validator = new FakeValidator();
        using var context = Context(validator);

        var result = Run("parse-xml('<r>', map{'xsd-validation': 'strict'})", context);

        await Assert.That(result).IsEqualTo("error:FODC0006");
        await Assert.That(validator.Modes).IsEmpty();
    }

    [Test]
    public async Task ParseXml_WithTheEmptyValue_GivesTheEmptySequenceWithoutValidating()
    {
        var validator = new FakeValidator();
        using var context = Context(validator);

        var result = Run("count(parse-xml((), map{'xsd-validation': 'strict'}))", context);

        await Assert.That(result).IsEqualTo("0");
        await Assert.That(validator.Modes).IsEmpty();
    }

    [Test]
    public async Task ParseXml_WithHintsRequested_HandsOverAResolverThatDenies()
    {
        var validator = new FakeValidator { Request = "http://example.test/part.xsd" };
        using var context = Context(validator);

        _ = Run("parse-xml('<r/>', map{'xsd-validation': 'strict', 'use-xsi-schema-location': true()})", context);

        await Assert.That(validator.HintStatus).IsEqualTo(ResourceStatus.Denied);
    }

    [Test]
    public async Task ParseXml_WithAStripSpaceOfAll_StripsBeforeValidating()
    {
        using var context = Context(new FakeValidator());

        var result = Run(
            "count(parse-xml('<r> <a/> </r>', map{'xsd-validation': 'lax', 'strip-space': 'all'})/r/node())",
            context
        );

        await Assert.That(result).IsEqualTo("1");
    }

    [Test]
    public async Task ParseXml_WithDtdValidationAndAnInclusion_NoLongerRaisesFODC0013(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = Context(new FakeValidator());

        await Assert.That(Run("parse-xml('<r/>', map{'dtd-validation': true()})", context)).IsEqualTo("error:FODC0007");
        await Assert.That(Run("count(parse-xml('<r/>', map{'xinclude': true()})/r)", context)).IsEqualTo("1");
        await Assert.That(Run("count(parse-xml('<r/>', map{'dtd-validation': false()})/r)", context)).IsEqualTo("1");
    }

    [Test]
    public async Task ParseXml_WithOptions_IsAnXPath40FunctionOnly()
    {
        using var context = Context(new FakeValidator());

        await Assert.That(DocumentsHarness.Run(Strict, context, XPathVersion.V31)).IsEqualTo("error:XPST0017");
        await Assert.That(DocumentsHarness.Run(Strict, context, XPathVersion.V40)).IsNotEqualTo("error:XPST0017");
    }

    [Test]
    public async Task ParseXmlFragment_HasNoXsdValidationOption()
    {
        using var context = Context(new FakeValidator());

        var result = Run("parse-xml-fragment('<r/>', map{'xsd-validation': 'strict'})", context);

        await Assert.That(result).IsEqualTo("error:XPTY0004");
    }

    private sealed class FakeTypedValidator : FakeValidatorBase, IXPathTypedDocumentValidator
    {
        internal List<(string Namespace, string Name)> Types { get; } = [];

        public bool HasType(string namespaceName, string localName) =>
            namespaceName == "urn:synthetic" && localName == "t";

        protected override void Record(XPathDocumentLoadOptions options)
        {
            if (options.XsdType is { } type)
            {
                Types.Add((type.NamespaceName, type.LocalName));
            }
        }
    }

    private sealed class FakeValidator : FakeValidatorBase
    {
        protected override void Record(XPathDocumentLoadOptions options) { }
    }

    private abstract class FakeValidatorBase : IXPathDocumentValidator
    {
        internal bool Valid { get; init; } = true;

        internal string? Request { get; init; }

        internal List<XPathSchemaValidation> Modes { get; } = [];

        internal IResourceResolver? Hints { get; private set; }

        internal ResourceStatus? HintStatus { get; private set; }

        protected abstract void Record(XPathDocumentLoadOptions options);

        public XPathValidatedDocument? Validate(
            XmlDocumentTree document,
            XPathDocumentLoadOptions options,
            IResourceResolver? hintResolver,
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            Modes.Add(options.XsdValidation);
            Record(options);
            Hints = hintResolver;
            if (Request is not null && hintResolver is not null)
            {
                var request = new ResourceRequest(ResourceKind.XPathDocument, Request, null, Request);
                using var result = hintResolver.Resolve(in request, cancellationToken);
                HintStatus = result.Status;
            }

            return Valid ? new XPathValidatedDocument(document, new FakeTypes()) : null;
        }
    }

    // Annotates every element as xs:integer with one fixed typed value.
    private sealed class FakeTypes : IXPathTypedDocument
    {
        public bool TryGetTypeAnnotation(in XPathNode node, out XdmTypeId type)
        {
            type = XdmTypeId.XsInteger;
            return node.Kind == XdmNodeKind.Element;
        }

        public bool TryGetTypedValue(in XPathNode node, out XdmSequence typedValue)
        {
            typedValue = XdmSequence.Create(XdmItem.FromInteger(7));
            return node.Kind == XdmNodeKind.Element;
        }

        public bool HasTypedValue(in XPathNode node) => true;

        public bool IsNilled(in XPathNode node) => false;
    }
}
