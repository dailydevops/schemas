namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>on-duplicates</c> of <c>xsl:map</c> (XSLT 3.0 section 22.1.1, #1581): the attribute is an expression that evaluates to a function item,
/// which the map instruction calls for every pair of values that share a key. The real XPath evaluator and the public builder.
/// </summary>
public class MapOnDuplicatesTests
{
    private const string Attributes =
        " queryBinding=\"xslt3\" schematronEdition=\"2025\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static ValidationResult Run(string onDuplicates, string entries, string test)
    {
        var attribute = onDuplicates.Length == 0 ? string.Empty : $" on-duplicates=\"{onDuplicates}\"";
        var validator = Build(
            Wrap(
                "<ns prefix=\"map\" uri=\"http://www.w3.org/2005/xpath-functions/map\"/>"
                    + $"<xsl:variable name=\"m\" as=\"item()*\"><xsl:map{attribute}>{entries}</xsl:map></xsl:variable>"
                    + $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
                Attributes
            )
        );
        return Validate(validator, "<a/>");
    }

    private static string Entry(string key, string select) => $"<xsl:map-entry key=\"{key}\" select=\"{select}\"/>";

    private static bool Raised(ValidationResult result, string constraint) =>
        result.Issues.Any(issue => issue.Constraint == constraint);

    // The function checks its own arguments and raises an error when they are not the expected pair, so a clean run proves the calls
    // and their order.
    [Test]
    public async Task OnDuplicates_InlineFunction_IsCalledWithExistingAndNew()
    {
        var result = Run(
            "function($existing, $new) { if ($existing = 1 and $new = 2) then ($existing, $new) else error() }",
            Entry("'k'", "1") + Entry("'k'", "2"),
            "exists($m)"
        );

        await Assert.That(result.Issues).IsEmpty();
    }

    [Test]
    public async Task OnDuplicates_ThreeEntries_FoldsInDocumentOrder()
    {
        var result = Run(
            "function($existing, $new) { if (count($existing) = 1 and $existing = 1 and $new = 2) then 3 "
                + "else if (count($existing) = 1 and $existing = 3 and $new = 4) then 7 else error() }",
            Entry("'k'", "1") + Entry("'k'", "2") + Entry("'k'", "4"),
            "exists($m)"
        );

        await Assert.That(result.Issues).IsEmpty();
    }

    [Test]
    public async Task OnDuplicates_OtherKeys_AreNotCombined()
    {
        var result = Run(
            "function($existing, $new) { if ($existing = 1 and $new = 2) then $new else error() }",
            Entry("'k'", "1") + Entry("'j'", "5") + Entry("'k'", "2"),
            "exists($m)"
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
    public async Task OnDuplicates_FunctionRaisesError_IsReported()
    {
        var result = Run("function($a, $b) { error() }", Entry("'k'", "1") + Entry("'k'", "2"), "exists($m)");

        await Assert.That(Raised(result, "FOER0000")).IsTrue();
    }

    [Test]
    public async Task OnDuplicates_NoSharedKey_DoesNotCallTheFunction()
    {
        var result = Run("function($a, $b) { error() }", Entry("'k'", "1") + Entry("'j'", "2"), "exists($m)");

        await Assert.That(result.Issues).IsEmpty();
    }

    [Test]
    public async Task OnDuplicates_EmptySequence_IsXpty0004()
    {
        var result = Run("()", Entry("'k'", "1") + Entry("'k'", "2"), "exists($m)");

        await Assert.That(Raised(result, "XPTY0004")).IsTrue();
    }

    [Test]
    public async Task OnDuplicates_ExpressionRaisesError_IsReported()
    {
        var result = Run("error()", Entry("'k'", "1") + Entry("'k'", "2"), "exists($m)");

        await Assert.That(Raised(result, "FOER0000")).IsTrue();
    }

    [Test]
    public async Task OnDuplicates_NotCompilable_IsACompileError() =>
        await Assert.That(() => Run("function(", Entry("'k'", "1"), "exists($m)")).Throws<SchemaCompilationException>();

    // xslt2 keeps XPath 2.0, but reads this one expression as 3.1; the XPath 1.0 compatibility mode of xslt does not.
    [Test]
    [Arguments("xslt2", true)]
    [Arguments("xslt", false)]
    public async Task OnDuplicates_UnderAnEarlierBinding_CompilesOutsideCompatibilityMode(string binding, bool compiles)
    {
        var schema = Wrap(
            "<xsl:variable name=\"m\"><xsl:map on-duplicates=\"function($a, $b) { $b }\">"
                + Entry("'k'", "1")
                + "</xsl:map></xsl:variable>"
                + "<pattern id=\"p\"><rule context=\"a\"><assert test=\"true()\">Failed.</assert></rule></pattern>",
            Attributes.Replace("xslt3", binding, StringComparison.Ordinal)
        );

        if (compiles)
        {
            await Assert.That(Validate(Build(schema), "<a/>").Issues).IsEmpty();
        }
        else
        {
            await Assert.That(() => Build(schema)).Throws<SchemaCompilationException>();
        }
    }

    [Test]
    public async Task OtherExpressions_AreReadAsXPath31()
    {
        var schema = Wrap(
            "<pattern id=\"p\"><rule context=\"a\"><assert test=\"function($x) { $x }(1) = 1\">Failed.</assert></rule></pattern>",
            Attributes
        );

        await Assert.That(Validate(Build(schema), "<a/>").Issues).IsEmpty();
    }
}
