namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Streaming;

using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Schematron.Xslt.Streaming;
using NetEvolve.Schemas.Testing.Fakes;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The <see cref="SchematronCompileOptions.Streaming"/> switch: <c>Strict</c> fails the build with XTSE3430 for a
/// <c>streamable="yes"</c> construct that is not guaranteed streamable, the other modes evaluate it on a tree.
/// </summary>
public class StreamingModeTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static string Source(string body) =>
        "<xsl:function name=\"f:run\" as=\"item()*\">"
        + $"<xsl:source-document href=\"list.xml\" streamable=\"yes\">{body}</xsl:source-document></xsl:function>";

    private static string Accumulator(string rule, string initial = "0") =>
        $"<xsl:accumulator name=\"c\" initial-value=\"{initial}\" streamable=\"yes\">{rule}</xsl:accumulator>";

    private static SchematronValidatorBuilder Builder(
        string declarations,
        SchematronStreamingMode mode,
        string test = "true()"
    ) =>
        SchemaValidator
            .ForSchematron(
                Wrap(
                        "<ns prefix=\"f\" uri=\"urn:f\"/>"
                            + declarations
                            + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
                        $" queryBinding=\"xslt3\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
                    )
                    .AsSpan(),
                SchemaSystemId,
                new SchematronCompileOptions { Streaming = mode }
            )
            .WithResolver(
                new InMemoryResourceResolver().Add(
                    "file:///list.xml",
                    Encoding.UTF8.GetBytes("<list><i n=\"1\">1</i><i n=\"2\">3</i></list>")
                )
            );

    [Test]
    public async Task Default_IsFallback()
    {
        await Assert.That(SchematronCompileOptions.Default.Streaming).IsEqualTo(SchematronStreamingMode.Fallback);
        await Assert.That(new SchematronCompileOptions().Streaming).IsEqualTo(SchematronStreamingMode.Fallback);
    }

    [Test]
    [Arguments("<xsl:sequence select=\"sum(list/i)\"/>")]
    [Arguments("<xsl:value-of select=\"list/i\" separator=\"{','}\"/>")]
    [Arguments("<xsl:copy-of select=\"list/i\"/>")]
    [Arguments("<xsl:for-each select=\"list/i\"><out n=\"{@n}\"><xsl:value-of select=\".\"/></out></xsl:for-each>")]
    [Arguments("<xsl:for-each select=\".//i\"><xsl:sequence select=\"string(@n)\"/></xsl:for-each>")]
    [Arguments(
        "<xsl:iterate select=\"list/i\"><xsl:param name=\"t\" select=\"0\"/>"
            + "<xsl:on-completion select=\"$t\"/>"
            + "<xsl:next-iteration><xsl:with-param name=\"t\" select=\"$t + number(.)\"/></xsl:next-iteration></xsl:iterate>"
    )]
    [Arguments("<xsl:if test=\"list\"><a/></xsl:if>")]
    [Arguments(
        "<xsl:choose><xsl:when test=\"false()\"><xsl:sequence select=\"count(list/i)\"/></xsl:when>"
            + "<xsl:otherwise><xsl:sequence select=\"sum(list/i)\"/></xsl:otherwise></xsl:choose>"
    )]
    [Arguments("<xsl:variable name=\"n\" select=\"count(list/i)\"/><xsl:sequence select=\"$n\"/>")]
    [Arguments("<xsl:element name=\"a\"><xsl:attribute name=\"n\" select=\"count(list/i)\"/></xsl:element>")]
    [Arguments("<xsl:text>x</xsl:text><!-- note --><a>plain</a>")]
    [Arguments("<x:a xmlns:x=\"urn:x\" n=\"{{literal}}\"/>")]
    [Arguments("<xsl:value-of><xsl:sequence select=\"count(list/i)\"/></xsl:value-of>")]
    [Arguments("<xsl:variable name=\"v\"><a/></xsl:variable>")]
    [Arguments("<xsl:comment>note</xsl:comment><xsl:processing-instruction name=\"p\" select=\"1\"/>")]
    [Arguments("<xsl:namespace name=\"p\" select=\"'urn:p'\"/>")]
    [Arguments("<xsl:choose><!-- note --><xsl:when test=\"true()\"><a/></xsl:when></xsl:choose>")]
    [Arguments(
        "<xsl:iterate select=\"list/i\"><xsl:on-completion><a/></xsl:on-completion><xsl:break select=\"1\"/></xsl:iterate>"
    )]
    public async Task Strict_StreamableBody_Compiles(string body)
    {
        ArgumentNullException.ThrowIfNull(body);

        var validator = Builder(Source(body), SchematronStreamingMode.Strict).BuildNow();

        await Assert.That(validator).IsNotNull();
    }

    [Test]
    [Arguments("<xsl:sequence select=\"list/i\"/>")]
    [Arguments("<xsl:sequence select=\"sum(list/i), count(list/i)\"/>")]
    [Arguments("<xsl:sequence select=\"count(list/i)\"/><xsl:sequence select=\"sum(list/i)\"/>")]
    [Arguments("<xsl:sequence select=\"reverse(list/i)\"/>")]
    [Arguments("<xsl:value-of select=\".//i\"/>")]
    [Arguments("<xsl:for-each select=\"list/i\"><xsl:sort select=\"@n\"/><a/></xsl:for-each>")]
    [Arguments("<xsl:for-each select=\".//i\"><xsl:value-of select=\".\"/></xsl:for-each>")]
    [Arguments("<xsl:for-each select=\"list/i\"><xsl:value-of select=\"../@n\"/></xsl:for-each>")]
    [Arguments("<xsl:variable name=\"n\" select=\"list\"/><a/>")]
    [Arguments("<a n=\"{count(list/i)}\" m=\"{count(list/i)}\"/>")]
    [Arguments("<xsl:if test=\"list\"><xsl:sequence select=\"count(list/i)\"/></xsl:if>")]
    [Arguments("<xsl:for-each-group select=\"list/i\" group-by=\"@n\"><a/></xsl:for-each-group>")]
    [Arguments("<xsl:apply-templates select=\"list\"/>")]
    [Arguments("<a xsl:expand-text=\"yes\">{list}</a>")]
    [Arguments("<a>{list}</a>")]
    [Arguments("<a n=\"}\"/>")]
    [Arguments("<xsl:copy-of select=\"list\" validation=\"strip\"/>")]
    [Arguments("<xsl:for-each select=\"reverse(list/i)\"><a/></xsl:for-each>")]
    [Arguments("<xsl:for-each select=\"list/i\"><xsl:sequence select=\"reverse(.)\"/></xsl:for-each>")]
    [Arguments("<xsl:choose><xsl:when test=\"true()\"/><xsl:sequence select=\"1\"/></xsl:choose>")]
    [Arguments("<xsl:text xpath-default-namespace=\"urn:x\">x</xsl:text>")]
    [Arguments("<xsl:value-of select=\"1\" xpath-default-namespace=\"urn:x\"/>")]
    [Arguments("<xsl:sequence select=\"1\" xpath-default-namespace=\"urn:x\"/>")]
    [Arguments("<xsl:comment select=\"1\" xpath-default-namespace=\"urn:x\"/>")]
    [Arguments("<xsl:if test=\"1\" xpath-default-namespace=\"urn:x\"/>")]
    [Arguments("<xsl:choose xpath-default-namespace=\"urn:x\"><xsl:when test=\"1\"/></xsl:choose>")]
    [Arguments("<xsl:for-each select=\"list\" xpath-default-namespace=\"urn:x\"/>")]
    [Arguments("<xsl:variable name=\"v\" select=\"1\" xpath-default-namespace=\"urn:x\"/>")]
    [Arguments(
        "<xsl:iterate select=\"list/i\"><xsl:on-completion select=\"1\" xpath-default-namespace=\"urn:x\"/><a/></xsl:iterate>"
    )]
    [Arguments(
        "<xsl:iterate select=\"list/i\"><xsl:break select=\"1\" xpath-default-namespace=\"urn:x\"/></xsl:iterate>"
    )]
    [Arguments("<xsl:iterate select=\"list/i\"><xsl:next-iteration xpath-default-namespace=\"urn:x\"/></xsl:iterate>")]
    public async Task Strict_BodyOutsideTheSubset_IsXTSE3430(string body)
    {
        ArgumentNullException.ThrowIfNull(body);

        var failure = Capture(() => _ = Builder(Source(body), SchematronStreamingMode.Strict).BuildNow());

        await Assert.That(failure.Issues.Any(i => i.Constraint == "XTSE3430")).IsTrue();
    }

    [Test]
    [Arguments(SchematronStreamingMode.Off)]
    [Arguments(SchematronStreamingMode.Fallback)]
    public async Task OtherModes_BodyOutsideTheSubset_EvaluatesOnATree(SchematronStreamingMode mode)
    {
        var validator = Builder(
                Source("<xsl:sequence select=\"reverse(list/i)\"/>"),
                mode,
                "string-join(f:run(), ',') = '3,1'"
            )
            .BuildNow();

        await Assert.That(Validate(validator, "<doc/>").IsValid).IsTrue();
    }

    [Test]
    [Arguments("<xsl:accumulator-rule match=\"i\" select=\"$value + 1\"/>", "0")]
    [Arguments("<xsl:accumulator-rule match=\"i\" select=\"$value + number(@n)\"/>", "0")]
    [Arguments(
        "<xsl:accumulator-rule match=\"i\" phase=\"end\"><xsl:sequence select=\"$value + 1\"/></xsl:accumulator-rule>",
        "0"
    )]
    public async Task Strict_MotionlessAccumulator_Compiles(string rule, string initial)
    {
        var validator = Builder(Accumulator(rule, initial), SchematronStreamingMode.Strict).BuildNow();

        await Assert.That(validator).IsNotNull();
    }

    [Test]
    [Arguments("<xsl:accumulator-rule match=\"i\" select=\"$value + number(.)\"/>", "0")]
    [Arguments("<xsl:accumulator-rule match=\"i[2]\" select=\"1\"/>", "0")]
    [Arguments("<xsl:accumulator-rule match=\"i\" select=\"count(x)\"/>", "0")]
    [Arguments("<xsl:accumulator-rule match=\"i\"><xsl:sequence select=\"string(.)\"/></xsl:accumulator-rule>", "0")]
    [Arguments("<xsl:accumulator-rule match=\"i\" select=\"1\"/>", "count(.//i)")]
    [Arguments("<xsl:accumulator-rule match=\"i\" capture=\"yes\" select=\"1\"/>", "0")]
    public async Task Strict_AccumulatorThatReadsBeyondItsNode_IsXTSE3430(string rule, string initial)
    {
        var failure = Capture(() => _ = Builder(Accumulator(rule, initial), SchematronStreamingMode.Strict).BuildNow());

        await Assert.That(failure.Issues.Any(i => i.Constraint == "XTSE3430")).IsTrue();
    }

    [Test]
    public async Task Strict_StreamableMergeSource_IsXTSE3430()
    {
        const string merge =
            "<xsl:function name=\"f:m\" as=\"item()*\"><xsl:merge>"
            + "<xsl:merge-source for-each-source=\"'list.xml'\" select=\"list/i\" streamable=\"yes\" sort-before-merge=\"yes\"><xsl:merge-key select=\"@n\"/></xsl:merge-source>"
            + "<xsl:merge-action><xsl:sequence select=\"1\"/></xsl:merge-action></xsl:merge></xsl:function>";

        var failure = Capture(() => _ = Builder(merge, SchematronStreamingMode.Strict).BuildNow());

        await Assert.That(failure.Issues.Any(i => i.Constraint == "XTSE3430")).IsTrue();
    }

    [Test]
    public async Task Strict_WithoutStreamable_DoesNotAnalyze()
    {
        const string function =
            "<xsl:function name=\"f:run\" as=\"item()*\"><xsl:source-document href=\"list.xml\">"
            + "<xsl:sequence select=\"reverse(list/i)\"/></xsl:source-document></xsl:function>";

        var validator = Builder(function, SchematronStreamingMode.Strict).BuildNow();

        await Assert.That(validator).IsNotNull();
    }

    [Test]
    [Arguments("xslt3", "true", true)]
    [Arguments("xslt3", "1", true)]
    [Arguments("xslt3", "no", false)]
    [Arguments("xslt2", "yes", false)]
    public async Task Strict_ChecksOnlyStreamableConstructsOfXslt3(string binding, string streamable, bool fails)
    {
        var accumulator =
            $"<xsl:accumulator name=\"c\" initial-value=\"0\" streamable=\"{streamable}\">"
            + "<xsl:accumulator-rule match=\"i\" select=\"$value + number(.)\"/></xsl:accumulator>";
        var schema = Wrap(
            accumulator
                + "<pattern id=\"p\"><rule context=\"doc\"><assert test=\"true()\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl}"
        );
        var codes = Array.Empty<string?>();

        try
        {
            _ = SchemaValidator
                .ForSchematron(
                    schema.AsSpan(),
                    SchemaSystemId,
                    new SchematronCompileOptions { Streaming = SchematronStreamingMode.Strict }
                )
                .BuildNow();
        }
        catch (SchemaCompilationException exception)
        {
            codes = exception.Issues.Select(i => i.Constraint).ToArray();
        }

        await Assert.That(codes.Contains("XTSE3430")).IsEqualTo(fails);
    }

    [Test]
    public async Task StrictRegistry_WrapsTheStreamingInstructions()
    {
        var inner = XsltRegistryCatalog.Shared.Default;
        var registry = new XsltStreamingRegistry(inner, true);
        var name = new XPathQName("http://www.w3.org/1999/XSL/Transform", "source-document");
        var unknown = new XPathQName("urn:x", "unknown");

        var found = registry.TryGet(in name, out var instruction);
        var missing = registry.TryGet(in unknown, out _);

        using (Assert.Multiple())
        {
            await Assert.That(found).IsTrue();
            await Assert.That(missing).IsFalse();
            await Assert.That(instruction.Name).IsEqualTo(name);
            await Assert.That(instruction.Position.ToString()).IsNotEmpty();
            await Assert.That(registry.IsAvailable(in name)).IsEqualTo(inner.IsAvailable(in name));
        }
    }
}
