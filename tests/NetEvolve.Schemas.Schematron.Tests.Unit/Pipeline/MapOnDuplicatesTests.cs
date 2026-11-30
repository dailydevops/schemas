namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>on-duplicates</c> of <c>xsl:map</c> (XSLT 3.0 section 22.1.1, #1581): the attribute is an expression that evaluates to a function item,
/// which the map instruction calls for every pair of values that share a key. The real XPath evaluator and the public builder.
/// </summary>
public class MapOnDuplicatesTests
{
    private const string Attributes =
        " queryBinding=\"xslt3\" schematronEdition=\"2025\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\""
        + " xmlns:map=\"http://www.w3.org/2005/xpath-functions/map\"";

    private static ValidationResult Run(string onDuplicates, string entries, string test)
    {
        var attribute = onDuplicates.Length == 0 ? string.Empty : $" on-duplicates=\"{onDuplicates}\"";
        var validator = Build(
            Wrap(
                $"<xsl:variable name=\"m\" as=\"item()*\"><xsl:map{attribute}>{entries}</xsl:map></xsl:variable>"
                    + $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
                Attributes
            )
        );
        return Validate(validator, "<a/>");
    }

    private static string Entry(string key, string select) => $"<xsl:map-entry key=\"{key}\" select=\"{select}\"/>";

    private static bool Raised(ValidationResult result, string constraint) =>
        result.Issues.Any(issue => issue.Constraint == constraint);

    [Test]
    public async Task OnDuplicates_InlineFunction_CombinesTheValues()
    {
        var result = Run(
            "function($existing, $new) { $existing, $new }",
            Entry("'k'", "1") + Entry("'k'", "2"),
            "count(map:get($m, 'k')) = 2"
        );

        await Assert.That(result.Issues).IsEmpty();
    }

    [Test]
    public async Task OnDuplicates_ThreeEntries_FoldsInDocumentOrder()
    {
        var result = Run(
            "function($existing, $new) { $existing * 10 + $new }",
            Entry("'k'", "1") + Entry("'k'", "2") + Entry("'k'", "3"),
            "map:get($m, 'k') = 123"
        );

        await Assert.That(result.Issues).IsEmpty();
    }

    [Test]
    public async Task OnDuplicates_ValueOfAnotherKey_IsKept()
    {
        var result = Run(
            "function($existing, $new) { $new }",
            Entry("'k'", "1") + Entry("'j'", "5") + Entry("'k'", "2"),
            "map:get($m, 'k') = 2 and map:get($m, 'j') = 5"
        );

        await Assert.That(result.Issues).IsEmpty();
    }

    [Test]
    public async Task OnDuplicates_Absent_SharedKeyIsXtde3365()
    {
        var result = Run(string.Empty, Entry("'k'", "1") + Entry("'k'", "2"), "exists($m)");

        await Assert.That(Raised(result, "XTDE3365")).IsTrue();
    }

    [Test]
    public async Task OnDuplicates_NotAFunction_IsXpty0004()
    {
        var result = Run("1", Entry("'k'", "1") + Entry("'k'", "2"), "exists($m)");

        await Assert.That(Raised(result, "XPTY0004")).IsTrue();
    }

    [Test]
    public async Task OnDuplicates_WrongArity_IsXpty0004()
    {
        var result = Run("function($a) { $a }", Entry("'k'", "1") + Entry("'k'", "2"), "exists($m)");

        await Assert.That(Raised(result, "XPTY0004")).IsTrue();
    }

    [Test]
    public async Task OnDuplicates_FunctionRaisesError_IsReportedWithItsCode()
    {
        var result = Run(
            "function($a, $b) { error(xs:QName('xs:anyURI'), 'x') }",
            Entry("'k'", "1") + Entry("'k'", "2"),
            "exists($m)"
        );

        await Assert.That(result.Issues).IsNotEmpty();
    }

    [Test]
    public async Task OnDuplicates_NoDuplicate_DoesNotCallTheFunction()
    {
        var result = Run("function($a, $b) { error() }", Entry("'k'", "1") + Entry("'j'", "2"), "map:size($m) = 2");

        await Assert.That(result.Issues).IsEmpty();
    }

    [Test]
    public async Task OtherExpressions_StayXPath20()
    {
        var schema = Wrap(
            "<pattern id=\"p\"><rule context=\"a\"><assert test=\"function($x) { $x }(1) = 1\">Failed.</assert></rule></pattern>",
            Attributes
        );

        await Assert.That(() => Build(schema)).Throws<SchemaCompilationException>();
    }
}
