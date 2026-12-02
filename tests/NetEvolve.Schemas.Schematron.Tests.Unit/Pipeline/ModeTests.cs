namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// Modes (XSLT 2.0 section 6.5, XSLT 3.0 section 6.6, #16): the <c>mode</c> attribute of <c>xsl:template</c> and
/// <c>xsl:apply-templates</c>, the tokens <c>#default</c>, <c>#all</c>, and <c>#current</c>, and the <c>xsl:mode</c> declaration with
/// <c>on-no-match</c> and <c>on-multiple-match</c>.
/// </summary>
public class ModeTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Ns = "<ns prefix=\"f\" uri=\"urn:f\"/>";

    private static string Principal(string body, string binding = "xslt2") =>
        Wrap(Ns + body, $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\"");

    private static string Tpl(string match, string mode, string body) =>
        $"<xsl:template match=\"{match}\"{(mode.Length == 0 ? "" : $" mode=\"{mode}\"")}>{body}</xsl:template>";

    private static string Mode(string attributes) => $"<xsl:mode {attributes}/>";

    // f:run applies the templates of the default mode to the children, f:runm those of mode m, f:runs those of mode m to the node itself.
    private const string Runs =
        "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"$n/node()\"/></xsl:function>"
        + "<xsl:function name=\"f:runm\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"$n/node()\" mode=\"m\"/></xsl:function>"
        + "<xsl:function name=\"f:runs\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"$n\" mode=\"m\"/></xsl:function>";

    private static string Check(string test) =>
        $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">Got: <value-of select=\"string-join(f:runm(.), '')\"/></assert></rule></pattern>";

    private static async Task AssertValid(string principal, string instance = "<a><b>x</b></a>")
    {
        var result = Validate(Build(principal), instance);

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    private static async Task AssertConstraint(string principal, string constraint, string instance = "<a><b>x</b></a>")
    {
        var result = Validate(Build(principal), instance);

        await Assert
            .That(result.Issues.Any(issue => issue.Constraint == constraint))
            .IsTrue()
            .Because(string.Join("|", result.Issues.Select(i => $"{i.Constraint}:{i.Message}")));
    }

    private static async Task AssertBuildError(string principal, string constraint)
    {
        var failure = BuildFailure(principal);

        await Assert
            .That(failure.Issues.Any(issue => issue.Constraint == constraint))
            .IsTrue()
            .Because(string.Join("|", failure.Issues.Select(i => $"{i.Constraint}:{i.Message}")));
    }

    [Test]
    public async Task Mode_OfApplyTemplates_ChoosesTheTemplatesOfThatMode() =>
        await AssertValid(
            Principal(
                $"{Tpl("b", "m", "M")}{Tpl("b", "", "D")}{Runs}"
                    + Check("string-join(f:runm(.), '') = 'M' and string-join(f:run(.), '') = 'D'")
            )
        );

    [Test]
    public async Task Mode_DefaultToken_IsTheModeWithoutAName() =>
        await AssertValid(
            Principal(
                $"{Tpl("b", "#default", "D")}{Tpl("b", "m", "M")}"
                    + "<xsl:function name=\"f:rund\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"$n/node()\" mode=\"#default\"/></xsl:function>"
                    + Runs
                    + Check("string-join(f:rund(.), '') = 'D' and string-join(f:run(.), '') = 'D'")
            )
        );

    [Test]
    public async Task Mode_AllToken_AppliesToEveryMode() =>
        await AssertValid(
            Principal(
                $"{Tpl("b", "#all", "A")}{Runs}"
                    + Check("string-join(f:runm(.), '') = 'A' and string-join(f:run(.), '') = 'A'")
            )
        );

    [Test]
    public async Task Mode_List_AppliesToEveryListedMode() =>
        await AssertValid(
            Principal(
                $"{Tpl("b", "m #default", "L")}{Runs}"
                    + Check("string-join(f:runm(.), '') = 'L' and string-join(f:run(.), '') = 'L'")
            )
        );

    [Test]
    public async Task Mode_PrefixedName_IsMatchedByItsExpandedName() =>
        await AssertValid(
            Principal(
                $"{Tpl("b", "f:m", "P")}"
                    + "<xsl:function name=\"f:runp\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"$n/node()\" mode=\"f:m\"/></xsl:function>"
                    + Runs
                    + Check("string-join(f:runp(.), '') = 'P' and string-join(f:runm(.), '') = 'x'")
            )
        );

    [Test]
    public async Task Mode_WithoutATemplateInTheMode_RunsTheBuiltInRule() =>
        await AssertValid(Principal($"{Tpl("b", "", "D")}{Runs}" + Check("string-join(f:runm(.), '') = 'x'")));

    [Test]
    public async Task Mode_CurrentToken_KeepsTheModeOfTheRunningRule() =>
        await AssertValid(
            Principal(
                $"{Tpl("a", "m", "(<xsl:apply-templates select=\"node()\" mode=\"#current\"/>)")}{Tpl("b", "m", "M")}{Tpl("b", "", "D")}{Runs}"
                    + Check("string-join(f:runs(.), '') = '(M)'")
            )
        );

    [Test]
    public async Task Mode_BuiltInRule_ContinuesInTheCurrentMode() =>
        await AssertValid(
            Principal($"{Tpl("b", "m", "M")}{Tpl("b", "", "D")}{Runs}" + Check("string-join(f:runs(.), '') = 'M'"))
        );

    [Test]
    public async Task Mode_CurrentOnATemplate_IsXtse0550() =>
        await AssertBuildError(Principal($"{Tpl("b", "#current", "x")}{Runs}" + Check("true()")), "XTSE0550");

    [Test]
    public async Task Mode_AllWithAnotherToken_IsXtse0550() =>
        await AssertBuildError(Principal($"{Tpl("b", "#all m", "x")}{Runs}" + Check("true()")), "XTSE0550");

    [Test]
    public async Task Mode_EmptyList_IsXtse0550() =>
        await AssertBuildError(Principal($"{Tpl("b", " ", "x")}{Runs}" + Check("true()")), "XTSE0550");

    [Test]
    public async Task Mode_NotAQName_IsXtse0020() =>
        await AssertBuildError(Principal($"{Tpl("b", "1m", "x")}{Runs}" + Check("true()")), "XTSE0020");

    [Test]
    public async Task Mode_UnboundPrefix_IsXtse0280() =>
        await AssertBuildError(Principal($"{Tpl("b", "q:m", "x")}{Runs}" + Check("true()")), "XTSE0280");

    [Test]
    public async Task Mode_ApplyTemplatesWithAnInvalidMode_IsAStaticError() =>
        await AssertBuildError(
            Principal(
                "<xsl:function name=\"f:bad\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"$n\" mode=\"#all\"/></xsl:function>"
                    + Check("true()")
            ),
            "XTSE0020"
        );

    [Test]
    public async Task XslMode_OnNoMatchDeepSkip_ProducesNothing() =>
        await AssertValid(
            Principal(Mode("name=\"m\" on-no-match=\"deep-skip\"") + Runs + Check("empty(f:runm(.))"), "xslt3")
        );

    [Test]
    public async Task XslMode_OnNoMatchShallowSkip_ContinuesWithTheChildren() =>
        await AssertValid(
            Principal(
                Mode("name=\"m\" on-no-match=\"shallow-skip\"")
                    + Tpl("c", "m", "C")
                    + Runs
                    + Check("string-join(f:runm(.), '') = 'C'"),
                "xslt3"
            ),
            "<a>t<b>u<c/></b></a>"
        );

    [Test]
    public async Task XslMode_OnNoMatchDeepCopy_CopiesTheSubtree() =>
        await AssertValid(
            Principal(
                Mode("name=\"m\" on-no-match=\"deep-copy\"") + Runs + Check("count(f:runm(.)[1]/c) = 1"),
                "xslt3"
            ),
            "<a><b><c/></b></a>"
        );

    [Test]
    public async Task XslMode_OnNoMatchShallowCopy_CopiesTheNodeAndAppliesTemplatesToItsContent() =>
        await AssertValid(
            Principal(
                Mode("name=\"m\" on-no-match=\"shallow-copy\"")
                    + Tpl("c", "m", "<z/>")
                    + Runs
                    + Check(
                        "count(f:runm(.)[1]/*[local-name() = 'z']) = 1 and count(f:runm(.)[1]/c) = 0 and f:runm(.)[1]/@k = 'v'"
                    ),
                "xslt3"
            ),
            "<a><b k=\"v\"><c/></b></a>"
        );

    [Test]
    public async Task XslMode_OnNoMatchTextOnlyCopy_CopiesTheText() =>
        await AssertValid(
            Principal(
                Mode("name=\"m\" on-no-match=\"text-only-copy\"") + Runs + Check("string-join(f:runm(.), '') = 'x'"),
                "xslt3"
            )
        );

    [Test]
    public async Task XslMode_OnNoMatchFail_IsXtde0555() =>
        await AssertConstraint(
            Principal(
                Mode("name=\"m\" on-no-match=\"fail\"") + Runs + Check("string-join(f:runm(.), '') = 'x'"),
                "xslt3"
            ),
            "XTDE0555"
        );

    [Test]
    public async Task XslMode_OnNoMatchFail_AcceptsAMatchingTemplate() =>
        await AssertValid(
            Principal(
                Mode("name=\"m\" on-no-match=\"fail\"")
                    + Tpl("b", "m", "M")
                    + Runs
                    + Check("string-join(f:runm(.), '') = 'M'"),
                "xslt3"
            )
        );

    [Test]
    public async Task XslMode_UnnamedDeclaration_ConfiguresTheDefaultMode() =>
        await AssertValid(Principal(Mode("on-no-match=\"deep-skip\"") + Runs + Check("empty(f:run(.))"), "xslt3"));

    [Test]
    public async Task XslMode_OnMultipleMatchFail_IsXtde0540() =>
        await AssertConstraint(
            Principal(
                Mode("name=\"m\" on-multiple-match=\"fail\"")
                    + Tpl("b", "m", "1")
                    + Tpl("b", "m", "2")
                    + Runs
                    + Check("string-join(f:runm(.), '') = '2'"),
                "xslt3"
            ),
            "XTDE0540"
        );

    [Test]
    public async Task XslMode_OnMultipleMatchUseLast_ChoosesTheLastTemplate() =>
        await AssertValid(
            Principal(
                Mode("name=\"m\" on-multiple-match=\"use-last\"")
                    + Tpl("b", "m", "1")
                    + Tpl("b", "m", "2")
                    + Runs
                    + Check("string-join(f:runm(.), '') = '2'"),
                "xslt3"
            )
        );

    [Test]
    public async Task XslMode_TwoDeclarationsOfOnePrecedenceThatDisagree_AreXtse0545() =>
        await AssertBuildError(
            Principal(
                Mode("name=\"m\" on-no-match=\"deep-skip\"")
                    + Mode("name=\"m\" on-no-match=\"fail\"")
                    + Runs
                    + Check("true()"),
                "xslt3"
            ),
            "XTSE0545"
        );

    [Test]
    public async Task XslMode_TwoAgreeingDeclarations_AreAccepted() =>
        await AssertValid(
            Principal(
                Mode("name=\"m\" on-no-match=\"deep-skip\"")
                    + Mode("name=\"m\" on-no-match=\"deep-skip\"")
                    + Runs
                    + Check("empty(f:runm(.))"),
                "xslt3"
            )
        );

    [Test]
    public async Task XslMode_UnknownOnNoMatch_IsXtse0020() =>
        await AssertBuildError(
            Principal(Mode("name=\"m\" on-no-match=\"copy\"") + Runs + Check("true()"), "xslt3"),
            "XTSE0020"
        );

    [Test]
    public async Task XslMode_UnknownOnMultipleMatch_IsXtse0020() =>
        await AssertBuildError(
            Principal(Mode("name=\"m\" on-multiple-match=\"first\"") + Runs + Check("true()"), "xslt3"),
            "XTSE0020"
        );

    [Test]
    public async Task XslMode_WithContent_IsXtse0010() =>
        await AssertBuildError(
            Principal("<xsl:mode name=\"m\"><x/></xsl:mode>" + Runs + Check("true()"), "xslt3"),
            "XTSE0010"
        );

    [Test]
    public async Task XslMode_WithoutTheXslt3Binding_IsUnsupported()
    {
        var failure = BuildFailure(Principal(Mode("name=\"m\"") + Runs + Check("true()")));

        await Assert
            .That(failure.Issues.Any(issue => issue.Message.Contains("xsl:mode", StringComparison.Ordinal)))
            .IsTrue();
    }

    [Test]
    public async Task XslMode_StreamableYes_IsUnsupported()
    {
        var failure = BuildFailure(Principal(Mode("name=\"m\" streamable=\"yes\"") + Runs + Check("true()"), "xslt3"));

        await Assert
            .That(failure.Issues.Any(issue => issue.Message.Contains("streamable", StringComparison.Ordinal)))
            .IsTrue();
    }

    [Test]
    public async Task XslMode_DeclarationsOfOnePrecedenceSettingOtherAttributes_MergePerAttribute() =>
        await AssertValid(
            Principal(
                Mode("name=\"m\" on-no-match=\"deep-skip\"")
                    + Mode("name=\"m\" warning-on-no-match=\"yes\"")
                    + Runs
                    + Check("empty(f:runm(.))"),
                "xslt3"
            )
        );

    [Test]
    public async Task XslMode_DeclarationsOfOnePrecedenceDisagreeingOnOneAttribute_AreXtse0545AlthoughOthersDiffer() =>
        await AssertBuildError(
            Principal(
                Mode("name=\"m\" on-no-match=\"deep-skip\" warning-on-no-match=\"yes\"")
                    + Mode("name=\"m\" on-no-match=\"fail\"")
                    + Runs
                    + Check("true()"),
                "xslt3"
            ),
            "XTSE0545"
        );

    [Test]
    public async Task XslMode_WarningSwitches_AreAccepted() =>
        await AssertValid(
            Principal(
                Mode("name=\"m\" warning-on-no-match=\"yes\" warning-on-multiple-match=\"no\"")
                    + Runs
                    + Check("string-join(f:runm(.), '') = 'x'"),
                "xslt3"
            )
        );

    [Test]
    public async Task XslMode_InvalidWarningSwitch_IsRejected() =>
        await AssertBuildError(
            Principal(Mode("name=\"m\" warning-on-no-match=\"maybe\"") + Runs + Check("true()"), "xslt3"),
            "XTSE0020"
        );

    [Test]
    public async Task Mode_UnnamedToken_IsTheDefaultModeUnderXslt3() =>
        await AssertValid(
            Principal($"{Tpl("b", "#unnamed", "U")}{Runs}" + Check("string-join(f:run(.), '') = 'U'"), "xslt3")
        );

    [Test]
    public async Task Mode_UnnamedToken_IsRejectedUnderXslt2() =>
        await AssertBuildError(Principal($"{Tpl("b", "#unnamed", "U")}{Runs}" + Check("true()")), "XTSE0020");

    [Test]
    public async Task Mode_WithoutMatch_IsXtse0500() =>
        await AssertBuildError(
            Principal("<xsl:template name=\"t\" mode=\"m\">x</xsl:template>" + Runs + Check("true()")),
            "XTSE0500"
        );
}
