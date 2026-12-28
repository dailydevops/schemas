namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Diagnostics;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The document load options of <c>xsl:source-document</c> and <c>xsl:merge-source</c> under <c>xslt4</c> (#2986, slice 6): each
/// attribute reaches the loader of <c>document()</c>, so the resolver, the limits, and <c>trust-external</c> keep their rules.
/// </summary>
public class SourceDocumentLoadOptionTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Includes =
        "<r xmlns:xi=\"http://www.w3.org/2001/XInclude\"><xi:include href=\"part.xml\"/></r>";

    private static string Source(string attributes, string select) =>
        "<xsl:function name=\"f:run\" as=\"xs:string*\">"
        + $"<xsl:source-document href=\"data.xml\" {attributes}><xsl:sequence select=\"string({select})\"/></xsl:source-document></xsl:function>";

    private static string Merge(string attributes) =>
        "<xsl:function name=\"f:run\" as=\"xs:string*\"><xsl:merge>"
        + $"<xsl:merge-source for-each-source=\"'data.xml'\" select=\"r/text()\" {attributes}><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\"string(count(current-merge-group()))\"/></xsl:merge-action></xsl:merge></xsl:function>";

    private static string Schema(string binding, string function, string expected) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>"
                + function
                + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"string-join(f:run(), ',') = '{expected}'\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\""
        );

    private static InMemoryResourceResolver Resolver(string data, string? part = null)
    {
        var resolver = new InMemoryResourceResolver().Add("file:///schemas/data.xml", Encoding.UTF8.GetBytes(data));
        return part is null ? resolver : resolver.Add("file:///schemas/part.xml", Encoding.UTF8.GetBytes(part));
    }

    private static ISchematronValidator Build(string function, string expected, IResourceResolver resolver) =>
        Builder(Schema("xslt4", function, expected), "file:///schemas/source.sch").WithResolver(resolver).BuildNow();

    [Test]
    [Arguments("strip-space=\"all\"", "0")]
    [Arguments("strip-space=\"none\"", "2")]
    [Arguments("strip-space=\"conditional\"", "2")]
    [Arguments("", "2")]
    public async Task SourceDocument_StripSpace_ControlsWhitespaceOnlyText(string attributes, string expected)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        ArgumentNullException.ThrowIfNull(expected);

        var validator = Build(Source(attributes, "count(r/text())"), expected, Resolver("<r> <a/> </r>"));

        await Assert.That(Validate(validator, "<doc/>").IsValid).IsTrue().Because(attributes);
    }

    [Test]
    [Arguments("strip-space=\"all\"", "")]
    [Arguments("strip-space=\"none\"", "1")]
    public async Task MergeSource_StripSpace_ControlsTheLoadedDocument(string attributes, string expected)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        ArgumentNullException.ThrowIfNull(expected);

        var validator = Build(Merge(attributes), expected, Resolver("<r> </r>"));

        await Assert.That(Validate(validator, "<doc/>").IsValid).IsTrue().Because(attributes);
    }

    [Test]
    public async Task SourceDocument_XIncludeWithTrustExternal_MergesTheIncludedResource()
    {
        var resolver = Resolver(Includes, "<p>x</p>");
        var validator = Build(Source("xinclude=\"yes\" trust-external=\"yes\"", "r"), "x", resolver);

        await Assert.That(Validate(validator, "<doc/>").IsValid).IsTrue();
    }

    [Test]
    public async Task SourceDocument_XIncludeWithoutTrustExternal_IsAnEvaluationErrorAndRequestsNoTarget()
    {
        var validator = Build(Source("xinclude=\"yes\"", "r"), "x", Resolver(Includes, "<p>x</p>"));

        var result = Validate(validator, "<doc/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationFailed);
    }

    [Test]
    public async Task SourceDocument_XIncludeOff_LeavesTheIncludeElement()
    {
        var validator = Build(Source("trust-external=\"yes\"", "r"), string.Empty, Resolver(Includes, "<p>x</p>"));

        await Assert.That(Validate(validator, "<doc/>").IsValid).IsTrue();
    }

    [Test]
    public async Task SourceDocument_TrustExternal_NeverOverridesARefusalOfTheResolver()
    {
        var validator = Build(
            Source("trust-external=\"yes\" xinclude=\"yes\"", "r"),
            "x",
            DenyAllResourceResolver.Instance
        );

        var result = Validate(validator, "<doc/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationFailed);
    }

    [Test]
    [Arguments("retain-location=\"true\"")]
    [Arguments("use-xsi-schema-location=\"1\"")]
    [Arguments("dtd-validation=\"no\" retain-location=\"no\" use-xsi-schema-location=\"false\" xinclude=\"0\"")]
    public async Task SourceDocument_OtherOptions_ReachTheLoaderAndLoadAPlainDocument(string attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);

        var validator = Build(Source(attributes, "r"), "v", Resolver("<r>v</r>"));

        await Assert.That(Validate(validator, "<doc/>").IsValid).IsTrue().Because(attributes);
    }

    [Test]
    public async Task SourceDocument_DtdValidation_LoadsAValidDocumentAndFailsAnInvalidOne()
    {
        const string valid = "<!DOCTYPE r [<!ELEMENT r (#PCDATA)>]><r>v</r>";
        const string invalid = "<!DOCTYPE r [<!ELEMENT r EMPTY>]><r>v</r>";
        var function = Source("dtd-validation=\"yes\"", "r");

        await Assert.That(Validate(Build(function, "v", Resolver(valid)), "<doc/>").IsValid).IsTrue();

        var result = Validate(Build(function, "v", Resolver(invalid)), "<doc/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationFailed);

        // Without a document type declaration there is nothing to validate against, so the load fails; the plain load of the same bytes works.
        var plain = Resolver("<r>v</r>");

        await Assert.That(Validate(Build(function, "v", plain), "<doc/>").IsValid).IsFalse();
        await Assert.That(Validate(Build(Source(string.Empty, "r"), "v", plain), "<doc/>").IsValid).IsTrue();
    }

    [Test]
    [Arguments("xinclude=\"maybe\"")]
    [Arguments("strip-space=\"sometimes\"")]
    public async Task SourceDocument_InvalidValue_IsAStaticError(string attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);

        var failure = BuildFailure(Schema("xslt4", Source(attributes, "r"), "v"));

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    [Arguments("trust-external=\"{true()}\"")]
    public async Task SourceDocument_AttributeValueTemplate_IsTheUnsupportedConstructError(string attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);

        var failure = BuildFailure(Schema("xslt4", Source(attributes, "r"), "v"));

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
    }

    [Test]
    [Arguments("xinclude=\"maybe\"")]
    [Arguments("strip-space=\"sometimes\"")]
    public async Task MergeSource_InvalidValue_IsAStaticError(string attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);

        var failure = BuildFailure(Schema("xslt4", Merge(attributes), "0"));

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    [Arguments("stable=\"maybe\"")]
    [Arguments("stable=\"maybe\" streamable=\"yes\"")]
    public async Task SourceDocument_InvalidStable_IsAStaticError(string attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);

        var failure = BuildFailure(Schema("xslt4", Source(attributes, "r"), "v"));

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    public async Task SourceDocument_InvalidStableUnderXslt3_IsIgnored()
    {
        var validator = Builder(Schema("xslt3", Source("stable=\"maybe\"", "r"), "v"), "file:///schemas/source.sch")
            .WithResolver(Resolver("<r>v</r>"))
            .BuildNow();

        await Assert.That(Validate(validator, "<doc/>").IsValid).IsTrue();
    }

    [Test]
    [Arguments("stable=\"yes\"")]
    [Arguments("stable=\"yes\" strip-space=\"all\"")]
    public async Task SourceDocument_Stable_TwoLoadsReturnTheSameNode(string attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);

        var load =
            $"<xsl:source-document href=\"data.xml\" {attributes}><xsl:sequence select=\".\"/></xsl:source-document>";
        var function =
            $"<xsl:function name=\"f:load\" as=\"node()\">{load}</xsl:function>"
            + "<xsl:function name=\"f:run\" as=\"xs:string*\"><xsl:sequence select=\"string(f:load() is f:load())\"/></xsl:function>";

        var validator = Build(function, "true", Resolver("<r>v</r>"));

        await Assert.That(Validate(validator, "<doc/>").IsValid).IsTrue().Because(attributes);
    }

    [Test]
    public async Task MergeSource_XIncludeWithTrustExternal_MergesTheIncludedResource()
    {
        var validator = Build(
            Merge("xinclude=\"yes\" trust-external=\"yes\" strip-space=\"all\"")
                .Replace("r/text()", "r/p/text()", StringComparison.Ordinal),
            "1",
            Resolver(Includes, "<p>x</p>")
        );

        await Assert.That(Validate(validator, "<doc/>").IsValid).IsTrue();
    }
}
