namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The key of <c>xsl:map-entry</c> is atomized (XSLT 3.0 section 22.1.2, #1581): the real XPath evaluator and the public builder. The
/// <c>xslt3</c> binding compiles XPath 2.0, so a map is only checked through the errors it does or does not raise.
/// </summary>
public class MapEntryKeyTests
{
    private const string Attributes =
        " queryBinding=\"xslt3\" schematronEdition=\"2025\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private const string Node = "<xsl:variable name=\"n\" as=\"element()\"><e xmlns=\"\">key</e></xsl:variable>";

    private static ISchematronValidator Inline(string declarations) =>
        Build(
            Wrap(
                declarations
                    + "<pattern id=\"p\"><rule context=\"a\"><assert test=\"exists($m)\">Failed.</assert></rule></pattern>",
                Attributes
            )
        );

    private static string Map(params string[] entries) =>
        $"<xsl:variable name=\"m\" as=\"item()*\"><xsl:map>{string.Concat(entries)}</xsl:map></xsl:variable>";

    private static string Entry(string key, string select) => $"<xsl:map-entry key=\"{key}\" select=\"{select}\"/>";

    private static bool Raised(ValidationResult result, string constraint) =>
        result.Issues.Any(issue => issue.Constraint == constraint);

    [Test]
    public async Task MapEntry_NodeKey_IsAtomized()
    {
        var validator = Inline(Node + Map(Entry("$n", "1"), Entry("$n/text()", "2")));

        var result = Validate(validator, "<a/>");

        await Assert.That(result.Issues.Any(issue => issue.Constraint == "XPTY0004")).IsFalse();
    }

    [Test]
    public async Task MapEntry_NodeKey_SharesTheKeyOfItsStringValue()
    {
        var validator = Inline(Node + Map(Entry("$n", "1"), Entry("'key'", "2")));

        await Assert.That(Raised(Validate(validator, "<a/>"), "XTDE3365")).IsTrue();
    }

    [Test]
    public async Task MapEntry_NodeKeyWithoutText_IsTheEmptyStringKey()
    {
        var validator = Inline(
            "<xsl:variable name=\"n\" as=\"element()\"><e xmlns=\"\"/></xsl:variable>"
                + Map(Entry("$n", "1"), Entry("''", "2"))
        );

        await Assert.That(Raised(Validate(validator, "<a/>"), "XTDE3365")).IsTrue();
    }

    [Test]
    public async Task MapEntry_KeyWithoutItems_IsXpty0004()
    {
        var validator = Inline(Map(Entry("()", "1")));

        await Assert.That(Raised(Validate(validator, "<a/>"), "XPTY0004")).IsTrue();
    }

    [Test]
    public async Task MapEntry_KeyOfTwoItems_IsXpty0004()
    {
        var validator = Inline(Map(Entry("(1, 2)", "1")));

        await Assert.That(Raised(Validate(validator, "<a/>"), "XPTY0004")).IsTrue();
    }

    [Test]
    public async Task MapEntry_KeyThatAtomizesToTwoItems_IsXpty0004()
    {
        var validator = Inline(
            "<xsl:variable name=\"n\" as=\"element()*\"><e xmlns=\"\">a</e><e xmlns=\"\">b</e></xsl:variable>"
                + Map(Entry("$n", "1"))
        );

        await Assert.That(Raised(Validate(validator, "<a/>"), "XPTY0004")).IsTrue();
    }

    [Test]
    public async Task MapEntry_ValueOverTheSequenceLimit_IsTheCodedLimitError()
    {
        var validator = Inline(Map(Entry("'k'", "1 to 1000001")));

        var result = Validate(validator, "<a/>");

        await Assert
            .That(result.Issues.Any(issue => issue.Code == SchematronDiagnosticCodes.EvaluationLimitStop))
            .IsTrue();
    }
}
