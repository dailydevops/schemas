namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// Matching templates (XSLT 2.0 section 6, #13) with the minimal <c>xsl:apply-templates</c>: the real XPath evaluator, the real
/// template table, and the public builder. A rule reaches the templates through a stylesheet function that applies them to a node.
/// </summary>
public class MatchingTemplateTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Ns = "<ns prefix=\"f\" uri=\"urn:f\"/>";

    private static string Principal(string body) =>
        Wrap(Ns + body, $" queryBinding=\"xslt2\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\"");

    // The function applies the templates to what the select picks from the context node of the rule, passed as $n.
    private static string Run(string select = "$n/*") =>
        $"<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"{select}\"/></xsl:function>";

    private static string Rule(string expected) =>
        $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"string-join(f:run(.), '') = '{expected}'\">Got: <value-of select=\"string-join(f:run(.), '')\"/></assert></rule></pattern>";

    private static string Tpl(string match, string body, string attributes = "") =>
        $"<xsl:template match=\"{match}\"{attributes}>{body}</xsl:template>";

    private static ISchematronValidator Inline(string declarations, string expected, string select = "$n/*") =>
        Build(Principal(declarations + Run(select) + Rule(expected)));

    private static async Task AssertOutput(
        string declarations,
        string instruction,
        string expected,
        string select = "$n/*"
    )
    {
        var result = Validate(Inline(declarations, expected, select), instruction);

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    [Test]
    public async Task Apply_MatchingTemplate_RunsForTheSelectedNode() =>
        await AssertOutput(Tpl("b", "x"), "<a><b/></a>", "x");

    [Test]
    public async Task Apply_AppliesTheTemplatesInSelectionOrder() =>
        await AssertOutput(Tpl("b", "<xsl:value-of select=\"@k\"/>"), "<a><b k=\"1\"/><b k=\"2\"/></a>", "12");

    [Test]
    public async Task Priority_DefaultOfAName_BeatsTheDefaultOfAWildcardWhateverTheOrder() =>
        await AssertOutput(Tpl("b", "name") + Tpl("*", "star"), "<a><b/></a>", "name");

    [Test]
    public async Task Priority_DefaultOfAPredicate_BeatsTheDefaultOfAName() =>
        await AssertOutput(Tpl("b[@k]", "pred") + Tpl("b", "name"), "<a><b k=\"1\"/></a>", "pred");

    [Test]
    public async Task Priority_Explicit_BeatsTheDefault() =>
        await AssertOutput(Tpl("b", "name") + Tpl("*", "star", " priority=\"1\""), "<a><b/></a>", "star");

    [Test]
    public async Task Priority_Explicit_AcceptsASignAndADecimalPoint() =>
        await AssertOutput(Tpl("b", "name", " priority=\"-1.5\"") + Tpl("*", "star"), "<a><b/></a>", "star");

    [Test]
    public async Task Priority_OfAUnionPattern_IsThatOfTheBestMatchingAlternative() =>
        await AssertOutput(Tpl("b | *", "union") + Tpl("*", "star"), "<a><b/></a>", "union");

    [Test]
    public async Task Priority_OfAUnionPattern_IsTheWildcardOneForANodeOnlyTheWildcardMatches() =>
        await AssertOutput(Tpl("b | *", "union") + Tpl("*", "star"), "<a><c/></a>", "star");

    [Test]
    public async Task Conflict_AtTheSamePriority_ChoosesTheLastAndReportsAWarning()
    {
        var validator = Inline(Tpl("b", "first") + Tpl("b", "second"), "secondsecond");

        var result = Validate(validator, "<a><b/><b/></a>");

        var warnings = result.Issues.Where(issue => issue.Constraint == "XTRE0540").ToList();
        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(warnings.Count).IsEqualTo(1);
        await Assert.That(warnings[0].Severity).IsEqualTo(IssueSeverity.Warning);
    }

    [Test]
    public async Task Conflict_OfThreeTemplates_ChoosesTheLastAndReportsTheLastTwo()
    {
        var validator = Inline(Tpl("b", "first") + Tpl("b", "second") + Tpl("b", "third"), "third");

        var result = Validate(validator, "<a><b/></a>");

        var warnings = result.Issues.Where(issue => issue.Constraint == "XTRE0540").ToList();
        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(warnings.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Conflict_IsReportedAgainByTheNextRun()
    {
        var validator = Inline(Tpl("b", "first") + Tpl("b", "second"), "second");

        var first = Validate(validator, "<a><b/></a>");
        var second = Validate(validator, "<a><b/></a>");

        await Assert.That(first.Issues.Count(issue => issue.Constraint == "XTRE0540")).IsEqualTo(1);
        await Assert.That(second.Issues.Count(issue => issue.Constraint == "XTRE0540")).IsEqualTo(1);
    }

    [Test]
    public async Task Conflict_BetweenDifferentPriorities_IsNoWarning()
    {
        var validator = Inline(Tpl("b", "name") + Tpl("*", "star"), "name");

        var result = Validate(validator, "<a><b/></a>");

        await Assert.That(result.Issues.Any(issue => issue.Constraint == "XTRE0540")).IsFalse();
    }

    [Test]
    public async Task Precedence_OfTheSchema_BeatsAHigherPriorityOfAnImportedModule()
    {
        var module =
            $"<xsl:stylesheet version=\"2.0\" {Xsl}>" + Tpl("b", "imported", " priority=\"5\"") + "</xsl:stylesheet>";
        var validator = Builder(
                Principal("<xsl:import href=\"lib.xsl\"/>" + Tpl("b", "schema") + Run() + Rule("schema"))
            )
            .WithResolver(new InMemoryResourceResolver().Add("file:///lib.xsl", Encoding.UTF8.GetBytes(module)))
            .BuildNow();

        var result = Validate(validator, "<a><b/></a>");

        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(result.Issues.Any(issue => issue.Constraint == "XTRE0540")).IsFalse();
    }

    [Test]
    public async Task Precedence_OfAnImportedTemplate_AppliesWhenTheSchemaHasNone()
    {
        var module = $"<xsl:stylesheet version=\"2.0\" {Xsl}>" + Tpl("b", "imported") + "</xsl:stylesheet>";
        var validator = Builder(Principal("<xsl:import href=\"lib.xsl\"/>" + Run() + Rule("imported")))
            .WithResolver(new InMemoryResourceResolver().Add("file:///lib.xsl", Encoding.UTF8.GetBytes(module)))
            .BuildNow();

        await Assert.That(Validate(validator, "<a><b/></a>").IsValid).IsTrue();
    }

    [Test]
    public async Task BuiltIn_ElementsApplyTemplatesToTheirChildrenAndTextIsCopied() =>
        await AssertOutput(Tpl("c", "[c]"), "<a><b>t<c>u</c>v</b></a>", "t[c]v");

    [Test]
    public async Task BuiltIn_WithoutAnyTemplate_CopiesTheTextAndDropsCommentsAndInstructions() =>
        await AssertOutput(string.Empty, "<a><b>x<!--c--><?pi d?>y</b></a>", "xy");

    [Test]
    public async Task BuiltIn_ForAnAttribute_CopiesTheValue() =>
        await AssertOutput(string.Empty, "<a k=\"v\"/>", "v", "$n/@k");

    [Test]
    public async Task Match_OnAnAttribute_RunsTheTemplate() =>
        await AssertOutput(Tpl("@k", "attr"), "<a k=\"v\"/>", "attr", "$n/@k");

    [Test]
    public async Task Match_OnTheDocumentNode_RunsTheTemplate() =>
        await AssertOutput(Tpl("/", "doc"), "<a/>", "doc", "root($n)");

    [Test]
    public async Task Match_OnATextNode_RunsTheTemplate() =>
        await AssertOutput(Tpl("text()", "T"), "<a>x</a>", "T", "$n/text()");

    [Test]
    public async Task Match_OnAComment_RunsTheTemplate() =>
        await AssertOutput(Tpl("comment()", "C"), "<a><!--x--></a>", "C", "$n/comment()");

    [Test]
    public async Task Body_SeesThePositionAndTheSizeOfTheSelection() =>
        await AssertOutput(
            Tpl("b", "<xsl:value-of select=\"position()\"/>/<xsl:value-of select=\"last()\"/>,"),
            "<a><b/><b/></a>",
            "1/2,2/2,"
        );

    [Test]
    public async Task Pattern_ReadingAGlobalVariable_IsEvaluatedAgainstIt() =>
        await AssertOutput(
            "<xsl:variable name=\"g\" select=\"'two'\"/>" + Tpl("b[@id = $g]", "hit") + Tpl("b", "miss"),
            "<a><b id=\"one\"/><b id=\"two\"/></a>",
            "misshit"
        );

    [Test]
    public async Task Body_ReadsAGlobalVariable() =>
        await AssertOutput(
            "<xsl:variable name=\"g\" select=\"'G'\"/>" + Tpl("b", "<xsl:value-of select=\"$g\"/>"),
            "<a><b/></a>",
            "G"
        );

    [Test]
    public async Task Parameter_WithADefault_TakesTheDefault() =>
        await AssertOutput(
            Tpl("b", "<xsl:param name=\"p\" select=\"'d'\"/><xsl:value-of select=\"$p\"/>"),
            "<a><b/></a>",
            "d"
        );

    [Test]
    public async Task Parameter_Required_WithoutAValue_IsXTDE0700AtRunTime()
    {
        var declarations = "<xsl:template match=\"b\"><xsl:param name=\"p\" required=\"yes\"/>x</xsl:template>";

        var result = Validate(Inline(declarations, "x"), "<a><b/></a>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Any(issue => issue.Constraint == "XTDE0700")).IsTrue();
    }

    [Test]
    public async Task Apply_FromATemplate_RunsTheNestedTemplates() =>
        await AssertOutput(Tpl("b", "(<xsl:apply-templates select=\"*\"/>)"), "<a><b><b><b/></b></b></a>", "((()))");

    [Test]
    public async Task Template_WithANameAndAMatch_IsCalledByNameAndByMatch()
    {
        var declarations =
            "<xsl:template name=\"t\" match=\"b\">x</xsl:template>"
            + "<xsl:function name=\"f:named\"><xsl:call-template name=\"t\"/></xsl:function>";
        var schema = Principal(
            declarations
                + Run()
                + "<pattern id=\"p\"><rule context=\"a\"><assert test=\"f:named() = 'x' and string-join(f:run(.), '') = 'x'\">Failed.</assert></rule></pattern>"
        );

        await Assert.That(Validate(Build(schema), "<a><b/></a>").IsValid).IsTrue();
    }

    [Test]
    public async Task Apply_WithANonNodeItem_IsXTTE0520()
    {
        var result = Validate(Inline(Tpl("b", "x"), "x", "1"), "<a/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Any(issue => issue.Constraint == "XTTE0520")).IsTrue();
    }

    [Test]
    public async Task Apply_WithoutASelect_AppliesTheTemplatesToTheChildren()
    {
        var schema = Principal(
            Tpl("b", "x")
                + "<xsl:function name=\"f:kids\"><xsl:param name=\"n\"/><xsl:for-each select=\"$n\"><xsl:apply-templates/></xsl:for-each></xsl:function>"
                + "<pattern id=\"p\"><rule context=\"a\"><assert test=\"string-join(f:kids(.), '') = 'xx'\">Failed.</assert></rule></pattern>"
        );

        await Assert.That(Validate(Build(schema), "<a><b/><b/></a>").IsValid).IsTrue();
    }

    [Test]
    public async Task Apply_AtTheLimitOfNestedCalls_IsAProblemAndNotACrash()
    {
        var nested = string.Concat(Enumerable.Repeat("<b>", 200)) + string.Concat(Enumerable.Repeat("</b>", 200));

        var result = Validate(Inline(string.Empty, string.Empty), "<a>" + nested + "</a>");

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task Run_CanBeRepeatedOnOneValidator()
    {
        var validator = Inline(Tpl("b", "x"), "x");

        await Assert.That(Validate(validator, "<a><b/></a>").IsValid).IsTrue();
        await Assert.That(Validate(validator, "<a><b/></a>").IsValid).IsTrue();
    }

    [Test]
    [Arguments("invalid-priority", "XTSE0530")]
    [Arguments("empty-priority", "XTSE0530")]
    [Arguments("exponent-priority", "XTSE0530")]
    [Arguments("priority-without-match", "XTSE0500")]
    public async Task StaticError_IsReportedWithTheConstraintOfTheRule(string scenario, string constraint)
    {
        var declarations = scenario switch
        {
            "invalid-priority" => Tpl("b", "x", " priority=\"high\""),
            "empty-priority" => Tpl("b", "x", " priority=\"\""),
            "exponent-priority" => Tpl("b", "x", " priority=\"1e1\""),
            _ => "<xsl:template name=\"t\" priority=\"1\"/>",
        };

        var failure = Capture(() => _ = Inline(declarations, "x"));

        await Assert.That(failure.Issues.Select(issue => issue.Constraint)).Contains(constraint);
    }

    [Test]
    [Arguments("<xsl:template match=\"b\" mode=\"m\"/>")]
    [Arguments("<xsl:template match=\"b\" mode=\"#all\"/>")]
    [Arguments("<xsl:function name=\"f:x\"><xsl:apply-templates mode=\"m\"/></xsl:function>")]
    [Arguments(
        "<xsl:function name=\"f:x\"><xsl:apply-templates><xsl:sort select=\".\"/></xsl:apply-templates></xsl:function>"
    )]
    [Arguments(
        "<xsl:function name=\"f:x\"><xsl:apply-templates><xsl:with-param name=\"p\" select=\"1\"/></xsl:apply-templates></xsl:function>"
    )]
    public async Task Unsupported_ModeSortAndWithParam_AreTheUnsupportedConstructError(string declaration)
    {
        var failure = Capture(() => _ = Build(Principal(declaration + Rule("x"))));

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
        await Assert
            .That(failure.Issues[0].Message)
            .Contains("xsl:template", StringComparison.Ordinal)
            .Or.Contains("apply-templates", StringComparison.Ordinal);
    }

    [Test]
    [Arguments("<xsl:text>x</xsl:text>")]
    [Arguments("x")]
    public async Task StaticError_InTheContentOfApply_IsXTSE0010(string content)
    {
        var declaration =
            $"<xsl:function name=\"f:x\"><xsl:apply-templates>{content}</xsl:apply-templates></xsl:function>";

        var failure = Capture(() => _ = Build(Principal(declaration + Rule("x"))));

        await Assert.That(failure.Issues.Select(issue => issue.Constraint)).Contains("XTSE0010");
    }

    [Test]
    public async Task Precedence_OfAModuleImportedTwice_IsNoConflictWithItself()
    {
        var module = $"<xsl:stylesheet version=\"2.0\" {Xsl}>" + Tpl("b", "imported") + "</xsl:stylesheet>";
        var validator = Builder(
                Principal("<xsl:import href=\"lib.xsl\"/><xsl:import href=\"lib.xsl\"/>" + Run() + Rule("imported"))
            )
            .WithResolver(new InMemoryResourceResolver().Add("file:///lib.xsl", Encoding.UTF8.GetBytes(module)))
            .BuildNow();

        var result = Validate(validator, "<a><b/></a>");

        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(result.Issues.Any(issue => issue.Constraint == "XTRE0540")).IsFalse();
    }

    [Test]
    public async Task StaticError_InThePattern_IsReported()
    {
        var failure = Capture(() => _ = Inline(Tpl("b[", "x"), "x"));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task StaticError_InTheSelectOfApply_IsReported()
    {
        var failure = Capture(() => _ = Inline(Tpl("b", "x"), "x", "$n/["));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task StaticError_InTheBodyOfAMatchingTemplate_IsReported()
    {
        var failure = Capture(() => _ = Inline(Tpl("b", "<xsl:value-of select=\"$undeclared\"/>"), "x"));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task Failure_InTheBodyOfAMatchingTemplate_IsAProblemOfTheRun()
    {
        var result = Validate(Inline(Tpl("b", "<xsl:value-of select=\"1 idiv 0\"/>"), "x"), "<a><b/></a>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert
            .That(
                result.Issues.Any(issue =>
                    issue.Message.Contains("FOAR0001", StringComparison.Ordinal) || issue.Constraint == "FOAR0001"
                )
            )
            .IsTrue();
    }

    [Test]
    public async Task Failure_InAPatternPredicate_IsAProblemOfTheRun()
    {
        var result = Validate(Inline(Tpl("b[1 idiv 0 = 1]", "x"), "x"), "<a><b/></a>");

        await Assert.That(result.IsValid).IsFalse();
    }
}
