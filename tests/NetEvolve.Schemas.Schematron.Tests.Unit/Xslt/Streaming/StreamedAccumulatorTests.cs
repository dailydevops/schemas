namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Streaming;

using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// Streamable accumulators of a streamed source document (#2509): their values are those of the tree evaluation, and
/// <c>use-accumulators</c> says which of them apply to it.
/// </summary>
public class StreamedAccumulatorTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private const string List =
        "<?pi x?><!-- top --><l:list xmlns:l=\"urn:l\" k=\"v\">\n <!-- c -->a<![CDATA[b]]>c<g n=\"1\"/>\n"
        + " <g n=\"2\"><l:i n=\"1\">1<s>a</s></l:i><?p q?><l:i n=\"2\"><![CDATA[3]]>4</l:i></g>\n <g/>\n"
        + " <g n=\"3\"> <l:i n=\"3\"/> </g>\n</l:list>";

    private const string Render = "string-join(for $r in f:run() return string($r), '|')";

    private static string Accumulator(string name, string rules, string attributes = "streamable=\"yes\"") =>
        $"<xsl:accumulator name=\"{name}\" initial-value=\"0\" {attributes}>{rules}</xsl:accumulator>";

    private static string Rule(string match, string select = "$value + 1", string phase = "start") =>
        $"<xsl:accumulator-rule match=\"{match}\" phase=\"{phase}\" select=\"{select}\"/>";

    private static SchematronValidatorBuilder Builder(
        string accumulators,
        string body,
        SchematronStreamingMode mode,
        string content,
        string use
    ) =>
        SchemaValidator
            .ForSchematron(
                Wrap(
                        "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"l\" uri=\"urn:l\"/>"
                            + accumulators
                            + "<xsl:function name=\"f:run\" as=\"item()*\">"
                            + $"<xsl:source-document href=\"list.xml\" streamable=\"yes\" {use}>{body}</xsl:source-document></xsl:function>"
                            + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"false()\">[<value-of select=\"{Render}\"/>]</assert></rule></pattern>",
                        $" queryBinding=\"xslt3\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\" xmlns:l=\"urn:l\""
                            + " xmlns:xs=\"http://www.w3.org/2001/XMLSchema\""
                    )
                    .AsSpan(),
                SchemaSystemId,
                new SchematronCompileOptions { Streaming = mode }
            )
            .WithResolver(new InMemoryResourceResolver().Add("file:///list.xml", Encoding.UTF8.GetBytes(content)));

    private static string Run(
        string accumulators,
        string body,
        SchematronStreamingMode mode,
        string use = "use-accumulators=\"#all\"",
        string content = List
    ) =>
        string.Join(
            "\n",
            Validate(Builder(accumulators, body, mode, content, use).BuildNow(), "<doc/>").Issues.Select(i => i.Message)
        );

    private static string Each(string select, string value) =>
        $"<xsl:for-each select=\"{select}\"><xsl:sequence select=\"{value}\"/></xsl:for-each>";

    private const string Both = "concat(accumulator-before('c'), ',', accumulator-after('c'))";

    [Test]
    [Arguments("l:i")]
    [Arguments("g")]
    [Arguments("*")]
    [Arguments("/")]
    [Arguments("node()")]
    [Arguments("text()")]
    [Arguments("comment()")]
    [Arguments("processing-instruction()")]
    [Arguments("l:list//l:i")]
    [Arguments("g[@n = '2']")]
    public async Task Values_AreThoseOfTheTree(string match)
    {
        // The end rule is seen by the nodes that follow, and by the node itself in the value after its descendants.
        var accumulators = Accumulator("c", Rule(match) + Rule(match, "$value + 100", "end"));
        var body = Each("l:list/g/l:i", Both);
        var expected = Run(accumulators, body, SchematronStreamingMode.Off);

        await Assert.That(expected).StartsWith("[");
        await Assert.That(Run(accumulators, body, SchematronStreamingMode.Fallback)).IsEqualTo(expected);
        await Assert.That(Run(accumulators, body, SchematronStreamingMode.Strict)).IsEqualTo(expected);
    }

    // The rules read a global variable, an attribute of an ancestor, and $value, next to the parameter of xsl:iterate.
    [Test]
    public async Task RulesWithContentAndType_AreThoseOfTheTree()
    {
        const string accumulators =
            "<xsl:variable name=\"step\" select=\"10\"/>"
            + "<xsl:accumulator name=\"c\" as=\"xs:integer*\" initial-value=\"()\" streamable=\"yes\">"
            + "<xsl:accumulator-rule match=\"l:i\"><xsl:variable name=\"v\" select=\"xs:integer(../@n) * $step + xs:integer(@n)\"/>"
            + "<xsl:sequence select=\"$value, $v\"/></xsl:accumulator-rule></xsl:accumulator>";
        const string body =
            "<xsl:iterate select=\"l:list/g/l:i\"><xsl:param name=\"t\" select=\"0\"/>"
            + "<xsl:sequence select=\"concat($t, ':', string-join(for $v in accumulator-before('c') return string($v), ' '))\"/>"
            + "<xsl:next-iteration><xsl:with-param name=\"t\" select=\"$t + 1\"/></xsl:next-iteration></xsl:iterate>";
        var expected = Run(accumulators, body, SchematronStreamingMode.Off);

        await Assert.That(expected).StartsWith("[0:21|1:21 22|2:21 22 33]");
        await Assert.That(Run(accumulators, body, SchematronStreamingMode.Fallback)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("use-accumulators=\"c\"")]
    [Arguments("use-accumulators=\"  c  d \"")]
    [Arguments("use-accumulators=\"Q{}c\"")]
    [Arguments("use-accumulators=\"#all\"")]
    public async Task ListedAccumulators_Apply(string use)
    {
        var accumulators =
            Accumulator("c", Rule("l:i", "$value + number(@n)"))
            + Accumulator("d", Rule("g"))
            // Not streamable, and not named by the list unless it is #all.
            + Accumulator("t", Rule("g", "count(*)"), string.Empty);
        var body = Each("l:list/g/l:i", "accumulator-before('c')");
        var expected = Run(accumulators, body, SchematronStreamingMode.Off, use);

        await Assert.That(expected).StartsWith("[1|3|6]");
        await Assert.That(Run(accumulators, body, SchematronStreamingMode.Fallback, use)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("")]
    [Arguments("use-accumulators=\"\"")]
    [Arguments("use-accumulators=\"d\"")]
    public async Task AccumulatorThatIsNotListed_IsXtde3362ForAStreamedDocumentOnly(string use)
    {
        var accumulators = Accumulator("c", Rule("l:i")) + Accumulator("d", Rule("g"));
        var body = Each("l:list/g/l:i", "accumulator-before('c')");

        await Assert
            .That(Run(accumulators, body, SchematronStreamingMode.Fallback, use))
            .Contains("is not applicable to the streamed document");
        await Assert.That(Run(accumulators, body, SchematronStreamingMode.Off, use)).StartsWith("[1|2|3]");
    }

    [Test]
    public async Task ValuesAreComputedWhileReading_SoABreakDoesNotReadTheRest()
    {
        var body =
            "<xsl:iterate select=\"l:list/g/l:i\"><xsl:sequence select=\"accumulator-before('c')\"/>"
            + "<xsl:if test=\"@n = '2'\"><xsl:break/></xsl:if></xsl:iterate>";
        var result = Run(
            Accumulator("c", Rule("l:i")),
            body,
            SchematronStreamingMode.Fallback,
            content: List.Substring(0, List.IndexOf("<g/>", System.StringComparison.Ordinal))
        );

        await Assert.That(result).StartsWith("[1|2]");
    }

    [Test]
    [Arguments("")]
    [Arguments("streamable=\"no\"")]
    public async Task ListedAccumulatorThatIsNotStreamable_KeepsTheTree(string attributes)
    {
        var accumulators = Accumulator("c", Rule("l:i"), attributes);
        var body = Each("l:list/g/l:i", "accumulator-before('c')");

        await Assert.That(Run(accumulators, body, SchematronStreamingMode.Fallback)).StartsWith("[1|2|3]");
        await Assert.That(StrictCodes(accumulators, body)).Contains("XTSE3430");
    }

    [Test]
    public async Task RuleThatReadsAnotherAccumulator_KeepsTheTree()
    {
        var accumulators = Accumulator("c", Rule("l:i")) + Accumulator("d", Rule("l:i", "accumulator-before('c')"));
        var body = Each("l:list/g/l:i", "accumulator-before('d')");

        await Assert.That(Run(accumulators, body, SchematronStreamingMode.Fallback)).StartsWith("[1|2|3]");
        await Assert.That(StrictCodes(accumulators, body)).Contains("XTSE3430");
    }

    [Test]
    [Arguments("x")]
    [Arguments("c c")]
    [Arguments("c #all")]
    [Arguments("p:c")]
    public async Task InvalidList_IsXtse3300(string list)
    {
        var builder = Builder(
            Accumulator("c", Rule("l:i")),
            Each("l:list/g/l:i", "1"),
            SchematronStreamingMode.Off,
            List,
            $"use-accumulators=\"{list}\""
        );

        await Assert.That(Codes(builder)).Contains("XTSE3300");
    }

    private static string StrictCodes(string accumulators, string body) =>
        Codes(Builder(accumulators, body, SchematronStreamingMode.Strict, List, "use-accumulators=\"#all\""));

    private static string Codes(SchematronValidatorBuilder builder) =>
        string.Join(" ", Capture(() => _ = builder.BuildNow()).Issues.Select(i => i.Constraint));

    // An error of the initial value or of a rule ends the run, whether the node is above, in, or outside a burst.
    [Test]
    [Arguments("1 idiv 0", "l:i", "$value", "start")]
    [Arguments("0", "/", "1 idiv 0", "start")]
    [Arguments("0", "l:list", "1 idiv 0", "start")]
    [Arguments("0", "l:list", "1 idiv 0", "end")]
    [Arguments("0", "comment()", "1 idiv 0", "start")]
    [Arguments("0", "text()", "1 idiv 0", "end")]
    [Arguments("0", "l:i", "1 idiv 0", "start")]
    [Arguments("0", "l:i", "1 idiv 0", "end")]
    [Arguments("0", "g", "1 idiv 0", "start")]
    public async Task FailingRule_FailsTheStreamedRun(string initial, string match, string select, string phase)
    {
        var accumulator =
            $"<xsl:accumulator name=\"c\" initial-value=\"{initial}\" streamable=\"yes\">{Rule(match, select, phase)}</xsl:accumulator>";

        var issues = Validate(
            Builder(
                    accumulator,
                    Each("l:list/g/l:i", Both),
                    SchematronStreamingMode.Fallback,
                    List,
                    "use-accumulators=\"#all\""
                )
                .BuildNow(),
            "<doc/>"
        ).Issues;

        await Assert.That(issues.Select(i => i.Constraint)).Contains("FOAR0001");
    }

    // An XML 1.1 document is evaluated on a tree; the named accumulators keep their values.
    [Test]
    public async Task Xml11Document_Values_AreThoseOfTheTree()
    {
        var accumulators = Accumulator("c", Rule("l:i") + Rule("l:i", "$value + 100", "end"));
        var body = Each("l:list/g/l:i", Both);
        var content = "<?xml version=\"1.1\"?>" + List;
        var expected = Run(accumulators, body, SchematronStreamingMode.Off, content: content);

        await Assert.That(expected).StartsWith("[");
        await Assert
            .That(Run(accumulators, body, SchematronStreamingMode.Fallback, content: content))
            .IsEqualTo(expected);
        await Assert
            .That(Run(accumulators, body, SchematronStreamingMode.Strict, content: content))
            .IsEqualTo(expected);
    }
}
