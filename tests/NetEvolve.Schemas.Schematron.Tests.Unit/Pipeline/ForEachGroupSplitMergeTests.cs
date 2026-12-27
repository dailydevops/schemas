namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The <c>split-when</c> and <c>merge-when</c> attributes of <c>xsl:for-each-group</c> under <c>xslt4</c> (XSLT 4.0 draft, qtspecs
/// f0c99407, #2893): the grouping rules, the variables of the two expressions, the focus, the grouping key, and the exclusion rules.
/// </summary>
public class ForEachGroupSplitMergeTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Document = "<doc/>";
    private const string Members = "string-join(current-group() ! string(.), ' ')";
    private const string Keys = "string-join(current-grouping-key() ! string(.), ' ')";

    private static ISchematronValidator Inline(string binding, string groupElement, string expected)
    {
        var declarations =
            "<ns prefix=\"f\" uri=\"urn:f\"/><xsl:function name=\"f:run\" as=\"item()*\">"
            + groupElement
            + "</xsl:function>";
        return Build(
            Wrap(
                declarations
                    + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"string-join(f:run(), '|') = '{expected}'\">Failed.</assert></rule></pattern>",
                $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
            )
        );
    }

    private static string Group(string select, string attributes, string body = Members, string content = "") =>
        $"<xsl:for-each-group select=\"{select}\" {attributes}>{content}<xsl:sequence select=\"{body}\"/></xsl:for-each-group>";

    private static async Task AssertGroups(string select, string attributes, string expected, string body = Members)
    {
        var result = Validate(Inline("xslt4", Group(select, attributes, body), expected), Document);

        await Assert
            .That(result.IsValid)
            .IsTrue()
            .Because(attributes + " " + (result.Issues.Count > 0 ? result.Issues[0].Message : "wrong result"));
    }

    [Test]
    [Arguments("1 to 7", "split-when=\"count($group) = 3\"", "1 2 3|4 5 6|7")]
    [Arguments("(1, 2, 5, 6, 7, 10, 11)", "split-when=\"$next ne $group[last()] + 1\"", "1 2|5 6 7|10 11")]
    [Arguments("1 to 10", "split-when=\"$next mod 5 lt $next mod 3\"", "1 2 3 4|5 6 7 8 9|10")]
    [Arguments("('a', 'b', 'c')", "split-when=\"false()\"", "a b c")]
    [Arguments("('a', 'b', 'c')", "split-when=\"true()\"", "a|b|c")]
    [Arguments("'a'", "split-when=\"error()\"", "a")]
    [Arguments("(1, 2, 3, 4)", "split-when=\"sum($group) gt 2\"", "1 2|3|4")]
    public async Task SplitWhen_StartsANewGroup_WhereTheConditionHolds(
        string select,
        string attributes,
        string expected
    ) => await AssertGroups(select, attributes, expected);

    [Test]
    public async Task SplitWhen_EmptyPopulation_HasNoGroups() =>
        await AssertGroups("()", "split-when=\"error()\"", string.Empty);

    [Test]
    public async Task SplitWhen_Expression_HasThePositionAndTheSizeOfThePopulationAsFocus()
    {
        await AssertGroups("('a', 'b', 'c', 'd')", "split-when=\"position() = 3\"", "a b|c d");
        await AssertGroups("('a', 'b', 'c', 'd')", "split-when=\"last() = 4 and . = 'b'\"", "a|b c d");
    }

    [Test]
    public async Task SplitWhen_Variables_ShadowTheVariablesOfTheSameName()
    {
        var shadow = "<xsl:variable name=\"next\" select=\"99\"/><xsl:variable name=\"group\" select=\"99\"/>";
        var result = Validate(
            Inline("xslt4", shadow + Group("(1, 2, 3)", "split-when=\"$next = 2 and $group = 1\"", Members), "1|2 3"),
            Document
        );

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task SplitWhen_Group_HasNoGroupingKey()
    {
        var result = Validate(
            Inline("xslt4", Group("(1, 2)", "split-when=\"true()\"", "string(current-grouping-key())"), "x"),
            Document
        );

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[0].Constraint).IsEqualTo("XTDE1071");
    }

    [Test]
    [Arguments("split-when=\"error()\"")]
    [Arguments("merge-when=\"error()\"")]
    public async Task SplitWhenAndMergeWhen_ErrorInTheCondition_IsReported(string attributes)
    {
        var result = Validate(Inline("xslt4", Group("(1, 2)", attributes), "x"), Document);

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[0].Constraint).IsEqualTo("FOER0000");
    }

    [Test]
    [Arguments("split-when=\"1 +\"")]
    [Arguments("merge-when=\"1 +\"")]
    public async Task SplitWhenAndMergeWhen_ExpressionThatDoesNotParse_IsACompileError(string attributes)
    {
        var failure = BuildFailure(
            Wrap(
                "<ns prefix=\"f\" uri=\"urn:f\"/><xsl:function name=\"f:run\">"
                    + Group("(1, 2)", attributes)
                    + "</xsl:function><pattern><rule context=\"doc\"><assert test=\"true()\">Failed.</assert></rule></pattern>",
                $" queryBinding=\"xslt4\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
            )
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task MergeWhen_ALaterGroup_CanBeTheFirstOfAMergingPair() =>
        await AssertGroups("(1, 2, 3)", "merge-when=\"$group-a = 2 and $group-b = 3\"", "1|2 3");

    [Test]
    public async Task SplitWhen_NotABooleanValue_IsAnError()
    {
        var result = Validate(Inline("xslt4", Group("(1, 2)", "split-when=\"(1, 2)\""), "x"), Document);

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    [Arguments(
        "(5, 24, 9, 5, 6, 8, 36, 38, 28)",
        "some $a in $group-a, $b in $group-b satisfies abs($a - $b) le 2",
        "5 9 5 6 8|24|36 38|28"
    )]
    [Arguments(
        "(3, 9, 4, 1, 10, 6)",
        "some $a in $group-a, $b in $group-b satisfies abs($a - $b) le 2",
        "3 4 1 6|9 10"
    )]
    [Arguments("(4, 1, 5, 1, 9, 4, 1)", "not($group-a = $group-b)", "4 1 5 9|1 4|1")]
    [Arguments(
        "('animal', 'bison', 'cat', 'dog', 'zebra')",
        "every $a in $group-a, $b in $group-b satisfies (string-to-codepoints($a) = string-to-codepoints($b))",
        "animal bison zebra|cat|dog"
    )]
    [Arguments("(1, 2, 3)", "false()", "1|2|3")]
    [Arguments("(1, 2, 3)", "true()", "1 2 3")]
    [Arguments("'a'", "error()", "a")]
    public async Task MergeWhen_MergesTheGroups_ThatTheComparatorRelates(
        string select,
        string comparator,
        string expected
    ) => await AssertGroups(select, $"merge-when=\"{comparator}\"", expected);

    [Test]
    [Arguments(
        "(3, 9, 4, 1, 10, 6)",
        "some $a in $group-a, $b in $group-b satisfies abs($a - $b) le 2",
        "3 4 1 6:1 3 4 6|9 10:2 5"
    )]
    [Arguments("(4, 1, 5, 1, 9, 4, 1)", "not($group-a = $group-b)", "4 1 5 9:1 2 3 5|1 4:4 6|1:7")]
    public async Task MergeWhen_GroupingKey_IsTheSortedPositionsOfTheMergedItems(
        string select,
        string comparator,
        string expected
    ) => await AssertGroups(select, $"merge-when=\"{comparator}\"", expected, $"concat({Members}, ':', {Keys})");

    // The focus of the condition: no context item, the position of the first group of the pair, and the number of groups. After a
    // merge both are the ones of the reduced list of groups.
    [Test]
    [Arguments("(1, 2, 3)", "last() = 3", "1 2|3")]
    [Arguments("(1, 2, 3, 4)", "position() = 2", "1|2 3 4")]
    [Arguments("(1, 2, 3, 4, 5)", "position() = last() - 1", "1 2 3 4 5")]
    [Arguments("(1, 2, 3)", "(1 to 3)[. = position()] = 3 and position() = 1 and last() = 3", "1 2|3")]
    [Arguments("(1, 2, 3)", "let $p := position#0, $l := last#0 return $p() = 1 and $l() = 3", "1 2|3")]
    public async Task MergeWhen_Expression_HasPositionAndSizeOfTheGroups(
        string select,
        string comparator,
        string expected
    ) => await AssertGroups(select, $"merge-when=\"{comparator}\"", expected);

    [Test]
    [Arguments(".")]
    [Arguments("self::node()")]
    public async Task MergeWhen_Expression_WithAFocus_StillHasNoContextItem(string comparator)
    {
        var result = Validate(Inline("xslt4", Group("(1, 2)", $"merge-when=\"{comparator}\""), "x"), Document);

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[0].Constraint).IsEqualTo("XPDY0002");
    }

    [Test]
    public async Task MergeWhen_Expression_HasNoContextItem()
    {
        var result = Validate(Inline("xslt4", Group("(1, 2)", "merge-when=\"exists(.)\""), "x"), Document);

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task MergeWhen_Variables_ShadowTheVariablesOfTheSameName()
    {
        var shadow = "<xsl:variable name=\"group-a\" select=\"99\"/><xsl:variable name=\"group-b\" select=\"99\"/>";
        var result = Validate(
            Inline(
                "xslt4",
                shadow + Group("(1, 2, 3)", "merge-when=\"$group-a = 1 and $group-b = 3\"", Members),
                "1 3|2"
            ),
            Document
        );

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task MergeWhen_FunctionItem_HasNoEffectiveBooleanValue()
    {
        var result = Validate(
            Inline("xslt4", Group("(1, 2)", "merge-when=\"function($a, $b) { true() }\""), "x"),
            Document
        );

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task MergeWhen_SortsTheGroups_ByTheSortKeys()
    {
        var sort = "<xsl:sort select=\"count(current-group())\" order=\"descending\"/>";
        var result = Validate(
            Inline(
                "xslt4",
                "<xsl:for-each-group select=\"(1, 2, 8, 9, 10, 20)\" merge-when=\"some $a in $group-a, $b in $group-b satisfies abs($a - $b) le 2\">"
                    + sort
                    + "<xsl:sequence select=\"string-join(current-group() ! string(.), ' ')\"/></xsl:for-each-group>",
                "8 9 10|1 2|20"
            ),
            Document
        );

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    [Arguments("split-when=\"true()\" group-by=\".\"")]
    [Arguments("split-when=\"true()\" group-adjacent=\".\"")]
    [Arguments("split-when=\"true()\" group-starting-with=\"x\"")]
    [Arguments("split-when=\"true()\" group-ending-with=\"x\"")]
    [Arguments("merge-when=\"true()\" group-by=\".\"")]
    [Arguments("merge-when=\"true()\" split-when=\"true()\"")]
    public async Task SplitWhenAndMergeWhen_AreMutuallyExclusiveWithTheOtherGroupingAttributes(string attributes)
    {
        var failure = BuildFailure(
            Wrap(
                "<ns prefix=\"f\" uri=\"urn:f\"/><xsl:function name=\"f:run\">"
                    + Group("(1, 2)", attributes)
                    + "</xsl:function><pattern><rule context=\"doc\"><assert test=\"true()\">Failed.</assert></rule></pattern>",
                $" queryBinding=\"xslt4\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
            )
        );

        await Assert.That(failure.Issues[0].Constraint).IsEqualTo("XTSE1080");
    }

    [Test]
    [Arguments("split-when=\"true()\" collation=\"http://www.w3.org/2005/xpath-functions/collation/codepoint\"")]
    [Arguments("merge-when=\"true()\" composite=\"yes\"")]
    public async Task SplitWhenAndMergeWhen_RejectTheCollationAndTheCompositeAttribute(string attributes)
    {
        var failure = BuildFailure(
            Wrap(
                "<ns prefix=\"f\" uri=\"urn:f\"/><xsl:function name=\"f:run\">"
                    + Group("(1, 2)", attributes)
                    + "</xsl:function><pattern><rule context=\"doc\"><assert test=\"true()\">Failed.</assert></rule></pattern>",
                $" queryBinding=\"xslt4\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
            )
        );

        await Assert.That(failure.Issues[0].Constraint).IsEqualTo("XTSE1090");
    }

    [Test]
    [Arguments("split-when=\"true()\"")]
    [Arguments("merge-when=\"true()\"")]
    public async Task Xslt3_SplitWhenOrMergeWhenAlone_IsStillTheMissingGroupingAttributeError(string attributes)
    {
        var failure = BuildFailure(
            Wrap(
                "<ns prefix=\"f\" uri=\"urn:f\"/><xsl:function name=\"f:run\">"
                    + Group("(1, 2)", attributes)
                    + "</xsl:function><pattern><rule context=\"doc\"><assert test=\"true()\">Failed.</assert></rule></pattern>",
                $" queryBinding=\"xslt3\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
            )
        );

        await Assert.That(failure.Issues[0].Constraint).IsEqualTo("XTSE1080");
    }

    [Test]
    public async Task Xslt3_SplitWhenBesideGroupBy_IsIgnoredAsBefore()
    {
        var result = Validate(
            Inline(
                "xslt3",
                Group(
                    "(1, 1, 2)",
                    "group-by=\".\" split-when=\"true()\"",
                    "string-join(for $m in current-group() return string($m), ' ')"
                ),
                "1 1|2"
            ),
            Document
        );

        await Assert.That(result.IsValid).IsTrue();
    }
}
