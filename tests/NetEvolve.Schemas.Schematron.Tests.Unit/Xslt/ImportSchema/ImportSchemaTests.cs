namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.ImportSchema;

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Bindings.Xslt1;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:import-schema</c> with a fake importer (DEF-11, #23): the declaration is read, its schema is fetched through the resolver and
/// handed to the importer, and every failure is a build issue; without an importer the element stays unsupported.
/// </summary>
public class ImportSchemaTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private sealed class EmptyProvider : IXPathSchemaProvider
    {
        public bool TryGetSimpleType(in XPathQName name, out IXPathSchemaType? type)
        {
            type = null;
            return false;
        }

        public bool TryGetElementDeclaration(in XPathQName name, out IXPathElementDeclaration? declaration)
        {
            declaration = null;
            return false;
        }

        public bool TryGetAttributeDeclaration(in XPathQName name, out IXPathAttributeDeclaration? declaration)
        {
            declaration = null;
            return false;
        }
    }

    private sealed class Importer(Exception? failure = null) : ISchematronSchemaImporter
    {
        internal List<SchematronSchemaImportRequest> Requests { get; } = [];

        public IXPathSchemaProvider Import(SchematronSchemaImportRequest request)
        {
            Requests.Add(request);
            return failure is null ? new EmptyProvider() : throw failure;
        }
    }

    private static string Schema(string declarations, string test = "true()") =>
        Wrap(
            declarations
                + $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">F.</assert></rule></pattern>",
            $" queryBinding=\"xslt3\" schematronEdition=\"2025\" {Xsl}"
        );

    private static InMemoryResourceResolver Files() =>
        new InMemoryResourceResolver()
            .Add("file:///one.xsd", Encoding.UTF8.GetBytes("<one/>"))
            .Add("file:///two.xsd", Encoding.UTF8.GetBytes("<two/>"));

    private static SchematronValidatorBuilder Builder(string schema, Importer? importer, bool deny = false)
    {
        var builder = Pipeline.PipelineFixture.Builder(schema);
        if (!deny)
        {
            builder = builder.WithResolver(Files());
        }

        return importer is null ? builder : builder.WithSchemaImporter(importer);
    }

    private static string Import(string attributes) => $"<xsl:import-schema {attributes}/>";

    [Test]
    public async Task Import_PassesNamespaceSystemIdAndContentToTheImporter()
    {
        var importer = new Importer();

        _ = Builder(Schema(Import("namespace=\"urn:t\" schema-location=\"one.xsd\"")), importer).BuildNow();

        var request = importer.Requests.Single();
        await Assert.That(request.NamespaceName).IsEqualTo("urn:t");
        await Assert.That(request.SystemId).IsEqualTo("file:///one.xsd");
        await Assert.That(Encoding.UTF8.GetString(request.Content.Span)).IsEqualTo("<one/>");
    }

    [Test]
    public async Task Import_WithoutANamespace_HasANullNamespaceName()
    {
        var importer = new Importer();

        _ = Builder(Schema(Import("schema-location=\"one.xsd\"")), importer).BuildNow();

        await Assert.That(importer.Requests.Single().NamespaceName).IsNull();
    }

    [Test]
    public async Task TwoImports_AreBothHandedToTheImporter_AndTheBuildSucceeds()
    {
        var importer = new Importer();
        var both = Import("schema-location=\"one.xsd\"") + Import("schema-location=\"two.xsd\"");

        _ = Builder(Schema(both, "(1 cast as xs:integer) = 1"), importer).BuildNow();

        await Assert.That(importer.Requests.Count).IsEqualTo(2);
    }

    [Test]
    [Arguments("schema-element(a)")]
    [Arguments("schema-attribute(b)")]
    [Arguments("t:Unknown")]
    public async Task SeveralProviders_AnswerAsOne_AndAnUnknownNameIsAnError(string type)
    {
        var importer = new Importer();
        var both = Import("schema-location=\"one.xsd\"") + Import("schema-location=\"two.xsd\"");
        var schema = Schema(both, $"(1) instance of {type}")
            .Replace("<pattern", "<ns prefix=\"t\" uri=\"urn:t\"/><pattern", StringComparison.Ordinal);

        var failure = Capture(() => _ = Builder(schema, importer).BuildNow());

        await Assert.That(failure.Issues).IsNotEmpty();
    }

    [Test]
    public async Task TwoDeclarationsOfOneSchema_AreImportedEach()
    {
        var importer = new Importer();
        var element = Import("schema-location=\"one.xsd\"");
        var schema = Schema(element + element);

        _ = Builder(schema, importer).BuildNow();

        await Assert.That(importer.Requests.Count).IsEqualTo(2);
    }

    [Test]
    public async Task ImportWithAFalseUseWhen_IsNotImported()
    {
        var importer = new Importer();

        _ = Builder(Schema(Import("schema-location=\"one.xsd\" use-when=\"false()\"")), importer).BuildNow();

        await Assert.That(importer.Requests).IsEmpty();
    }

    [Test]
    [Arguments("")]
    [Arguments("namespace=\"urn:t\"")]
    public async Task ImportWithoutASchemaLocation_IsUnsupported(string attributes)
    {
        var failure = Capture(() => _ = Builder(Schema(Import(attributes)), new Importer()).BuildNow());

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
        await Assert.That(failure.Issues.Single().Message).Contains("schema-location");
    }

    [Test]
    public async Task ImportWithAnInlineSchemaChild_IsUnsupported()
    {
        var inline =
            "<xsl:import-schema><xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"/></xsl:import-schema>";

        var failure = Capture(() => _ = Builder(Schema(inline), new Importer()).BuildNow());

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
    }

    [Test]
    public async Task ImportAsAChildOfAnInstruction_IsMisplaced()
    {
        var misplaced =
            "<xsl:variable name=\"v\" select=\"1\"><xsl:import-schema schema-location=\"one.xsd\"/></xsl:variable>";

        var failure = Capture(() => _ = Builder(Schema(misplaced), new Importer()).BuildNow());

        await Assert.That(failure.Issues).IsNotEmpty();
    }

    [Test]
    public async Task WithoutAnImporter_ImportSchemaIsUnsupported()
    {
        var failure = Capture(() => _ = Builder(Schema(Import("schema-location=\"one.xsd\"")), null).BuildNow());

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
        await Assert.That(failure.Issues.Single().Message).Contains("xsl:import-schema");
    }

    [Test]
    public async Task DenyAllResolver_FailsTheBuildWithoutCallingTheImporter()
    {
        var importer = new Importer();
        var schema = Schema(Import("schema-location=\"one.xsd\""));

        var failure = Capture(() => _ = Builder(schema, importer, deny: true).BuildNow());

        await Assert.That(failure.Issues).IsNotEmpty();
        await Assert.That(importer.Requests).IsEmpty();
    }

    [Test]
    public async Task MissingResource_FailsTheBuildWithoutCallingTheImporter()
    {
        var importer = new Importer();

        var failure = Capture(() => _ = Builder(Schema(Import("schema-location=\"none.xsd\"")), importer).BuildNow());

        await Assert.That(failure.Issues).IsNotEmpty();
        await Assert.That(importer.Requests).IsEmpty();
    }

    [Test]
    public async Task ImporterThatThrowsACompilationException_FailsTheBuildWithItsMessage()
    {
        var issue = new ValidationIssue(
            SchematronDiagnosticCodes.ModuleInvalid,
            IssueSeverity.Error,
            "Bad schema.",
            default
        );
        var importer = new Importer(new SchemaCompilationException([issue]));

        var failure = Capture(() => _ = Builder(Schema(Import("schema-location=\"one.xsd\"")), importer).BuildNow());

        await Assert.That(failure.Issues.Single().Message).Contains("Bad schema.");
    }

    [Test]
    public async Task XPath10Binding_DerivesABindingWithTheSchemaProvider()
    {
        var binding = new XPath10QueryBinding("xslt", allowsXsltInstructions: true);

        var derived = binding.WithSchemaProvider(new EmptyProvider());

        await Assert.That(derived.Name).IsEqualTo("xslt");
        await Assert.That(derived).IsNotSameReferenceAs(binding);
    }

    [Test]
    public async Task Builder_RejectsANullImporter() =>
        await Assert
            .That(() => Pipeline.PipelineFixture.Builder(Schema(string.Empty)).WithSchemaImporter(null!))
            .Throws<ArgumentNullException>();
}
