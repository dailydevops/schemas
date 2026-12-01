namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The host registry of extension namespaces and their instructions (#1712): a registered instruction in a namespace that
/// <c>extension-element-prefixes</c> designates runs, an unregistered one keeps the XSLT 2.0 section 18.2 fallback rules.
/// </summary>
public class ExtensionInstructionRegistryTests
{
    private const string Attributes =
        " queryBinding=\"xslt2\" schematronEdition=\"2025\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:ex=\"urn:ex\"";

    private sealed class TextSink : ISchematronReportSink
    {
        internal List<string> Texts { get; } = [];

        public void Begin(in SchematronRunInfo info) { }

        public void ActivePattern(in SchematronPatternEvent pattern) { }

        public void FiredRule(in SchematronRuleEvent rule) { }

        public void ErrorOccurred(in SchematronErrorEvent errorEvent) { }

        public void Finish(in SchematronRunSummary summary) { }

        public void Finding(in SchematronFinding finding)
        {
            for (var i = 0; i < finding.Properties.Count; i++)
            {
                Texts.Add(finding.Properties.TextAt(i));
            }
        }
    }

    private static string Schema(string content, string propertyAttributes = "") =>
        Wrap(
            $"<properties><property id=\"p\"{propertyAttributes}>{content}</property></properties>"
                + "<pattern><rule context=\"a\"><assert test=\"false()\" properties=\"p\">Failed.</assert></rule></pattern>",
            Attributes
        );

    private static string Run(SchematronValidatorBuilder builder)
    {
        var sink = new TextSink();
        _ = Validate(builder.Build().WithReportSink(sink), "<a/>");
        return string.Join("|", sink.Texts);
    }

    private static SchematronValidatorBuilder Registered(string schema) =>
        Builder(schema)
            .WithExtensions(registry =>
                registry.Add("urn:ex", "hello", attributes => "hello " + attributes["who"] + "/" + attributes.Count)
            );

    [Test]
    public async Task RegisteredInstruction_DesignatedOnAnAncestor_Runs()
    {
        var schema = Schema("v=<ex:hello who=\"w\"/>", " xsl:extension-element-prefixes=\"ex\"");

        await Assert.That(Run(Registered(schema))).IsEqualTo("v=hello w/1");
    }

    [Test]
    public async Task RegisteredInstruction_DesignatedOnTheInstruction_Runs()
    {
        var schema = Schema("v=<ex:hello who=\"w\" xsl:extension-element-prefixes=\"ex\"/>");

        await Assert.That(Run(Registered(schema))).IsEqualTo("v=hello w/1");
    }

    [Test]
    public async Task RegisteredInstruction_WithAFallback_DoesNotRunTheFallback()
    {
        var schema = Schema(
            "v=<ex:hello who=\"w\"><xsl:fallback>nope</xsl:fallback></ex:hello>",
            " xsl:extension-element-prefixes=\"ex\""
        );

        await Assert.That(Run(Registered(schema))).IsEqualTo("v=hello w/1");
    }

    [Test]
    public async Task UnregisteredInstruction_WithAFallback_RunsTheFallback()
    {
        var schema = Schema(
            "v=<ex:hello><xsl:fallback>fb</xsl:fallback></ex:hello>",
            " xsl:extension-element-prefixes=\"ex\""
        );

        await Assert.That(Run(Builder(schema))).IsEqualTo("v=fb");
    }

    [Test]
    public async Task UnregisteredInstruction_WithoutAFallback_IsNes3204()
    {
        var schema = Schema("v=<ex:hello/>", " xsl:extension-element-prefixes=\"ex\"");

        var failure = BuildFailure(schema);

        await Assert.That(failure.Issues.Select(i => i.Code.ToString())).Contains("NES3204");
    }

    [Test]
    public async Task RegisteredInstruction_WithoutADesignation_IsNotAnExtensionInstruction()
    {
        // XSLT 2.0 section 14.3: only a designated namespace holds extension instructions; the element is a literal result element.
        var schema = Schema("v=<ex:hello who=\"w\"/>");

        await Assert.That(Run(Registered(schema))).IsEqualTo("v=");
    }

    [Test]
    public async Task WithExtensions_NullConfigure_Throws() =>
        await Assert.That(() => Builder(Schema("v")).WithExtensions(null!)).Throws<ArgumentNullException>();

    [Test]
    public async Task RegisteredInstruction_LastRegistrationWins()
    {
        var schema = Schema("v=<ex:hello/>", " xsl:extension-element-prefixes=\"ex\"");
        var builder = Builder(schema)
            .WithExtensions(registry => registry.Add("urn:ex", "hello", _ => "one").Add("urn:ex", "hello", _ => "two"));

        await Assert.That(Run(builder)).IsEqualTo("v=two");
    }

    [Test]
    public async Task Add_NullOrEmptyArguments_Throw()
    {
        await Assert
            .That(() => Builder(Schema("v")).WithExtensions(r => r.Add(null!, "hello", _ => "")))
            .Throws<ArgumentNullException>();
        await Assert
            .That(() => Builder(Schema("v")).WithExtensions(r => r.Add("urn:ex", null!, _ => "")))
            .Throws<ArgumentNullException>();
        await Assert
            .That(() => Builder(Schema("v")).WithExtensions(r => r.Add("urn:ex", "hello", null!)))
            .Throws<ArgumentNullException>();
        await Assert
            .That(() => Builder(Schema("v")).WithExtensions(r => r.Add("", "hello", _ => "")))
            .Throws<ArgumentException>();
    }

    [Test]
    [Arguments("http://www.w3.org/1999/XSL/Transform")]
    [Arguments("http://purl.oclc.org/dsdl/schematron")]
    public async Task Add_XsltOrSchematronNamespace_Throws(string namespaceName)
    {
        ArgumentNullException.ThrowIfNull(namespaceName);

        await Assert
            .That(() => Builder(Schema("v")).WithExtensions(r => r.Add(namespaceName, "hello", _ => "")))
            .Throws<ArgumentException>();
    }
}
