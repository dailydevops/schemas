namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The self-reference of a global variable under <c>xslt4</c> (#2911, XSLT 4.0 draft section "Global Variables and Parameters",
/// qtspecs issue 1540): a global variable is in scope in its own definition, so the value may be a recursive inline function. A
/// read that has to happen to compute the value stays the circularity error XTDE0640. Under <c>xslt3</c> every self-reference is the
/// circularity error, as before.
/// </summary>
public class GlobalSelfReferenceTests
{
    private const string Depth =
        "<xsl:variable name=\"depth\" select=\"function($n as node()) { if (empty($n/*)) then 0 else 1 + max($n/* ! $depth(.)) }\"/>";

    private static string Schema(string binding, string declarations, string test) =>
        Wrap(
            declarations + $"<pattern><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\""
        );

    private static ValidationResult Run(string binding, string declarations, string test, string xml) =>
        Validate(Build(Schema(binding, declarations, test)), xml);

    private static ValidationResult RunWithParameter(string declarations, string test, string name, string value) =>
        Validate(Builder(Schema("xslt4", declarations, test)).WithParameter(name, value).Build(), "<a/>");

    private static string Messages(ValidationResult result) => string.Join("|", result.Issues.Select(i => i.Message));

    private static async Task Passes(string declarations, string test, string xml = "<a/>")
    {
        var result = Run("xslt4", declarations, test, xml);

        await Assert.That(result.IsValid).IsTrue().Because(Messages(result));
    }

    private static async Task IsCircular(string binding, string declarations, string test, string name)
    {
        var result = Run(binding, declarations, test, "<a/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert
            .That(result.Issues.Any(i => i.Message.Contains($"'{name}' depends on itself", StringComparison.Ordinal)))
            .IsTrue()
            .Because(Messages(result));
    }

    [Test]
    public async Task RecursiveInlineFunction_CallsItself() =>
        await Passes(Depth, "$depth(.) = 3", "<a><b><c><d/></c></b><e/></a>");

    [Test]
    public async Task RecursiveInlineFunction_WithFocusFunctionKeyword_CallsItself() =>
        await Passes(
            "<xsl:variable name=\"depth\" select=\"fn($n as node()) { if (empty($n/*)) then 0 else 1 + max($n/* ! $depth(.)) }\"/>",
            "$depth(.) = 1",
            "<a><b/></a>"
        );

    [Test]
    public async Task RecursiveInlineFunction_ReadByAnotherGlobal_IsBoundFirst() =>
        await Passes("<xsl:variable name=\"d\" select=\"$depth(/*)\"/>" + Depth, "$d = 1", "<a><b/></a>");

    [Test]
    public async Task RecursiveInlineFunction_AsTheDefaultOfAParameter_CallsItself() =>
        await Passes(
            "<xsl:param name=\"p\" select=\"function($n) { if ($n = 0) then 0 else 1 + $p($n - 1) }\"/>",
            "$p(3) = 3"
        );

    [Test]
    public async Task Parameter_WithAValueFromTheCaller_UsesTheValue()
    {
        var result = RunWithParameter(
            "<xsl:param name=\"p\" select=\"function($n) { if ($n = 0) then 0 else 1 + $p($n - 1) }\"/>",
            "$p = 'seven'",
            "p",
            "seven"
        );

        await Assert.That(result.IsValid).IsTrue().Because(Messages(result));
    }

    [Test]
    public async Task NestedInlineFunction_ReadsTheVariableWhenTheOuterFunctionIsCalledDuringTheEvaluation() =>
        await Passes(
            "<xsl:variable name=\"g\" select=\"let $mk := function() { function($n) { if ($n = 0) then 0 else $g($n - 1) } } return $mk()\"/>",
            "$g(3) = 0"
        );

    [Test]
    public async Task InlineFunctionInAMap_CallsItselfThroughTheVariable() =>
        await Passes(
            "<xsl:variable name=\"m\" select=\"map { 'f': function($n) { if ($n = 0) then 'done' else $m?f($n - 1) } }\"/>",
            "$m?f(4) = 'done'"
        );

    [Test]
    public async Task FunctionCalledDuringTheEvaluation_ThatDoesNotReadTheVariable_Succeeds() =>
        await Passes(
            "<xsl:variable name=\"g\" select=\"let $f := function($k) { if ($k) then $g else 1 } return $f(false())\"/>",
            "$g = 1"
        );

    [Test]
    [Arguments("$g + 1")]
    [Arguments("(function() { $g })()")]
    [Arguments("let $f := function() { $g } return $f()")]
    [Arguments("let $f := function($n) { if ($n = 0) then $g else 0 } return $f(0)")]
    public async Task ReadNeededForTheValue_IsTheCircularityError(string select) =>
        await IsCircular("xslt4", $"<xsl:variable name=\"g\" select=\"{select}\"/>", "exists($g)", "g");

    [Test]
    public async Task MutualRecursionThroughTwoGlobals_IsTheCircularityError() =>
        await IsCircular(
            "xslt4",
            "<xsl:variable name=\"x\" select=\"function() { $y() }\"/><xsl:variable name=\"y\" select=\"function() { $x() }\"/>",
            "exists($x)",
            "x"
        );

    [Test]
    public async Task UnboundedRecursion_EndsInAProblemInsteadOfAStackOverflow()
    {
        var result = Run(
            "xslt4",
            "<xsl:variable name=\"g\" select=\"function($n) { $g($n) }\"/>",
            "exists($g(1))",
            "<a/>"
        );

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task RecursiveInlineFunction_UnderXslt3_IsStillRejected()
    {
        // An inline function is not XPath 2.0, which the xslt3 binding reads in a variable value, so the self-reference never gets this far.
        var failure = BuildFailure(Schema("xslt3", Depth, "exists($depth)"));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task SequenceConstructorOfAFunction_ReadingItself_StaysTheCircularityError() =>
        // Limitation of this slice: only the select attribute defers the read; the body of a sequence constructor binds its slots while it runs.
        await IsCircular(
            "xslt4",
            "<xsl:variable name=\"g\"><xsl:sequence select=\"function($n) { if ($n = 0) then 0 else $g($n - 1) }\"/></xsl:variable>",
            "exists($g)",
            "g"
        );

    [Test]
    public async Task SelfReferenceThatIsNotNeeded_UnderXslt3_IsTheCircularityError() =>
        await IsCircular("xslt3", "<xsl:variable name=\"g\" select=\"$g + 1\"/>", "exists($g)", "g");
}
