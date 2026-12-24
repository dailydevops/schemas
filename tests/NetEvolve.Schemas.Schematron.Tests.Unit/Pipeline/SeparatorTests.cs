namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The <c>separator</c> attribute of <c>xsl:for-each</c> and <c>xsl:apply-templates</c> under <c>xslt4</c> (#2891, XSLT 4.0 draft
/// sections for-each-separator and apply-templates-separator): the effective value is inserted as a text node after the result of
/// every item except the last, in the sorted order. Under <c>xslt3</c> the attribute is ignored as before.
/// </summary>
public class SeparatorTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static string Schema(string binding, string function, string declarations, string assertion) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/>"
                + declarations
                + $"<xsl:function name=\"f:run\"><xsl:param name=\"n\"/>{function}</xsl:function>"
                + $"<pattern><rule context=\"a\"><assert test=\"{assertion}\">Got: <value-of select=\"string-join(f:run(.) ! string(), '')\"/></assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
        );

    private static async Task Check(
        string function,
        string xml,
        string expected,
        string declarations = "",
        string binding = "xslt4"
    )
    {
        var result = Validate(
            Build(Schema(binding, function, declarations, $"string-join(f:run(.) ! string(), '') = '{expected}'")),
            xml
        );

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    [Test]
    public async Task ForEach_Separator_IsInsertedBetweenTheResultsInSortedOrder() =>
        await Check(
            "<xsl:for-each select=\"6, 3, 9\" separator=\"|\"><xsl:sort select=\".\"/><xsl:sequence select=\". , . + 1\"/></xsl:for-each>",
            "<a/>",
            "34|67|910"
        );

    [Test]
    public async Task ForEach_Separator_IsAnAttributeValueTemplateWithTheFocusOfTheInstruction() =>
        await Check(
            "<xsl:for-each select=\"1 to 3\" separator=\"{$n/@sep}{$n/@sep}\"><xsl:sequence select=\".\"/></xsl:for-each>",
            "<a sep=\"-\"/>",
            "1--2--3"
        );

    [Test]
    [Arguments("()", "")]
    [Arguments("7", "7")]
    public async Task ForEach_SeparatorWithFewerThanTwoItems_InsertsNothing(string select, string expected) =>
        await Check(
            $"<xsl:for-each select=\"{select}\" separator=\"|\"><xsl:sequence select=\".\"/></xsl:for-each>",
            "<a/>",
            expected
        );

    [Test]
    public async Task ForEach_ZeroLengthSeparator_InsertsAZeroLengthTextNodeIntoTheSequence() =>
        await Check(
            "<xsl:for-each select=\"1 to 3\" separator=\"\"><xsl:sequence select=\".\"/></xsl:for-each>",
            "<a/>",
            "123",
            binding: "xslt4"
        );

    [Test]
    public async Task ForEach_ZeroLengthSeparator_CountsInTheSequence()
    {
        var result = Validate(
            Build(
                Schema(
                    "xslt4",
                    "<xsl:for-each select=\"1 to 3\" separator=\"\"><xsl:sequence select=\".\"/></xsl:for-each>",
                    string.Empty,
                    "count(f:run(.)) = 5"
                )
            ),
            "<a/>"
        );

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    [Test]
    public async Task ForEach_SeparatorUnderXslt3_IsIgnoredAsBefore() =>
        await Check(
            "<xsl:for-each select=\"1 to 3\" separator=\"|\"><xsl:sequence select=\".\"/></xsl:for-each>",
            "<a/>",
            "123",
            binding: "xslt3"
        );

    [Test]
    public async Task ApplyTemplates_Separator_IsInsertedBetweenTheSortedResults() =>
        await Check(
            "<xsl:apply-templates select=\"$n/b\" separator=\", \"><xsl:sort select=\"@k\"/></xsl:apply-templates>",
            "<a><b k=\"2\">y</b><b k=\"3\">z</b><b k=\"1\">x</b></a>",
            "x, y, z",
            "<xsl:template match=\"b\"><xsl:sequence select=\"string(.)\"/></xsl:template>"
        );

    [Test]
    public async Task ApplyTemplates_SeparatorWithoutSelect_AppliesToTheChildNodes() =>
        await Check(
            "<xsl:apply-templates separator=\"+\"/>",
            "<a><b>x</b><b>y</b></a>",
            "x+y",
            "<xsl:template match=\"b\"><xsl:sequence select=\"string(.)\"/></xsl:template>"
        );

    [Test]
    public async Task ApplyTemplates_SeparatorIsAnAttributeValueTemplate() =>
        await Check(
            "<xsl:apply-templates select=\"$n/b\" separator=\"{$n/@sep}\"/>",
            "<a sep=\";\"><b>x</b><b>y</b></a>",
            "x;y",
            "<xsl:template match=\"b\"><xsl:sequence select=\"string(.)\"/></xsl:template>"
        );

    [Test]
    public async Task ApplyTemplates_EmptySelect_InsertsNothing() =>
        await Check(
            "<xsl:apply-templates select=\"$n/none\" separator=\"+\"/>",
            "<a><b>x</b></a>",
            string.Empty,
            "<xsl:template match=\"b\"><xsl:sequence select=\"string(.)\"/></xsl:template>"
        );
}
