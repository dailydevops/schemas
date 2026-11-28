namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>format-number</c> in the rules of a schema with <c>xsl:decimal-format</c> declarations (#882): the run hands the decimal formats
/// of the schema to the decimal format slot.
/// </summary>
public class DecimalFormatRunTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Named = "<xsl:decimal-format name=\"de\" decimal-separator=\",\" grouping-separator=\".\"/>";
    private const string Unnamed = "<xsl:decimal-format decimal-separator=\",\" grouping-separator=\".\"/>";

    private static ISchematronValidator Inline(string test, string declarations) =>
        Build(
            Wrap(
                declarations
                    + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
                $" queryBinding=\"xslt2\" schematronEdition=\"2025\" {Xsl}"
            )
        );

    [Test]
    public async Task FormatNumber_NamedDecimalFormat_FormatsAsDeclared()
    {
        var validator = Inline("format-number(1234.5, '#.##0,00', 'de') = '1.234,50'", Named);

        await Assert.That(Validate(validator, "<doc/>").IsValid).IsTrue();
    }

    [Test]
    public async Task FormatNumber_UnnamedDecimalFormat_ReplacesTheDefault()
    {
        var validator = Inline("format-number(1234.5, '#.##0,00') = '1.234,50'", Unnamed);

        await Assert.That(Validate(validator, "<doc/>").IsValid).IsTrue();
    }

    [Test]
    public async Task FormatNumber_NameWithoutDeclaration_IsXTDE1280()
    {
        var validator = Inline("format-number(1, '0', 'nope') = '1'", Named);

        var issue = Validate(validator, "<doc/>").Issues.Single();

        await Assert.That(issue.Constraint).IsEqualTo("XTDE1280");
    }
}
