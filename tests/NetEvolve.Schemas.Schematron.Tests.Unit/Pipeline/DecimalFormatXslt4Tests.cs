namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The strings of <c>xsl:decimal-format</c> under <c>xslt4</c> (XSLT 4.0, qtspecs issue 1048): a decimal separator, grouping separator,
/// exponent separator, percent sign, or per-mille sign is one character or <c>m:r</c>, a marker for the picture and a rendition for the
/// result; the minus sign is any string. Under <c>xslt3</c> every one of them stays one character.
/// </summary>
public class DecimalFormatXslt4Tests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static string Schema(string binding, string test, string declarations) =>
        Wrap(
            $"{declarations}<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl}"
        );

    private static bool Holds(string test, string declarations)
    {
        var result = Validate(Build(Schema("xslt4", test, declarations)), "<doc/>");

        return result.IsValid;
    }

    private static string Format(string attributes, string? name = null) =>
        $"<xsl:decimal-format{(name is null ? string.Empty : $" name=\"{name}\"")} {attributes}/>";

    [Test]
    [Arguments("decimal-separator=\"D:dot\"", "format-number(1.5, '0D00') = '1dot50'")]
    [Arguments("grouping-separator=\"G:--\"", "format-number(1234567, '#G##0') = '1--234--567'")]
    [Arguments("exponent-separator=\"X:^^\"", "format-number(1234, '0.0X0') = '1.2^^3'")]
    [Arguments("percent=\"P:pct\"", "format-number(0.5, '0P') = '50pct'")]
    [Arguments("per-mille=\"M:pm\"", "format-number(0.5, '0M') = '500pm'")]
    [Arguments("minus-sign=\"MINUS \"", "format-number(-5, '0') = 'MINUS 5'")]
    [Arguments("minus-sign=\"MINUS\"", "format-number(0.00012, '0.0e0') = '1.2eMINUS4'")]
    [Arguments("percent=\"P:pct\" infinity=\"INF\"", "format-number(1 div 0e0, '0P') = 'INFpct'")]
    [Arguments("decimal-separator=\"D:\"", "format-number(1.5, '0D0') = '15'")]
    public async Task FormatNumber_MultiCharacterValue_IsReadUnderXslt4(string attributes, string test) =>
        await Assert.That(Holds(test, Format(attributes))).IsTrue();

    [Test]
    public async Task FormatNumber_TwoFormatsWithOneMarker_UseTheirOwnRenditions()
    {
        var declarations = Format("decimal-separator=\"D:one\"", "one") + Format("decimal-separator=\"D:two\"", "two");

        await Assert
            .That(
                Holds(
                    "format-number(1.5, '0D0', 'one') = '1one5' and format-number(1.5, '0D0', 'two') = '1two5'",
                    declarations
                )
            )
            .IsTrue();
    }

    [Test]
    public async Task Declaration_OfTheUnnamedFormat_AppliesToTheTwoArgumentForm() =>
        await Assert
            .That(
                Holds(
                    "format-number(1234.5, '#G##0D0') = '1.234,5'",
                    Format("decimal-separator=\"D:,\" grouping-separator=\"G:.\"")
                )
            )
            .IsTrue();

    [Test]
    [Arguments("decimal-separator=\"x:a\" grouping-separator=\"x:b\"", "XTSE1300")]
    [Arguments("decimal-separator=\"ab\"", "XTSE0020")]
    [Arguments("decimal-separator=\"ab:c\"", "XTSE0020")]
    [Arguments("grouping-separator=\"\"", "XTSE0020")]
    [Arguments("minus-sign=\"\"", "XTSE0020")]
    [Arguments("digit=\"#:x\"", "XTSE0020")]
    [Arguments("zero-digit=\"0:x\"", "XTSE0020")]
    [Arguments("pattern-separator=\"ab\"", "XTSE0020")]
    public async Task Declaration_OfAnInvalidValue_IsRejectedUnderXslt4(string attributes, string constraint)
    {
        var failure = BuildFailure(Schema("xslt4", "true()", Format(attributes)));

        await Assert.That(failure.Issues.Any(issue => issue.Constraint == constraint)).IsTrue();
    }

    [Test]
    [Arguments("decimal-separator", "D:dot")]
    [Arguments("percent", "P:pct")]
    [Arguments("minus-sign", "MINUS")]
    public async Task Declaration_OfAString_IsRejectedUnderXslt3WithAnErrorThatNamesTheAttribute(
        string attribute,
        string value
    )
    {
        var failure = BuildFailure(Schema("xslt3", "true()", Format($"{attribute}=\"{value}\"")));

        var issue = failure.Issues.Single(i => i.Constraint == "XTSE0020");
        await Assert.That(issue.Message).Contains(attribute);
    }
}
