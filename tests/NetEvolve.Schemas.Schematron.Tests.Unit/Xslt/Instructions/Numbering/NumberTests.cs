namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Numbering;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:number</c> (XSLT 2.0 section 12): the counting levels with <c>count</c> and <see langword="from"/>, the formatting of a supplied value
/// through the one integer formatter of the XPath package, and the coded errors. The real XPath evaluator, the real pattern matcher, and
/// the public builder run the instruction inside a stylesheet function.
/// </summary>
public class NumberTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Ns = "<ns prefix=\"f\" uri=\"urn:f\"/>";
    private const string Siblings = "<a><s><p/><p/><t/><p/></s><s><p/></s></a>";
    private const string Nested = "<a><s><s/><s><s/></s></s><s/></a>";
    private const string Flat = "<a><b/><c><b/><b/></c><b/></a>";

    private static string Principal(string number, string test, string binding = "xslt2") =>
        Wrap(
            Ns
                + "<xsl:function name=\"f:n\"><xsl:param name=\"e\"/><xsl:param name=\"x\"/>"
                + number
                + "</xsl:function>"
                + $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
        );

    private static bool Holds(string number, string instance, string test, string binding = "xslt2") =>
        Validate(Build(Principal(number, test, binding)), instance).IsValid;

    private static string Issue(string number, string instance, string test) =>
        Validate(Build(Principal(number, test)), instance).Issues.Single().Constraint!;

    [Test]
    [Arguments("format=\"1\"", 7, "7")]
    [Arguments("format=\"001\"", 7, "007")]
    [Arguments("format=\"a\"", 27, "aa")]
    [Arguments("format=\"A\"", 3, "C")]
    [Arguments("format=\"i\"", 4, "iv")]
    [Arguments("format=\"I\"", 1994, "MCMXCIV")]
    [Arguments("format=\"w\"", 7, "seven")]
    [Arguments("format=\"W\"", 7, "SEVEN")]
    [Arguments("format=\"Ww\"", 7, "Seven")]
    [Arguments("format=\"(a)\"", 3, "(c)")]
    [Arguments("format=\"1.\"", 12, "12.")]
    [Arguments("format=\"\"", 5, "5")]
    [Arguments("format=\"-\"", 7, "-7-")]
    [Arguments("format=\"..\"", 7, "..7..")]
    [Arguments("", 5, "5")]
    [Arguments("format=\"1\" grouping-separator=\",\" grouping-size=\"3\"", 1234567, "1,234,567")]
    [Arguments("format=\"1\" ordinal=\"yes\"", 3, "3rd")]
    public async Task Value_FormatsTheNumberWithTheFormatToken(string attributes, int value, string expected)
    {
        var holds = Holds($"<xsl:number value=\"$x\" {attributes}/>", "<a/>", $"f:n(., {value}) = '{expected}'");

        await Assert.That(holds).IsTrue();
    }

    [Test]
    public async Task Value_IsRoundedHalfUp_AndASequenceUsesTheTokensInOrder()
    {
        await Assert.That(Holds("<xsl:number value=\"$x\"/>", "<a/>", "f:n(., 2.5) = '3'")).IsTrue();
        await Assert
            .That(Holds("<xsl:number value=\"(1, 2, 3)\" format=\"1.a\"/>", "<a/>", "f:n(., 0) = '1.b.c'"))
            .IsTrue();
        await Assert
            .That(Holds("<xsl:number value=\"(4, 5)\" format=\"[1:i]\"/>", "<a/>", "f:n(., 0) = '[4:v]'"))
            .IsTrue();
    }

    [Test]
    public async Task Value_Zero_IsFormatted() =>
        await Assert.That(Holds("<xsl:number value=\"0\"/>", "<a/>", "f:n(., 0) = '0'")).IsTrue();

    [Test]
    public async Task Value_EmptySequence_WritesNothing() =>
        await Assert.That(Holds("<xsl:number value=\"()\"/>", "<a/>", "string(f:n(., 0)) = ''")).IsTrue();

    [Test]
    [Arguments("-1")]
    [Arguments("number('x')")]
    [Arguments("1e0 div 0")]
    public async Task Value_NotANonNegativeInteger_IsXTDE0980(string value)
    {
        var constraint = Issue($"<xsl:number value=\"{value}\"/>", "<a/>", "f:n(., 0) = '1'");

        await Assert.That(constraint).IsEqualTo("XTDE0980");
    }

    [Test]
    [Arguments("select=\"$e\"", "(//p)[3]", "3")]
    [Arguments("select=\"$e\"", "(//p)[4]", "1")]
    [Arguments("select=\"$e\" count=\"*\"", "(//p)[3]", "4")]
    [Arguments("select=\"$e\" count=\"p|t\" format=\"a\"", "(//p)[3]", "d")]
    [Arguments("select=\"$e\" level=\"single\" count=\"t\"", "//t", "1")]
    [Arguments("select=\"$e\" count=\"s\"", "(//p)[4]", "2")]
    [Arguments("select=\"$e\" from=\"s\"", "(//p)[3]", "3")]
    public async Task LevelSingle_CountsTheNodeAndItsPrecedingSiblings(string attributes, string node, string expected)
    {
        var holds = Holds($"<xsl:number {attributes}/>", Siblings, $"f:n({node}, 0) = '{expected}'");

        await Assert.That(holds).IsTrue();
    }

    [Test]
    public async Task LevelSingle_NoNodeMatchesCount_WritesNothing()
    {
        var holds = Holds("<xsl:number select=\"$e\" count=\"zzz\"/>", Siblings, "string(f:n(//t, 0)) = ''");

        await Assert.That(holds).IsTrue();
    }

    [Test]
    public async Task LevelSingle_WithoutSelect_CountsTheContextItem()
    {
        var holds = Holds(
            "<xsl:for-each select=\"$e\"><xsl:number/></xsl:for-each>",
            Siblings,
            "f:n((//p)[3], 0) = '3'"
        );

        await Assert.That(holds).IsTrue();
    }

    [Test]
    [Arguments("select=\"$e\" level=\"multiple\" count=\"s\" format=\"1.1\"", "(//s)[4]", "1.2.1")]
    [Arguments("select=\"$e\" level=\"multiple\" count=\"s\" format=\"1\"", "(//s)[4]", "1.2.1")]
    [Arguments("select=\"$e\" level=\"multiple\" count=\"s\" format=\"1-a)\"", "(//s)[4]", "1-b-a)")]
    [Arguments("select=\"$e\" level=\"multiple\" count=\"s\" format=\"1.1\"", "(//s)[5]", "2")]
    [Arguments("select=\"$e\" level=\"multiple\" count=\"s\" from=\"s\" format=\"1.1\"", "(//s)[4]", "1")]
    public async Task LevelMultiple_ListsOneNumberPerCountingAncestor(string attributes, string node, string expected)
    {
        var holds = Holds($"<xsl:number {attributes}/>", Nested, $"f:n({node}, 0) = '{expected}'");

        await Assert.That(holds).IsTrue();
    }

    [Test]
    [Arguments("select=\"$e\" level=\"any\" count=\"b\"", "(//b)[4]", "4")]
    [Arguments("select=\"$e\" level=\"any\" count=\"b\" from=\"c\"", "(//b)[4]", "3")]
    [Arguments("select=\"$e\" level=\"any\" count=\"b\" from=\"c\"", "(//b)[1]", "")]
    [Arguments("select=\"$e\" level=\"any\" count=\"c\"", "//c", "1")]
    [Arguments("select=\"$e\" level=\"any\" count=\"c\" format=\"i\"", "(//b)[4]", "i")]
    [Arguments("select=\"$e\" level=\"any\"", "(//b)[3]", "3")]
    public async Task LevelAny_CountsTheMatchingNodesUpToTheNodeInDocumentOrder(
        string attributes,
        string node,
        string expected
    )
    {
        var holds = Holds($"<xsl:number {attributes}/>", Flat, $"string(f:n({node}, 0)) = '{expected}'");

        await Assert.That(holds).IsTrue();
    }

    [Test]
    public async Task LevelAny_CountsAnAttributeAmongTheAttributesOfTheSameName()
    {
        var holds = Holds(
            "<xsl:number select=\"$e\" level=\"any\" count=\"@k\"/>",
            "<a><b k=\"1\"/><b k=\"2\"/></a>",
            "f:n((//b)[2]/@k, 0) = '1'"
        );

        await Assert.That(holds).IsTrue();
    }

    [Test]
    [Arguments("xslt")]
    [Arguments("xslt1")]
    [Arguments("xslt3")]
    public async Task Number_UnderTheOtherXsltBindings_Counts(string binding)
    {
        var holds = Holds("<xsl:number select=\"$e\" count=\"p\"/>", Siblings, "f:n((//p)[3], 0) = '3'", binding);

        await Assert.That(holds).IsTrue();
    }

    [Test]
    public async Task Number_WithoutContextItemAndWithoutValue_IsXTDE0990() =>
        await Assert.That(Issue("<xsl:number/>", "<a/>", "f:n(., 0) = '1'")).IsEqualTo("XTDE0990");

    [Test]
    [Arguments("1")]
    [Arguments("$e/s/p")]
    public async Task Number_SelectThatIsNotOneNode_IsXTTE1000(string select)
    {
        var constraint = Issue($"<xsl:number select=\"{select}\"/>", Siblings, "f:n(., 0) = '1'");

        await Assert.That(constraint).IsEqualTo("XTTE1000");
    }

    [Test]
    [Arguments("value=\"1\" level=\"any\"", "XTSE0975")]
    [Arguments("value=\"1\" count=\"p\"", "XTSE0975")]
    [Arguments("value=\"1\" from=\"p\"", "XTSE0975")]
    [Arguments("value=\"1\" select=\"$e\"", "XTSE0975")]
    [Arguments("level=\"deep\"", "XTSE0020")]
    public async Task Number_InvalidAttributes_FailTheBuildWithTheConstraint(string attributes, string constraint)
    {
        var failure = Capture(() => _ = Build(Principal($"<xsl:number {attributes}/>", "true()")));

        await Assert.That(failure.Issues.Select(issue => issue.Constraint)).Contains(constraint);
    }

    [Test]
    public async Task Number_WithContent_FailsTheBuild()
    {
        var failure = Capture(() => _ = Build(Principal("<xsl:number value=\"1\">text</xsl:number>", "true()")));

        await Assert.That(failure.Issues).IsNotEmpty();
    }

    [Test]
    public async Task Number_StartAt_IsTheUnsupportedConstructError()
    {
        var failure = Capture(() => _ = Build(Principal("<xsl:number value=\"1\" start-at=\"5\"/>", "true()")));

        await Assert.That(failure.Issues[0].Code.ToString()).IsEqualTo("NES3204");
    }

    [Test]
    public async Task Number_InvalidCountPattern_FailsTheBuild()
    {
        var failure = Capture(() => _ = Build(Principal("<xsl:number select=\"$e\" count=\"p[\"/>", "true()")));

        await Assert.That(failure.Issues).IsNotEmpty();
    }

    [Test]
    public async Task Number_Builds_NoLongerTheUnsupportedConstructError() =>
        await Assert.That(Build(Principal("<xsl:number value=\"1\"/>", "true()"))).IsNotNull();

    [Test]
    [Arguments("value=\"$e\"", "<a>4</a>", "4")]
    [Arguments("value=\"' 5 '\"", "<a/>", "5")]
    [Arguments("value=\"$e\" format=\"x\"", "<a>4</a>", "4")]
    [Arguments("value=\"3\" format=\"-[1]-\"", "<a/>", "-[3]-")]
    [Arguments("value=\"3\" format=\"-\"", "<a/>", "-3-")]
    [Arguments("value=\"3\" format=\"x\"", "<a/>", "3")]
    [Arguments("value=\"3\" format=\"1\" grouping-separator=\"-\" grouping-size=\"1\"", "<a/>", "3")]
    [Arguments("value=\"123\" format=\"1\" grouping-separator=\"-\" grouping-size=\"1\"", "<a/>", "1-2-3")]
    [Arguments("value=\"1234\" grouping-separator=\".\" grouping-size=\"2\"", "<a/>", "12.34")]
    [Arguments("value=\"12\" format=\"000\" grouping-separator=\",\" grouping-size=\"3\"", "<a/>", "012")]
    [Arguments("value=\"7\" letter-value=\"traditional\" lang=\"en\"", "<a/>", "7")]
    public async Task Value_ReadsNodesAndStringsAndFormatsOddTokens(string attributes, string instance, string expected)
    {
        var holds = Holds($"<xsl:number {attributes}/>", instance, $"string(f:n(., 0)) = '{expected}'");

        await Assert.That(holds).IsTrue();
    }

    [Test]
    [Arguments("grouping-size=\"0\" grouping-separator=\",\"")]
    [Arguments("grouping-size=\"x\" grouping-separator=\",\"")]
    [Arguments("letter-value=\"roman\"")]
    [Arguments("format=\"1\" grouping-separator=\"1\" grouping-size=\"3\"")]
    public async Task Number_InvalidFormatAttributes_FailTheBuild(string attributes)
    {
        var failure = Capture(() => _ = Build(Principal($"<xsl:number value=\"1\" {attributes}/>", "true()")));

        await Assert.That(failure.Issues).IsNotEmpty();
    }

    [Test]
    [Arguments("value=\"error()\"", "<a/>")]
    [Arguments("select=\"error()\"", "<a/>")]
    [Arguments("select=\"$e\" count=\"p[error()]\"", Siblings)]
    [Arguments("select=\"$e\" count=\"s[error()]\" level=\"multiple\"", Siblings)]
    [Arguments("select=\"$e\" count=\"p\" from=\"s[error()]\"", Siblings)]
    [Arguments("select=\"$e\" count=\"p\" from=\"s[error()]\" level=\"multiple\"", Siblings)]
    [Arguments("select=\"$e\" count=\"p[error()]\" level=\"any\"", Siblings)]
    [Arguments("select=\"$e\" count=\"p\" from=\"s[error()]\" level=\"any\"", Siblings)]
    public async Task Number_ExpressionOrPatternThatFails_FailsTheEvaluation(string attributes, string instance)
    {
        var number = $"<xsl:number {attributes}/>";
        var test = "string-length(f:n((//p)[3], 0)) >= 0";
        var issues = Validate(Build(Principal(number, test)), instance).Issues;

        await Assert.That(issues).IsNotEmpty();
    }

    [Test]
    public async Task Number_ContextItemThatIsNotANode_IsXTTE0990()
    {
        var constraint = Issue("<xsl:for-each select=\"1\"><xsl:number/></xsl:for-each>", "<a/>", "f:n(., 0) = '1'");

        await Assert.That(constraint).IsEqualTo("XTTE0990");
    }

    [Test]
    [Arguments("select=\"$e\" count=\"@*\"", "/a/@k3", "3")]
    [Arguments("select=\"$e\" level=\"multiple\" count=\"@*\"", "/a/@k2", "2")]
    [Arguments("select=\"$e\" level=\"any\" count=\"@*\"", "/a/@k3", "1")]
    public async Task Levels_CountAttributesAmongTheirSiblingAttributes(string attributes, string node, string expected)
    {
        var holds = Holds(
            $"<xsl:number {attributes}/>",
            "<a k1=\"1\" k2=\"2\" k3=\"3\"/>",
            $"f:n({node}, 0) = '{expected}'"
        );

        await Assert.That(holds).IsTrue();
    }

    [Test]
    [Arguments("select=\"$e\" from=\"zzz\" count=\"p\"")]
    [Arguments("select=\"$e\" from=\"zzz\" count=\"s\" level=\"multiple\"")]
    [Arguments("select=\"$e\" from=\"zzz\" count=\"p\" level=\"any\"")]
    [Arguments("select=\"$e\" from=\"s\" count=\"p\" level=\"multiple\"")]
    [Arguments("select=\"$e\" from=\"t\" count=\"p\"")]
    [Arguments("select=\"$e\" from=\"a\" count=\"s\" level=\"multiple\" format=\"1.1\"")]
    public async Task Levels_WithAFromThatMatchesNoAncestorOrEveryOne_Evaluate(string attributes)
    {
        var holds = Holds($"<xsl:number {attributes}/>", Siblings, "string-length(f:n((//p)[3], 0)) >= 0");

        await Assert.That(holds).IsTrue();
    }

    [Test]
    public async Task Number_SelectedNodeIsTheDocumentNode_Evaluates()
    {
        var holds = Holds("<xsl:number select=\"$e\" level=\"multiple\"/>", Siblings, "string-length(f:n(/, 0)) >= 0");

        await Assert.That(holds).IsTrue();
    }

    [Test]
    [Arguments("\U0001D7D8\U0001D7D9", "")]
    [Arguments("\U0001D7D9", " grouping-separator=\",\" grouping-size=\"3\"")]
    [Arguments("\U0001F600\U0001D7D9\U0001F600", "")]
    [Arguments("\U0001F600", "")]
    public async Task Value_FormatTokensOutsideTheBasicPlane_Evaluate(string format, string extra)
    {
        var holds = Holds(
            $"<xsl:number value=\"1234567\" format=\"{format}\"{extra}/>",
            "<a/>",
            "string-length(f:n(., 0)) > 0"
        );

        await Assert.That(holds).IsTrue();
    }
}
