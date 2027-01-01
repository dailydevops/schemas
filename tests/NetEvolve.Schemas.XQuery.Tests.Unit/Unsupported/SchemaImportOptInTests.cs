namespace NetEvolve.Schemas.XQuery.Tests.Unit.Unsupported;

using System.Threading;
using NetEvolve.Schemas.XQuery.Api;

public class SchemaImportOptInTests
{
    private sealed class RecordingResolver(bool found) : IXQuerySchemaResolver
    {
        public List<(string Namespace, string? Hint)> Requests { get; } = [];

        public bool TryResolve(
            string targetNamespace,
            string? locationHint,
            CancellationToken cancellationToken,
            out string? schemaSource
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add((targetNamespace, locationHint));
            schemaSource = found ? "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"/>" : null;
            return found;
        }
    }

    private static string CodeOf(
        string query,
        IXQuerySchemaResolver? resolver,
        XQueryVersion version = XQueryVersion.V30
    )
    {
        var context = XQueryStaticContext.Default.ToBuilder().WithVersion(version).WithSchemaResolver(resolver).Build();
        var result = XQueryExpression.TryCompile(query, context);
        return result.Expression is null ? result.Diagnostic.Code : string.Empty;
    }

    [Test]
    public async Task ImportSchema_WithoutAResolver_StaysXQST0009() =>
        await Assert.That(CodeOf("import schema \"urn:x\"; 1", null)).IsEqualTo("XQST0009");

    [Test]
    public async Task ImportSchema_WithAResolver_IsAccepted()
    {
        var resolver = new RecordingResolver(found: true);

        await Assert.That(CodeOf("import schema \"urn:x\"; 1", resolver)).IsEqualTo(string.Empty);
        await Assert.That(resolver.Requests).HasSingleItem();
        await Assert.That(resolver.Requests[0]).IsEqualTo(("urn:x", (string?)null));
    }

    [Test]
    public async Task ImportSchema_AsksOncePerHint_InOrder()
    {
        var resolver = new RecordingResolver(found: true);

        _ = CodeOf("import schema \"urn:x\" at \"a.xsd\", \"b.xsd\"; 1", resolver);

        await Assert
            .That(resolver.Requests.Select(r => r.Hint ?? string.Empty).ToArray())
            .IsEquivalentTo(["a.xsd", "b.xsd"]);
    }

    [Test]
    public async Task ImportSchema_WhenTheResolverDenies_IsXQST0059() =>
        await Assert
            .That(CodeOf("import schema \"urn:x\"; 1", new RecordingResolver(found: false)))
            .IsEqualTo("XQST0059");

    [Test]
    public async Task ImportSchema_WithTheSameNamespaceTwice_IsXQST0058() =>
        await Assert
            .That(CodeOf("import schema \"urn:x\"; import schema \"urn:x\"; 1", new RecordingResolver(found: true)))
            .IsEqualTo("XQST0058");

    [Test]
    public async Task ImportSchema_WithAPrefix_BindsThePrefix() =>
        await Assert
            .That(
                CodeOf(
                    "import schema namespace p = \"urn:x\"; declare namespace p = \"urn:y\"; 1",
                    new RecordingResolver(found: true)
                )
            )
            .IsEqualTo("XQST0033");

    [Test]
    [Arguments("import schema namespace xml = \"urn:x\"; 1", "XQST0070")]
    [Arguments("import schema namespace p = \"\"; 1", "XQST0057")]
    [Arguments("import schema \"urn:x\" at \"%gg\"; 1", "XQST0046")]
    public async Task ImportSchema_StaticErrorsOfTheDeclaration_WinOverTheResolver(string query, string code)
    {
        var resolver = new RecordingResolver(found: true);

        await Assert.That(CodeOf(query, resolver)).IsEqualTo(code);
        await Assert.That(resolver.Requests).IsEmpty();
    }

    [Test]
    public async Task TwoContexts_OneOptedIn_DoNotLeak()
    {
        var resolver = new RecordingResolver(found: true);

        await Assert.That(CodeOf("import schema \"urn:x\"; 1", resolver)).IsEqualTo(string.Empty);
        await Assert.That(CodeOf("import schema \"urn:x\"; 1", null)).IsEqualTo("XQST0009");
    }

    [Test]
    public async Task Validate_WithAResolver_IsParsed_AndWithoutOneStaysXQST0075()
    {
        await Assert.That(CodeOf("validate lax { <a/> }", new RecordingResolver(found: true))).IsEqualTo(string.Empty);
        await Assert.That(CodeOf("validate lax { <a/> }", null)).IsEqualTo("XQST0075");
    }

    [Test]
    public async Task ImportSchema_WithAPrefix_MakesThePrefixUsable() =>
        await Assert
            .That(CodeOf("import schema namespace p = \"urn:x\"; <p:a/>", new RecordingResolver(found: true)))
            .IsEqualTo(string.Empty);

    [Test]
    public async Task ImportSchema_AsDefaultElementNamespace_MakesItTheDefault() =>
        await Assert
            .That(
                CodeOf(
                    "import schema default element namespace \"urn:x\"; declare default element namespace \"urn:y\"; 1",
                    new RecordingResolver(found: true)
                )
            )
            .IsEqualTo("XQST0066");

    [Test]
    public async Task ImportSchema_WithTheSamePrefixTwice_IsXQST0033() =>
        await Assert
            .That(
                CodeOf(
                    "import schema namespace p = \"urn:x\"; import schema namespace p = \"urn:y\"; 1",
                    new RecordingResolver(found: true)
                )
            )
            .IsEqualTo("XQST0033");

    [Test]
    public async Task ImportSchema_WithTheNoNamespaceDefault_ClearsTheDefaultElementNamespace() =>
        await Assert
            .That(CodeOf("import schema default element namespace \"\"; <a/>", new RecordingResolver(found: true)))
            .IsEqualTo(string.Empty);
}
