namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flow.Validate;

using System.Globalization;
using System.Text;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Tests.Unit.Modules;

/// <summary>The validate expression of a host that opted in to schema awareness (#3521): it validates through the validator of the host and reads nothing itself.</summary>
public class ValidateExpressionTests
{
    private const string Document = "<r xmlns='urn:t'><a>1</a></r>";

    private sealed class Resolver : IXQuerySchemaResolver
    {
        public int Requests { get; private set; }

        public bool TryResolve(
            string targetNamespace,
            string? locationHint,
            CancellationToken token,
            out string? source
        )
        {
            token.ThrowIfCancellationRequested();
            Requests++;
            source = "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"/>";
            return true;
        }
    }

    // A validator that records what the engine asks for and answers with a fixed outcome.
    private sealed class FakeValidator(bool valid, string? rule = null, bool knowsType = true)
        : IXPathSchemaAssemblingValidator
    {
        public XPathXsdValidatorOptions? Options { get; private set; }

        public IResourceResolver? Resolver { get; private set; }

        public int Validations { get; private set; }

        public XPathValidatedDocument? Validate(
            XmlDocumentTree document,
            XPathDocumentLoadOptions options,
            IResourceResolver? hintResolver,
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }

        public IXPathAssembledSchema? Assemble(
            XPathXsdValidatorOptions options,
            IResourceResolver? resolver,
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            Options = options;
            Resolver = resolver;
            return knowsType ? new Assembled(this, valid, rule) : null;
        }

        private sealed class Assembled(FakeValidator owner, bool valid, string? rule) : IXPathAssembledSchema
        {
            public XPathXsdOutcome Validate(XmlNode node, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                owner.Validations++;
                if (!valid)
                {
                    return new XPathXsdOutcome(false, null, default, [new XPathXsdIssue("invalid", rule, null, 0, 0)]);
                }

                // The copy is a tree of its own, as the real validator returns it.
                var tree = XmlDocumentLoader.LoadFromMemory(Encoding.UTF8.GetBytes(Document));
                var root = node.Kind == XmlNodeKind.Document ? tree.Document : tree.Document.FirstChild;
                return new XPathXsdOutcome(true, new XPathValidatedDocument(tree, new NoTypes()), root, []);
            }
        }
    }

    private sealed class NoTypes : IXPathTypedDocument
    {
        public bool TryGetTypeAnnotation(in XPathNode node, out XdmTypeId type)
        {
            type = XdmTypeId.Untyped;
            return false;
        }

        public bool TryGetTypedValue(in XPathNode node, out XdmSequence typedValue)
        {
            typedValue = XdmSequence.Empty;
            return false;
        }

        public bool HasTypedValue(in XPathNode node) => true;

        public bool IsNilled(in XPathNode node) => false;
    }

    private static XQueryStaticContext Statics(IXQuerySchemaResolver? resolver) =>
        XQueryStaticContext
            .Default.ToBuilder()
            .WithVersion(XQueryVersion.V30)
            .WithNamespace("t", "urn:t")
            .WithSchemaResolver(resolver)
            .Build();

    private static string Compile(string query, IXQuerySchemaResolver? resolver) =>
        XQueryExpression.TryCompile(query, Statics(resolver)) is { Expression: null } failed
            ? failed.Diagnostic.Code
            : string.Empty;

    private sealed record Outcome(string Value, string Code);

    private static Outcome Run(
        string query,
        IXPathDocumentValidator? validator,
        IXQuerySchemaResolver? resolver = null,
        string? source = Document
    )
    {
        var compiled = XQueryExpression.TryCompile(query, Statics(resolver));
        if (compiled.Expression is null)
        {
            return new Outcome(string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XQueryEvaluationContext { SchemaValidator = validator };
            if (source is not null)
            {
                var tree = XmlDocumentLoader.LoadFromMemory(Encoding.UTF8.GetBytes(source));
                context.SetContextItem(XdmItem.FromNode(new XPathNode(tree.Document)));
            }

            var result = compiled.Expression.Evaluate(context);
            return new Outcome(
                result.Count == 1 && result[0].TryGetNode(out var node)
                    ? node.Kind.ToString()
                    : result.Count.ToString(CultureInfo.InvariantCulture),
                string.Empty
            );
        }
        catch (XQueryException failure)
        {
            return new Outcome(string.Empty, failure.Code);
        }
    }

    [Test]
    [Arguments("validate { . }")]
    [Arguments("validate lax { . }")]
    [Arguments("validate strict { . }")]
    [Arguments("validate type t:x { . }")]
    public async Task Validate_WithoutTheOptIn_StaysXQST0075(string query) =>
        await Assert.That(Compile(query, null)).IsEqualTo("XQST0075");

    [Test]
    [Arguments("validate { . }")]
    [Arguments("validate lax { . }")]
    [Arguments("validate strict { . }")]
    [Arguments("validate type t:x { . }")]
    [Arguments("validate type Q{urn:t}x { . }")]
    public async Task Validate_WithTheOptIn_Compiles(string query) =>
        await Assert.That(Compile(query, new Resolver())).IsEqualTo(string.Empty);

    [Test]
    public async Task Validate_WithTheOptInButWithoutAValidator_FailsClosedWithXQST0075()
    {
        var result = Run("validate lax { . }", null, new Resolver());

        await Assert.That(result.Code).IsEqualTo("XQST0075");
    }

    [Test]
    public async Task Validate_WithAValidatorButWithoutTheOptIn_StaysXQST0075()
    {
        var validator = new FakeValidator(valid: true);

        var result = Run("validate lax { . }", validator, null);

        await Assert.That(result.Code).IsEqualTo("XQST0075");
        await Assert.That(validator.Validations).IsEqualTo(0);
    }

    [Test]
    public async Task Validate_WithAValidValidation_ReturnsTheTypedDocumentNode()
    {
        var validator = new FakeValidator(valid: true);

        var result = Run("validate strict { . }", validator, new Resolver());

        await Assert.That(result.Value).IsEqualTo("Document");
        await Assert.That(result.Code).IsEqualTo(string.Empty);
        await Assert.That(validator.Validations).IsEqualTo(1);
    }

    [Test]
    public async Task Validate_AnElement_ReturnsAnElementNode()
    {
        var validator = new FakeValidator(valid: true);

        var result = Run("validate lax { /*:r }", validator, new Resolver());

        await Assert.That(result.Value).IsEqualTo("Element");
        await Assert.That(result.Code).IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments("validate { . }", "Strict")]
    [Arguments("validate strict { . }", "Strict")]
    [Arguments("validate lax { . }", "Lax")]
    [Arguments("validate type t:x { . }", "ByType")]
    public async Task Validate_AsksTheValidatorForTheModeOfTheExpression(string query, string mode)
    {
        var validator = new FakeValidator(valid: true);

        _ = Run(query, validator, new Resolver());

        await Assert.That(validator.Options!.Mode.ToString()).IsEqualTo(mode);
        await Assert.That(validator.Options.ReturnTypedNode).IsTrue();
        await Assert.That(validator.Options.ReturnErrorDetails).IsTrue();
    }

    [Test]
    [Arguments("validate type t:x { . }")]
    [Arguments("validate type Q{urn:t}x { . }")]
    public async Task ValidateType_ResolvesTheNameToAnExpandedName(string query)
    {
        var validator = new FakeValidator(valid: true);

        _ = Run(query, validator, new Resolver());

        await Assert.That(validator.Options!.TypeNamespace).IsEqualTo("urn:t");
        await Assert.That(validator.Options.TypeLocalName).IsEqualTo("x");
    }

    [Test]
    public async Task ValidateType_WithAnUndeclaredPrefix_IsXPST0081() =>
        await Assert.That(Compile("validate type nope:x { . }", new Resolver())).IsEqualTo("XPST0081");

    [Test]
    public async Task Validate_NeverLoadsAnythingBeyondTheDocument()
    {
        var validator = new FakeValidator(valid: true);
        var resolver = new Resolver();
        var source =
            "<r xmlns='urn:t' xmlns:xsi='http://www.w3.org/2001/XMLSchema-instance' xsi:schemaLocation='urn:t http://example.invalid/t.xsd'/>";

        _ = Run("validate lax { . }", validator, resolver, source);

        await Assert.That(validator.Options!.UseXsiSchemaLocation).IsFalse();
        await Assert.That(validator.Options.HintResolver).IsNull();
        await Assert.That(validator.Options.SchemaLocations).IsEmpty();
        await Assert.That(validator.Options.Schemas).IsEmpty();
        await Assert.That(validator.Options.UseImportedSchema).IsTrue();
        await Assert.That(validator.Resolver).IsNull();
        await Assert.That(resolver.Requests).IsEqualTo(0);
    }

    [Test]
    public async Task Validate_WithAnInvalidInstance_IsXQDY0027()
    {
        var result = Run(
            "validate strict { . }",
            new FakeValidator(valid: false, rule: "cvc-datatype-valid"),
            new Resolver()
        );

        await Assert.That(result.Code).IsEqualTo("XQDY0027");
    }

    [Test]
    public async Task ValidateStrict_WithoutAnElementDeclaration_IsXQDY0084()
    {
        var result = Run(
            "validate strict { . }",
            new FakeValidator(valid: false, rule: "cvc-assess-elt.1"),
            new Resolver()
        );

        await Assert.That(result.Code).IsEqualTo("XQDY0084");
    }

    [Test]
    public async Task ValidateLax_WithoutAnElementDeclaration_IsNotXQDY0084()
    {
        var result = Run(
            "validate lax { . }",
            new FakeValidator(valid: false, rule: "cvc-assess-elt.1"),
            new Resolver()
        );

        await Assert.That(result.Code).IsEqualTo("XQDY0027");
    }

    [Test]
    public async Task ValidateType_WithAnUnknownType_IsXQST0104()
    {
        var result = Run("validate type t:x { . }", new FakeValidator(valid: true, knowsType: false), new Resolver());

        await Assert.That(result.Code).IsEqualTo("XQST0104");
    }

    [Test]
    [Arguments("validate lax { 1 }")]
    [Arguments("validate lax { () }")]
    [Arguments("validate lax { (., .) }")]
    [Arguments("validate lax { //*:a/text() }")]
    [Arguments("validate lax { //*:a/@* }")]
    public async Task Validate_WithAnOperandThatIsNotOneDocumentOrElement_IsXQTY0030(string query)
    {
        var validator = new FakeValidator(valid: true);

        var result = Run(query, validator, new Resolver(), "<r xmlns='urn:t' b='1'><a b='2'>1</a></r>");

        await Assert.That(result.Code).IsEqualTo("XQTY0030");
        await Assert.That(validator.Validations).IsEqualTo(0);
    }

    [Test]
    [Arguments("<a/>, <b/>")]
    [Arguments("text { 'x' }")]
    public async Task Validate_WithAConstructedOperand_ChecksItsShape(string operand)
    {
        var validator = new FakeValidator(valid: true);

        var result = Run($"validate lax {{ document {{ {operand} }} }}", validator, new Resolver(), null);

        await Assert.That(result.Code).IsEqualTo("XQDY0061");
        await Assert.That(validator.Validations).IsEqualTo(0);
    }

    [Test]
    public async Task Validate_WithADocumentOfOneElementAndComments_IsValidated()
    {
        var validator = new FakeValidator(valid: true);

        var result = Run("validate lax { document { <!--c-->, <a/>, <?p x?> } }", validator, new Resolver(), null);

        await Assert.That(result.Code).IsEqualTo(string.Empty);
        await Assert.That(validator.Validations).IsEqualTo(1);
    }

    [Test]
    public async Task Validate_InsideADirectConstructorAndAFunctionBody_IsAccepted()
    {
        var validator = new FakeValidator(valid: true);

        var constructor = Run("<x>{ validate lax { . } }</x>", validator, new Resolver());
        var function = Run(
            "declare function local:v($n) { validate lax { $n } }; local:v(.)",
            validator,
            new Resolver()
        );

        await Assert.That(constructor.Code).IsEqualTo(string.Empty);
        await Assert.That(function.Code).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Validate_InALibraryModule_StaysXQST0075(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var module = XQueryExpression.TryCompile(
            "import module namespace m = 'urn:m' at 'm.xq'; 1",
            XQueryStaticContext
                .Default.ToBuilder()
                .WithVersion(XQueryVersion.V30)
                .WithSchemaResolver(new Resolver())
                .WithModuleResolver(
                    new SingleModule("module namespace m = 'urn:m'; declare function m:v($n) { validate lax { $n } };")
                )
                .Build(),
            cancellationToken
        );

        await Assert.That(module.Expression).IsNull();
        await Assert.That(module.Diagnostic.Code).IsEqualTo("XQST0075");
    }

    [Test]
    public async Task Validate_InAModuleThatLoadXQueryModuleLoads_IsRejectedAsAStaticErrorOfTheModule(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var modules = new DynamicModuleFixture.DynamicResolver().Add(
            "urn:m",
            "module namespace m = 'urn:m'; declare function m:v($n) { validate lax { $n } };"
        );
        var statics = XQueryStaticContext
            .Default.ToBuilder()
            .WithVersion(XQueryVersion.V31)
            .WithSchemaResolver(new Resolver())
            .WithModuleResolver(modules)
            .Build();
        var compiled = XQueryExpression.TryCompile("load-xquery-module('urn:m')", statics, cancellationToken);

        using var context = new XQueryEvaluationContext { SchemaValidator = new FakeValidator(valid: true) };
        var result = compiled.Expression!.TryEvaluate(context);

        await Assert.That(result.Diagnostic.Code).IsEqualTo("FOQM0003");
    }

    private sealed class SingleModule(string text) : IXQueryModuleResolver
    {
        public bool TryResolve(
            string targetNamespace,
            string? locationHint,
            CancellationToken cancellationToken,
            out string? moduleSource
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            moduleSource = text;
            return true;
        }
    }
}
