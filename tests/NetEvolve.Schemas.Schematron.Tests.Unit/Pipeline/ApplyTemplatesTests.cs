namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:apply-templates</c> with <c>xsl:sort</c> and <c>xsl:with-param</c> children (XSLT 2.0 sections 6.4 and 13, #14): the real
/// XPath evaluator, the real template table, and the public builder.
/// </summary>
public class ApplyTemplatesTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Ns = "<ns prefix=\"f\" uri=\"urn:f\"/>";

    private static string Principal(string body) =>
        Wrap(Ns + body, $" queryBinding=\"xslt2\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\"");

    private static string Run(string content, string select = "$n/*") =>
        $"<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"{select}\">{content}</xsl:apply-templates></xsl:function>";

    private static string Rule(string expected) =>
        $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"string-join(f:run(.), '') = '{expected}'\">Got: <value-of select=\"string-join(f:run(.), '')\"/></assert></rule></pattern>";

    private static string Tpl(string match, string body, string parameters = "") =>
        $"<xsl:template match=\"{match}\">{parameters}{body}</xsl:template>";

    private static string Param(string name, string attributes = "") => $"<xsl:param name=\"{name}\"{attributes}/>";

    private static string With(string name, string select, string attributes = "") =>
        $"<xsl:with-param name=\"{name}\" select=\"{select}\"{attributes}/>";

    private static async Task AssertOutput(
        string declarations,
        string content,
        string instruction,
        string expected,
        string select = "$n/*"
    )
    {
        var result = Validate(Build(Principal(declarations + Run(content, select) + Rule(expected))), instruction);

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    private static string Key => Tpl("b", "<xsl:value-of select=\"@k\"/>");

    [Test]
    public async Task Sort_Ascending_AppliesTheTemplatesInKeyOrder() =>
        await AssertOutput(Key, "<xsl:sort select=\"@k\"/>", "<a><b k=\"2\"/><b k=\"1\"/><b k=\"3\"/></a>", "123");

    [Test]
    public async Task Sort_DescendingNumber_ComparesNumerically() =>
        await AssertOutput(
            Key,
            "<xsl:sort select=\"@k\" order=\"descending\" data-type=\"number\"/>",
            "<a><b k=\"9\"/><b k=\"100\"/><b k=\"10\"/></a>",
            "100109"
        );

    [Test]
    public async Task Sort_EmptyKeyAsNumber_IsNaN_EqualToANonNumericKeyAndStable() =>
        await AssertOutput(
            Tpl("i", "<xsl:value-of select=\"@id\"/>"),
            "<xsl:sort select=\"@k\" data-type=\"number\"/>",
            "<a><i id=\"1\" k=\"x\"/><i id=\"2\"/></a>",
            "12",
            "$n/i"
        );

    [Test]
    public async Task Sort_SecondKey_BreaksATie() =>
        await AssertOutput(
            Tpl("b", "<xsl:value-of select=\"@k, @j\" separator=\"\"/>"),
            "<xsl:sort select=\"@k\"/><xsl:sort select=\"@j\" order=\"descending\"/>",
            "<a><b k=\"1\" j=\"1\"/><b k=\"0\" j=\"5\"/><b k=\"1\" j=\"2\"/></a>",
            "051211"
        );

    [Test]
    public async Task Sort_PositionInTheTemplate_IsThePositionInTheSortedSequence() =>
        await AssertOutput(
            Tpl("b", "<xsl:value-of select=\"concat(@k, position(), last())\"/>"),
            "<xsl:sort select=\"@k\"/>",
            "<a><b k=\"3\"/><b k=\"1\"/><b k=\"2\"/></a>",
            "113223333"
        );

    [Test]
    public async Task Sort_OfNodesWithoutATemplate_OrdersTheBuiltInRule() =>
        await AssertOutput(
            Key,
            "<xsl:sort select=\"name()\" order=\"descending\"/>",
            "<a><b k=\"1\"/><c><b k=\"7\"/></c><b k=\"2\"/></a>",
            "712"
        );

    [Test]
    public async Task WithParam_IsPassedToTheChosenTemplate() =>
        await AssertOutput(
            Tpl("b", "<xsl:value-of select=\"$p\"/>", Param("p")),
            With("p", "'v'"),
            "<a><b/><b/></a>",
            "vv"
        );

    [Test]
    public async Task WithParam_IsEvaluatedInTheScopeOfTheCaller() =>
        await AssertOutput(
            Tpl("b", "<xsl:value-of select=\"$p\"/>", Param("p")),
            With("p", "string($n/@id)"),
            "<a id=\"A\"><b/></a>",
            "A",
            "$n/*"
        );

    [Test]
    public async Task WithParam_ConvertsToTheTypeOfTheParameter() =>
        await AssertOutput(
            Tpl("b", "<xsl:value-of select=\"$p + 1\"/>", Param("p", " as=\"xs:integer\"")),
            With("p", "4"),
            "<a><b/></a>",
            "5"
        );

    [Test]
    public async Task WithParam_ThatTheTemplateDoesNotDeclare_IsIgnored() =>
        await AssertOutput(Tpl("b", "x"), With("p", "1"), "<a><b/></a>", "x");

    [Test]
    public async Task WithParam_Missing_UsesTheDefaultOfTheParameter() =>
        await AssertOutput(
            Tpl("b", "<xsl:value-of select=\"$p\"/>", Param("p", " select=\"'d'\"")),
            "",
            "<a><b/></a>",
            "d"
        );

    [Test]
    public async Task WithParam_TunnelParameter_ReachesATemplateBehindTheBuiltInRule() =>
        await AssertOutput(
            Tpl("b", "<xsl:value-of select=\"$t\"/>", Param("t", " tunnel=\"yes\"")),
            With("t", "'T'", " tunnel=\"yes\""),
            "<a><c><b/></c></a>",
            "T"
        );

    [Test]
    public async Task WithParam_Parameter_IsPassedOnByTheBuiltInRule() =>
        await AssertOutput(
            Tpl("b", "<xsl:value-of select=\"$p\"/>", Param("p")),
            With("p", "'P'"),
            "<a><c><b/></c></a>",
            "P"
        );

    [Test]
    public async Task WithParam_TunnelParameter_ReachesTemplatesAppliedByTheBody() =>
        await AssertOutput(
            Tpl("c", "<xsl:apply-templates select=\"*\"/>")
                + Tpl("b", "<xsl:value-of select=\"$t\"/>", Param("t", " tunnel=\"yes\"")),
            With("t", "'T'", " tunnel=\"yes\""),
            "<a><c><b/></c></a>",
            "T"
        );

    [Test]
    public async Task WithParam_RequiredParameterThatIsNotSupplied_IsAProblemOfTheRun()
    {
        var validator = Build(
            Principal(Tpl("b", "x", Param("p", " required=\"yes\"")) + Run(With("q", "1")) + Rule("x"))
        );

        var result = Validate(validator, "<a><b/></a>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert
            .That(
                result.Issues.Any(i =>
                    i.Message.Contains("XTDE0700", StringComparison.Ordinal) || i.Constraint == "XTDE0700"
                )
            )
            .IsTrue();
    }

    [Test]
    public async Task SortAndWithParam_Together_BothApply() =>
        await AssertOutput(
            Tpl("b", "<xsl:value-of select=\"concat($p, @k)\"/>", Param("p")),
            $"<xsl:sort select=\"@k\"/>{With("p", "'-'")}",
            "<a><b k=\"2\"/><b k=\"1\"/></a>",
            "-1-2"
        );

    [Test]
    [Arguments("<xsl:sort select=\"1 idiv 0\"/>")]
    [Arguments("<xsl:with-param name=\"p\" select=\"1 idiv 0\"/>")]
    public async Task Failure_InASortKeyOrAWithParamValue_IsAProblemOfTheRun(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var validator = Build(Principal(Key + Run(content) + Rule("x")));

        var result = Validate(validator, "<a><b k=\"1\"/><b k=\"2\"/></a>");

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task StaticError_DuplicateWithParam_IsXTSE0670()
    {
        var declaration = Run(With("p", "1") + With("p", "2"));

        var failure = Capture(() => _ = Build(Principal(declaration + Rule("x"))));

        await Assert.That(failure.Issues.Select(issue => issue.Constraint)).Contains("XTSE0670");
    }

    [Test]
    public async Task StaticError_SortAfterWithParam_IsTheUnsupportedConstructError()
    {
        var declaration = Run($"{With("p", "1")}<xsl:sort select=\".\"/>");

        var failure = Capture(() => _ = Build(Principal(declaration + Rule("x"))));

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
    }

    [Test]
    public async Task StaticError_OtherElementChild_IsXTSE0010()
    {
        var declaration = Run("<xsl:text>x</xsl:text>");

        var failure = Capture(() => _ = Build(Principal(declaration + Rule("x"))));

        await Assert.That(failure.Issues.Select(issue => issue.Constraint)).Contains("XTSE0010");
    }

    [Test]
    public async Task StaticError_InTheSortKey_IsReported()
    {
        var declaration = Run("<xsl:sort select=\"$undeclared\"/>");

        var failure = Capture(() => _ = Build(Principal(declaration + Rule("x"))));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task StaticError_InTheWithParamValue_IsReported()
    {
        var declaration = Run(With("p", "$undeclared"));

        var failure = Capture(() => _ = Build(Principal(declaration + Rule("x"))));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }
}
