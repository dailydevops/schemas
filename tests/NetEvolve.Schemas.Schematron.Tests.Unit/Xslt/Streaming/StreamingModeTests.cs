namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Streaming;

using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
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
    [Arguments("<xsl:for-each-group select=\"list/i\" group-adjacent=\"@n\"><a/></xsl:for-each-group>")]
    [Arguments("<xsl:apply-templates select=\"list\"/>")]
    [Arguments("<a xsl:expand-text=\"yes\">{list}</a>")]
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
            + "<xsl:merge-source for-each-source=\"'list.xml'\" select=\"list/i\" streamable=\"yes\"><xsl:merge-key select=\"@n\"/></xsl:merge-source>"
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
}
