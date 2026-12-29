namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Streaming;

using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// Streamable modes (#2509): <c>xsl:apply-templates</c> over a streamed source document gives the result of the tree evaluation,
/// for template rules and for the built-in rules.
/// </summary>
public class StreamedModeTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private const string List =
        "<?pi x?><!-- top --><l:list xmlns:l=\"urn:l\" k=\"v\">\n <!-- c -->a<![CDATA[b]]>c<g n=\"1\"/>\n"
        + " <g n=\"2\"><l:i n=\"1\">1<s>a</s></l:i><?p q?><l:i n=\"2\"><![CDATA[3]]>4</l:i></g>\n <g/>\n"
        + " <g n=\"3\" m=\"x\"> <l:i n=\"3\"/> </g>\n</l:list>";

    // Every node of the result with its kind, name, and value, as the function library has no serialize().
    private const string Render =
        "string-join(for $n in f:run()/(descendant-or-self::node() | descendant-or-self::*/@*) "
        + "return concat(name($n), '=', if ($n/*) then '' else string($n)), '|')";

    private static string Mode(string onNoMatch = "text-only-copy", string streamable = "yes") =>
        $"<xsl:mode name=\"s\" streamable=\"{streamable}\" on-no-match=\"{onNoMatch}\"/>";

    private static string Template(string match, string body, string mode = "s") =>
        $"<xsl:template match=\"{match}\" mode=\"{mode}\">{body}</xsl:template>";

    private static string Item(string match = "l:i") =>
        Template(match, "<hit at=\"{position()}\" n=\"{@n}\"><xsl:value-of select=\".\"/></hit>");

    private static SchematronValidatorBuilder Builder(
        string declarations,
        SchematronStreamingMode mode,
        string body = "<xsl:apply-templates mode=\"s\"/>",
        string content = List,
        string use = ""
    ) =>
        SchemaValidator
            .ForSchematron(
                Wrap(
                        "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"l\" uri=\"urn:l\"/>"
                            + declarations
                            + "<xsl:function name=\"f:run\" as=\"item()*\">"
                            + $"<xsl:source-document href=\"list.xml\" streamable=\"yes\" {use}>{body}</xsl:source-document></xsl:function>"
                            + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"false()\">[<value-of select=\"{Render}\"/>]</assert></rule></pattern>",
                        $" queryBinding=\"xslt3\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\" xmlns:l=\"urn:l\""
                    )
                    .AsSpan(),
                SchemaSystemId,
                new SchematronCompileOptions { Streaming = mode }
            )
            .WithResolver(new InMemoryResourceResolver().Add("file:///list.xml", Encoding.UTF8.GetBytes(content)));

    private static string Run(
        string declarations,
        SchematronStreamingMode mode,
        string body = "<xsl:apply-templates mode=\"s\"/>",
        string content = List
    ) =>
        string.Join(
            "\n",
            Validate(Builder(declarations, mode, body, content).BuildNow(), "<doc/>").Issues.Select(i => i.Message)
        );

    private static async Task AssertSameAsTree(string declarations, string body = "<xsl:apply-templates mode=\"s\"/>")
    {
        var expected = Run(declarations, SchematronStreamingMode.Off, body);

        await Assert.That(expected).StartsWith("[");
        await Assert.That(Run(declarations, SchematronStreamingMode.Fallback, body)).IsEqualTo(expected);
        await Assert.That(Run(declarations, SchematronStreamingMode.Strict, body)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("text-only-copy")]
    [Arguments("shallow-copy")]
    [Arguments("shallow-skip")]
    [Arguments("deep-skip")]
    [Arguments("deep-copy")]
    public async Task BuiltInRules_AreThoseOfTheTree(string onNoMatch) =>
        await AssertSameAsTree(Mode(onNoMatch) + Item());

    [Test]
    [Arguments("l:i")]
    [Arguments("g")]
    [Arguments("l:list")]
    [Arguments("*")]
    [Arguments("node()")]
    [Arguments("text()")]
    [Arguments("comment()")]
    [Arguments("processing-instruction()")]
    [Arguments("@*")]
    [Arguments("l:list//l:i")]
    [Arguments("g[@n = '2']")]
    public async Task Patterns_MatchAsOnTheTree(string match) =>
        await AssertSameAsTree(Mode("shallow-copy") + Template(match, "<hit at=\"{position()}\" n=\"{name()}\"/>"));

    [Test]
    [Arguments("text-only-copy")]
    [Arguments("shallow-skip")]
    public async Task AppliedTemplatesOfARule_AreThoseOfTheTree(string onNoMatch) =>
        await AssertSameAsTree(
            Mode(onNoMatch)
                + Template(
                    "g",
                    "<g><xsl:apply-templates select=\"@*\" mode=\"#current\"/><xsl:apply-templates select=\"*\" mode=\"#current\"/></g>"
                )
                + Template("@n", "<n at=\"{position()}\"><xsl:value-of select=\".\"/></n>")
                + Template("l:i", "<xsl:copy><xsl:apply-templates mode=\"s\"/></xsl:copy>")
        );

    [Test]
    [Arguments("l:list/g/l:i")]
    [Arguments("l:list/g")]
    public async Task SelectedElements_AreThoseOfTheTree(string select) =>
        await AssertSameAsTree(
            Mode() + Item() + Template("g", "<g at=\"{position()}\"/>"),
            $"<xsl:apply-templates select=\"{select}\" mode=\"s\"/>"
        );

    [Test]
    public async Task UnnamedMode_IsStreamed() =>
        await AssertSameAsTree(
            "<xsl:mode streamable=\"yes\"/><xsl:template match=\"l:i\"><xsl:copy-of select=\".\"/></xsl:template>",
            "<xsl:apply-templates/>"
        );

    // The document is truncated: only a rule that runs while the document is read sees the first node before the reader fails.
    [Test]
    public async Task StreamableMode_RunsRulesWhileReading()
    {
        const string content = "<a><b/>";

        await Assert.That(Run(Mode("fail"), SchematronStreamingMode.Fallback, content: content)).Contains("XTDE0555");
        await Assert
            .That(Run(Mode("fail", "no"), SchematronStreamingMode.Fallback, content: content))
            .DoesNotContain("XTDE0555");
    }

    [Test]
    public async Task Xml11Document_IsEvaluatedOnATree()
    {
        const string content = "<?xml version=\"1.1\"?><a><b/></a>";

        await Assert
            .That(Run(Mode() + Template("b", "found"), SchematronStreamingMode.Fallback, content: content))
            .IsEqualTo("[=found]");
    }

    [Test]
    public async Task OnNoMatchFail_IsXtde0555()
    {
        var declarations = Mode("fail") + Item();

        await Assert.That(Run(declarations, SchematronStreamingMode.Fallback)).Contains("XTDE0555");
    }

    [Test]
    [Arguments("<xsl:value-of select=\"../@n\"/>")]
    [Arguments("<xsl:value-of select=\"concat(*, *)\"/>")]
    [Arguments("<xsl:apply-templates mode=\"t\"/>")]
    public async Task RuleThatIsNotStreamable_KeepsTheTree(string body)
    {
        var declarations = Mode() + Template("l:i", body);
        var expected = Run(declarations, SchematronStreamingMode.Off);

        await Assert.That(Run(declarations, SchematronStreamingMode.Fallback)).IsEqualTo(expected);
        await Assert.That(StrictCodes(declarations)).Contains("XTSE3430");
    }

    [Test]
    public async Task ModeThatIsNotStreamable_IsXtse3430InStrictModeOnly()
    {
        var declarations = Mode(streamable: "no") + Item();

        await Assert
            .That(Run(declarations, SchematronStreamingMode.Fallback))
            .IsEqualTo(Run(declarations, SchematronStreamingMode.Off));
        await Assert.That(StrictCodes(declarations)).Contains("XTSE3430");
    }

    [Test]
    public async Task InvalidStreamableValue_IsXtse0020() =>
        await Assert.That(Codes(Builder(Mode(streamable: "maybe"), SchematronStreamingMode.Off))).Contains("XTSE0020");

    [Test]
    public async Task UseAccumulatorsOfAMode_IsChecked()
    {
        const string accumulator =
            "<xsl:accumulator name=\"c\" initial-value=\"0\"><xsl:accumulator-rule match=\"g\" select=\"1\"/></xsl:accumulator>";

        await AssertSameAsTree(accumulator + "<xsl:mode name=\"s\" streamable=\"yes\" use-accumulators=\"c\"/>");
        await Assert
            .That(Codes(Builder("<xsl:mode name=\"s\" use-accumulators=\"missing\"/>", SchematronStreamingMode.Off)))
            .Contains("XTSE3300");
    }

    [Test]
    [Arguments("text-only-copy")]
    [Arguments("shallow-copy")]
    public async Task StrippedSpace_IsNotCounted(string onNoMatch) =>
        await AssertSameAsTree(
            "<xsl:strip-space elements=\"*\"/>"
                + Mode(onNoMatch)
                + Template("g|text()|comment()", "<hit at=\"{position()}\"/>")
        );

    [Test]
    [Arguments("l:i")]
    [Arguments("g")]
    [Arguments("text()")]
    [Arguments("comment()")]
    public async Task AccumulatorsInRules_AreThoseOfTheTree(string match)
    {
        var declarations =
            "<xsl:accumulator name=\"c\" initial-value=\"0\" streamable=\"yes\">"
            + "<xsl:accumulator-rule match=\"node()\" select=\"$value + 1\"/></xsl:accumulator>"
            + Mode("shallow-copy")
            + Template(match, "<hit n=\"{accumulator-before('c')},{accumulator-after('c')}\"/>");
        var results = new[] { SchematronStreamingMode.Off, SchematronStreamingMode.Strict }.Select(mode =>
            string.Join(
                "\n",
                Validate(Builder(declarations, mode, use: "use-accumulators=\"c\"").BuildNow(), "<doc/>")
                    .Issues.Select(i => i.Message)
            )
        );
        var list = results.ToArray();

        await Assert.That(list[0]).StartsWith("[");
        await Assert.That(list[1]).IsEqualTo(list[0]);
    }

    private static string StrictCodes(string declarations) =>
        Codes(Builder(declarations, SchematronStreamingMode.Strict));

    private static string Codes(SchematronValidatorBuilder builder) =>
        string.Join(" ", Capture(() => _ = builder.BuildNow()).Issues.Select(i => i.Constraint));

    private static string Codes(string declarations, SchematronStreamingMode mode, string content) =>
        string.Join(
            " ",
            Validate(Builder(declarations, mode, "<xsl:apply-templates mode=\"s\"/>", content).BuildNow(), "<doc/>")
                .Issues.Select(i => i.Constraint)
        );

    [Test]
    [Arguments("l:i")]
    [Arguments("g")]
    [Arguments("text()")]
    [Arguments("comment()")]
    [Arguments("processing-instruction()")]
    public async Task FailingTemplate_HasTheCodeOfTheTree(string match)
    {
        var declarations = Mode() + Template(match, "<xsl:sequence select=\"1 idiv 0\"/>");
        var expected = Codes(declarations, SchematronStreamingMode.Off, List);

        await Assert.That(expected).Contains("FOAR0001");
        await Assert.That(Codes(declarations, SchematronStreamingMode.Fallback, List)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("text-only-copy", "<l><g></l>")]
    [Arguments("deep-skip", "<l><g><x></g></l>")]
    [Arguments("shallow-copy", "<l><g n=\"1\">text")]
    [Arguments("shallow-skip", "<!DOCTYPE l><l/>")]
    public async Task MalformedDocument_Fails(string onNoMatch, string content) =>
        await Assert
            .That(Run(Mode(onNoMatch), SchematronStreamingMode.Fallback, content: content))
            .Contains("is not available");

    [Test]
    public async Task MissingDocument_ReportsXtre1160()
    {
        var validator = SchemaValidator
            .ForSchematron(
                Wrap(
                        "<ns prefix=\"f\" uri=\"urn:f\"/>"
                            + Mode()
                            + "<xsl:function name=\"f:run\" as=\"item()*\"><xsl:source-document href=\"missing.xml\" streamable=\"yes\">"
                            + "<xsl:apply-templates mode=\"s\"/></xsl:source-document></xsl:function>"
                            + "<pattern id=\"p\"><rule context=\"doc\"><assert test=\"empty(f:run())\">no</assert></rule></pattern>",
                        $" queryBinding=\"xslt3\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
                    )
                    .AsSpan(),
                SchemaSystemId
            )
            .WithResolver(new InMemoryResourceResolver())
            .BuildNow();

        await Assert.That(Validate(validator, "<doc/>").Issues.Select(i => i.Constraint)).Contains("XTRE1160");
    }

    [Test]
    [Arguments("<xsl:mode streamable=\"maybe\"/>", "xslt3")]
    [Arguments("<xsl:mode streamable=\"yes\"/>", "xslt2")]
    [Arguments("<xsl:mode use-accumulators=\"#all\"/>", "xslt2")]
    [Arguments("<xsl:mode use-accumulators=\"nope\"/>", "xslt3")]
    public async Task InvalidStreamingAttributeOfAMode_FailsTheBuild(string mode, string binding)
    {
        var schema = Wrap(
            mode + "<pattern id=\"p\"><rule context=\"doc\"><assert test=\"true()\">no</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl}"
        );

        var failure = Capture(() => _ = SchemaValidator.ForSchematron(schema.AsSpan(), SchemaSystemId).BuildNow());

        await Assert.That(failure.Issues).IsNotEmpty();
    }
}
