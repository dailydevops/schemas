namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The XSLT 4.0 default priorities of template rules under the <c>xslt4</c> binding (XSLT 4.0 draft, section "Default Priority for
/// Patterns", #2913, design #51). Every case has two competing rules whose winner differs between <c>xslt3</c> and <c>xslt4</c>.
/// </summary>
public class DefaultPriorityXslt4Tests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Ns = "<ns prefix=\"f\" uri=\"urn:f\"/>";

    // f:run applies the templates to the children of $n; the rule asserts the text they produce.
    private const string Run =
        "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"$n/*\"/></xsl:function>";

    private static string Tpl(string match, string body, string priority = "") =>
        $"<xsl:template match=\"{match}\"{priority}>{body}</xsl:template>";

    private static async Task AssertWinner(string binding, string templates, string expected)
    {
        var schema = Wrap(
            Ns
                + templates
                + Run
                + $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"string-join(f:run(.), '') = '{expected}'\">Got: <value-of select=\"string-join(f:run(.), '')\"/></assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
        );

        var result = Validate(Build(schema), "<a><b/></a>");

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    // The union takes the lowest priority of its alternatives (0 for b, 0.5 for a/b) instead of the highest.
    [Test]
    [Arguments("xslt3", "union")]
    [Arguments("xslt4", "other")]
    public async Task Union_HasTheLowestPriorityOfItsAlternatives(string binding, string expected) =>
        await AssertWinner(binding, Tpl("b | a/b", "union") + Tpl("b", "other", " priority=\"0.25\""), expected);

    // The order of the alternatives does not matter.
    [Test]
    [Arguments("xslt3", "union")]
    [Arguments("xslt4", "other")]
    public async Task Union_WithTheLowerAlternativeLast_HasTheLowestPriority(string binding, string expected) =>
        await AssertWinner(binding, Tpl("a/b | b", "union") + Tpl("b", "other", " priority=\"0.25\""), expected);

    // A parenthesized union is one pattern with the lowest priority of its alternatives.
    [Test]
    [Arguments("xslt3", "union")]
    [Arguments("xslt4", "other")]
    public async Task ParenthesizedUnion_HasTheLowestPriorityOfItsAlternatives(string binding, string expected) =>
        await AssertWinner(binding, Tpl("(b | a/b)", "union") + Tpl("b", "other", " priority=\"0.25\""), expected);

    // A union of equal priorities keeps that priority.
    [Test]
    [Arguments("xslt3")]
    [Arguments("xslt4")]
    public async Task Union_OfEqualPriorities_KeepsThePriority(string binding) =>
        await AssertWinner(binding, Tpl("b | c", "union") + Tpl("b", "other", " priority=\"-0.25\""), "union");

    // except and intersect take the priority of the first operand.
    [Test]
    [Arguments("xslt3", "except")]
    [Arguments("xslt4", "other")]
    public async Task Except_HasThePriorityOfTheFirstOperand(string binding, string expected) =>
        await AssertWinner(binding, Tpl("(b except c)", "except") + Tpl("b", "other", " priority=\"0.25\""), expected);

    [Test]
    [Arguments("xslt3", "intersect")]
    [Arguments("xslt4", "other")]
    public async Task Intersect_HasThePriorityOfTheFirstOperand(string binding, string expected) =>
        await AssertWinner(
            binding,
            Tpl("(b intersect a/b)", "intersect") + Tpl("b", "other", " priority=\"0.25\""),
            expected
        );

    // The context item pattern has the priority -1.
    [Test]
    [Arguments("xslt3", "context")]
    [Arguments("xslt4", "other")]
    public async Task ContextItemPattern_HasThePriorityMinusOne(string binding, string expected) =>
        await AssertWinner(binding, Tpl(".", "context") + Tpl("*", "other", " priority=\"-0.75\""), expected);

    // A pattern with a predicate has the priority +0.5 under both bindings.
    [Test]
    [Arguments("xslt3")]
    [Arguments("xslt4")]
    public async Task ContextItemPatternWithPredicate_HasThePriorityHalf(string binding) =>
        await AssertWinner(
            binding,
            Tpl(".[self::b]", "predicate") + Tpl("b", "other", " priority=\"0.25\""),
            "predicate"
        );
}
