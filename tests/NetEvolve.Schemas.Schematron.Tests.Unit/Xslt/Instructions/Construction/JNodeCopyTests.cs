namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Construction;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:copy</c> and the built-in template rules for a JNode under <c>xslt4</c> (XSLT 4.0 draft, "Shallow Copy: JNodes" and
/// "Built-in Template Rules", #2916).
/// </summary>
public class JNodeCopyTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static ValidationResult Run(string rules, string body, string test)
    {
        var validator = Build(
            Wrap(
                "<ns prefix=\"map\" uri=\"http://www.w3.org/2005/xpath-functions/map\"/>"
                    + rules
                    + $"<xsl:variable name=\"v\" as=\"item()*\">{body}</xsl:variable>"
                    + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
                $" queryBinding=\"xslt4\" schematronEdition=\"2025\" {Xsl}"
            )
        );

        return Validate(validator, "<doc/>");
    }

    private static async Task AssertValid(string rules, string body, string test)
    {
        var result = Run(rules, body, test);

        await Assert.That(result.IsValid).IsTrue().Because(Describe(result));
    }

    private static async Task AssertError(string rules, string body, string expected)
    {
        var result = Run(rules, body, "exists($v)");

        await Assert.That(result.IsValid).IsFalse();
        await Assert
            .That(
                result.Issues.Any(issue =>
                    $"{issue.Constraint} {issue.Message}".Contains(expected, System.StringComparison.Ordinal)
                )
            )
            .IsTrue()
            .Because(Describe(result));
    }

    private static string Copy(string select, string content) =>
        $"<xsl:for-each select=\"{select}\"><xsl:copy>{content}</xsl:copy></xsl:for-each>";

    private static string Mode(string onNoMatch) => $"<xsl:mode name=\"m\" on-no-match=\"{onNoMatch}\"/>";

    private static string Apply(string select) => $"<xsl:apply-templates select=\"{select}\" mode=\"m\"/>";

    // ---- xsl:copy

    [Test]
    public async Task Copy_OfALeafJNode_IgnoresTheContent() =>
        await AssertValid(
            "",
            Copy("jtree(1)", "<xsl:sequence select=\"2\"/>"),
            "$v instance of jnode() and jvalue($v) = 1 and not($v is jtree(1))"
        );

    [Test]
    public async Task Copy_OfAChildJNode_HasNoParentAndKeepsTheKey() =>
        await AssertValid(
            "",
            Copy("jtree(map{'a': 1})/child::a", ""),
            "jkey($v) = 'a' and jvalue($v) = 1 and empty($v/..)"
        );

    [Test]
    public async Task Copy_OfAnArrayJNode_BuildsTheArrayFromTheContent() =>
        await AssertValid(
            "",
            Copy("jtree([1, 2])", "<xsl:sequence select=\"child::*, 3\"/>"),
            "deep-equal(jvalue($v), [1, 2, 3])"
        );

    [Test]
    public async Task Copy_OfAMapJNode_MergesMapsAndJNodeEntries_LastWins() =>
        await AssertValid(
            "",
            Copy("jtree(map{'a': 1, 'b': map{'c': 2}})", "<xsl:sequence select=\"child::*, map{'a': 3, 'd': 4}\"/>"),
            "deep-equal(jvalue($v), map{'a': 3, 'b': map{'c': 2}, 'd': 4})"
        );

    [Test]
    public async Task Copy_OfAMapJNode_WithContentThatIsNoEntry_IsXtte3375() =>
        await AssertError("", Copy("jtree(map{'a': 1})", "<xsl:sequence select=\"1\"/>"), "XTTE3375");

    [Test]
    public async Task Copy_OfASequenceJNode_IsNotSupported() =>
        await AssertError(
            "",
            Copy("jtree([(1, 2)])/child::*", "<xsl:sequence select=\".\"/>"),
            "a sequence of two or more items"
        );

    // ---- built-in rules

    [Test]
    public async Task ShallowCopy_CopiesTheTree() =>
        await AssertValid(
            Mode("shallow-copy"),
            Apply("jtree(map{'a': 1, 'b': [2, map{'c': ()}]})"),
            "deep-equal(jvalue($v), map{'a': 1, 'b': [2, map{'c': ()}]})"
        );

    [Test]
    public async Task ShallowCopy_ATemplateReplacesOrDropsAnEntry() =>
        await AssertValid(
            Mode("shallow-copy")
                + "<xsl:template match=\".[. instance of jnode('note')]\" mode=\"m\"/>"
                + "<xsl:template match=\".[. instance of jnode('price')]\" mode=\"m\">"
                + "<xsl:map-entry key=\"'cost'\" select=\"2\"/></xsl:template>",
            Apply("jtree(map{'title': 'x', 'note': 'y', 'price': 1})"),
            "deep-equal(jvalue($v), map{'title': 'x', 'cost': 2})"
        );

    [Test]
    public async Task ShallowCopy_ApplyTemplatesWithoutSelect_TakesTheChildrenOfTheJNode() =>
        await AssertValid(
            Mode("shallow-copy")
                + "<xsl:template match=\".[. instance of jnode('note')]\" mode=\"m\">"
                + "<xsl:map-entry key=\"'remark'\"><xsl:apply-templates mode=\"m\"/></xsl:map-entry></xsl:template>",
            Apply("jtree(map{'note': [1]})"),
            "map:keys(jvalue($v)) = 'remark'"
        );

    [Test]
    public async Task ShallowCopy_NextMatchReachesTheBuiltInRule() =>
        await AssertValid(
            Mode("shallow-copy")
                + "<xsl:template match=\".[. instance of jnode()]\" mode=\"m\"><xsl:next-match/></xsl:template>",
            Apply("jtree([1])"),
            "deep-equal(jvalue($v), [1])"
        );

    [Test]
    public async Task DeepCopy_KeepsTheJNode() =>
        await AssertValid(Mode("deep-copy"), Apply("jtree([1])"), "deep-equal(jvalue($v), [1])");

    [Test]
    [Arguments("text-only-copy")]
    [Arguments("shallow-skip")]
    [Arguments("deep-skip")]
    public async Task SkippingModes_ApplyTheTemplatesToTheChildrenOfARoot(string onNoMatch) =>
        await AssertValid(
            Mode(onNoMatch)
                + "<xsl:template match=\".[. instance of jnode('a')]\" mode=\"m\"><xsl:sequence select=\"'hit'\"/></xsl:template>",
            Apply("jtree(map{'a': 1, 'b': 2})"),
            "deep-equal($v, 'hit')"
        );

    [Test]
    public async Task Fail_IsXtde0555() => await AssertError(Mode("fail"), Apply("jtree(1)"), "XTDE0555");
}
