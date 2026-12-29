namespace NetEvolve.Schemas.XQuery.Tests.Unit.Api;

using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;

public sealed class XQueryApiSurfaceTests
{
    [Test]
    public async Task EvaluationContext_Settings_AreReadBack(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resources = new XPathResourceResolverAdapter(DenyAllResourceResolver.Instance);
        using var context = new XQueryEvaluationContext
        {
            ResourceResolver = resources,
            AllowExternalEntities = true,
            DefaultCollection = "urn:example:collection",
            MaxExternalResources = 3,
            CancellationToken = cancellationToken,
        };
        context.AvailableCollections.Add("urn:example:collection", ["urn:example:document"]);

        await Assert.That(context.ResourceResolver).IsSameReferenceAs(resources);
        await Assert.That(context.AllowExternalEntities).IsTrue();
        await Assert.That(context.DefaultCollection).IsEqualTo("urn:example:collection");
        await Assert.That(context.MaxExternalResources).IsEqualTo(3);
        await Assert.That(context.CancellationToken == cancellationToken).IsTrue();
        await Assert.That(context.AvailableCollections.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Exception_PublicConstructors_CarryAnEngineDiagnostic()
    {
        var inner = new InvalidOperationException();

        var empty = new XQueryException();
        var message = new XQueryException("boom");
        var wrapped = new XQueryException("boom", inner);

        await Assert.That(empty.Diagnostic.Message).IsEqualTo(string.Empty);
        await Assert.That(message.Message).IsEqualTo("boom");
        await Assert.That(message.Diagnostic.Message).IsEqualTo("boom");
        await Assert.That(message.ErrorObject).IsNull();
        await Assert.That(wrapped.InnerException).IsSameReferenceAs(inner);
        await Assert.That(wrapped.Diagnostic).IsEqualTo(message.Diagnostic);
    }

    [Test]
    public async Task Results_CompareUnequalAcrossValuesAndTypes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = XQueryExpression.TryCompile("1", cancellationToken: cancellationToken);
        var failed = XQueryExpression.TryCompile("1 +", cancellationToken: cancellationToken);
        using var context = new XQueryEvaluationContext();
        var one = compiled.Expression!.TryEvaluate(context);
        var two = XQueryExpression.Compile("2", cancellationToken: cancellationToken).TryEvaluate(context);

        await Assert.That(compiled != failed).IsTrue();
        await Assert.That(compiled.Equals((object)compiled)).IsTrue();
        await Assert.That(compiled.Equals("1")).IsFalse();
        await Assert.That(one != two).IsTrue();
        await Assert.That(one.Equals((object)one)).IsTrue();
        await Assert.That(one.Equals("1")).IsFalse();
        await Assert.That(one.GetHashCode()).IsEqualTo(one.GetHashCode());
    }

    [Test]
    public async Task StaticContext_StringBaseUriLibraryAndCollation_AreApplied(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

#pragma warning disable CA2234 // The string overload is under test.
        var builder = XQueryStaticContext.Default.ToBuilder().WithBaseUri("urn:example:base");
#pragma warning restore CA2234
        var statics = builder
            .WithNamespace("app", "urn:example:app")
            .WithLibrary(new XPathFunctionLibrary("app", [new AnswerFunction()]))
            .WithCollation(new OrdinalCollation())
            .WithDefaultCollation(OrdinalCollation.UriText)
            .Build();
        var expression = XQueryExpression.Compile(
            "concat(app:answer(), ' ', default-collation())",
            statics,
            cancellationToken: cancellationToken
        );
        using var context = new XQueryEvaluationContext();

        var result = expression.Evaluate(context);

        await Assert.That(statics.BaseUri!.OriginalString).IsEqualTo("urn:example:base");
        await Assert.That(result[0].TryGetString(out var text)).IsTrue();
        await Assert.That(text).IsEqualTo("42 " + OrdinalCollation.UriText);
    }

    [Test]
    public async Task Import_WithoutALocationHintOrText_IsNotResolved(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = XQueryStaticContext.Default.ToBuilder().WithModuleResolver(new NoText()).Build();

        var result = XQueryExpression.TryCompile(
            "import module namespace m = 'urn:example:m'; 1",
            statics,
            cancellationToken: cancellationToken
        );

        await Assert.That(result.Diagnostic.Code).IsEqualTo("XQST0059");
    }

    private sealed class NoText : IXQueryModuleResolver
    {
        public bool TryResolve(
            string targetNamespace,
            string? locationHint,
            CancellationToken cancellationToken,
            out string? moduleSource
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            moduleSource = null;
            return true;
        }
    }

    private sealed class OrdinalCollation() : XPathCollation(UriText)
    {
        public const string UriText = "urn:example:collation:ordinal";

        public override int Compare(string first, string second) => string.CompareOrdinal(first, second);

        public override bool StartsWith(ReadOnlySpan<char> text, ReadOnlySpan<char> value) => text.StartsWith(value);

        public override bool EndsWith(ReadOnlySpan<char> text, ReadOnlySpan<char> value) => text.EndsWith(value);

        public override bool TryFind(ReadOnlySpan<char> text, ReadOnlySpan<char> value, out int index, out int length)
        {
            index = text.IndexOf(value);
            length = value.Length;
            return index >= 0;
        }
    }

    private sealed class AnswerFunction() : XPathHostFunction(new XPathQName("urn:example:app", "answer"), 0, 0)
    {
        public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
        {
            invocation.Result = XdmSequence.Create(XdmItem.FromInteger(42));
            return XPathEvaluationStatus.Ok;
        }
    }
}
