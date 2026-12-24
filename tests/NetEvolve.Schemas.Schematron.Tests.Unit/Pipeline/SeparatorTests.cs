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
                + $"<pattern><rule context=\"a\"><assert test=\"{assertion}\">Got: <value-of select=\"string-join((for $i in f:run(.) return string($i)), '')\"/></assert></rule></pattern>",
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
            Build(
                Schema(
                    binding,
                    function,
                    declarations,
                    $"string-join((for $i in f:run(.) return string($i)), '') = '{expected}'"
                )
            ),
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
            "123"
        );

    [Test]
    public async Task ForEach_SeparatorBetweenTextResults_BuildsTheContentOfAnElement() =>
        await Check(
            "<xsl:variable name=\"r\"><r><xsl:for-each select=\"1 to 3\" separator=\", \"><xsl:value-of select=\".\"/></xsl:for-each></r></xsl:variable><xsl:sequence select=\"string($r)\"/>",
            "<a/>",
            "1, 2, 3"
        );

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
            "<xsl:for-each select=\"$n\"><xsl:apply-templates separator=\"+\"/></xsl:for-each>",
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

    [Test]
    [Arguments("<xsl:for-each select=\"1 to 2\" separator=\"{\"><xsl:sequence select=\".\"/></xsl:for-each>")]
    [Arguments("<xsl:apply-templates select=\"$n/b\" separator=\"{\"/>")]
    public async Task Separator_NotAValidTemplate_IsRejectedAtCompileTime(string function)
    {
        var failure = Capture(() => _ = Builder(Schema("xslt4", function, string.Empty, "true()")).Build());

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    [Arguments("<xsl:for-each select=\"1 to 2\" separator=\"{1 idiv 0}\"><xsl:sequence select=\".\"/></xsl:for-each>")]
    [Arguments("<xsl:apply-templates select=\"$n/b\" separator=\"{1 idiv 0}\"/>")]
    public async Task Separator_FailingExpression_ReportsAProblem(string function)
    {
        var result = Validate(
            Build(
                Schema(
                    "xslt4",
                    function,
                    "<xsl:template match=\"b\"><xsl:sequence select=\"string(.)\"/></xsl:template>",
                    "count(f:run(.)) = 0"
                )
            ),
            "<a><b>x</b><b>y</b></a>"
        );

        await Assert.That(result.IsValid).IsFalse();
        await Assert
            .That(result.Issues.Any(i => i.Message.Contains("Got:", System.StringComparison.Ordinal)))
            .IsFalse();
    }
}
