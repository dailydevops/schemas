namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Construction;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;

/// <summary>
/// <c>xsl:default-collation</c> (XSLT 2.0 section 3.6.1, #1576): the attribute of an element or of its nearest ancestor is the default
/// collation of the expressions below it, and <c>xsl:sort</c> without a collation attribute orders by it.
/// </summary>
public class DefaultCollationTests
{
    private const string Codepoint = "http://www.w3.org/2005/xpath-functions/collation/codepoint";
    private const string CaseBlind = CaseBlindCollation.UriText;

    private static string? DefaultOf(ConstructionHarness harness, string expression) =>
        harness.Binding.Compiled.Find(entry => entry.Text == expression).Scope.DefaultCollation;

    [Test]
    public async Task OnTheElement_IsTheDefaultOfItsTemplates()
    {
        var harness = new ConstructionHarness($"<out a=\"{{1}}\" xsl:default-collation=\"{Codepoint}\"/>");

        await Assert.That(harness.Executable).IsNotNull();
        await Assert.That(DefaultOf(harness, "1")).IsEqualTo(Codepoint);
    }

    [Test]
    public async Task OnAnAncestor_AppliesToTheDescendants_AndTheNearestElementWins()
    {
        var harness = new ConstructionHarness(
            $"<out><in xsl:default-collation=\"{Codepoint}\" a=\"{{2}}\"/><next a=\"{{3}}\"/></out>",
            rootAttributes: "default-collation=\"urn:root\""
        );

        await Assert.That(harness.Executable).IsNotNull();
        await Assert.That(DefaultOf(harness, "2")).IsEqualTo(Codepoint);
        await Assert.That(DefaultOf(harness, "3")).IsEqualTo("urn:root");
    }

    [Test]
    public async Task WithoutTheAttribute_ThereIsNoDefault()
    {
        var harness = new ConstructionHarness("<out a=\"{1}\"/>");

        await Assert.That(DefaultOf(harness, "1")).IsNull();
    }

    [Test]
    public async Task OnAnXsltElement_TheAttributeHasNoNamespace()
    {
        var harness = new ConstructionHarness(
            $"<xsl:if test=\"true()\" default-collation=\"{Codepoint}\"><out a=\"{{4}}\"/></xsl:if>"
        );

        await Assert.That(DefaultOf(harness, "4")).IsEqualTo(Codepoint);
    }

    [Test]
    public async Task OnALiteralResultElement_ACollationTheBindingKnows_IsAccepted()
    {
        var harness = new ConstructionHarness($"<out xsl:default-collation=\"urn:unknown {CaseBlind}\"/>");

        await Assert.That(harness.Tree()).IsEqualTo("<out/>");
    }

    [Test]
    public async Task OnALiteralResultElement_OnlyUnsupportedCollations_IsTheUnsupportedConstructError()
    {
        var harness = new ConstructionHarness("<out xsl:default-collation=\"urn:a urn:b\"/>");

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsEqualTo("NES3204");
    }

    [Test]
    public async Task Sort_WithoutACollationAttribute_OrdersByTheDefaultCollation()
    {
        const string sort =
            "<xsl:for-each select=\"('b', 'A', 'a', 'B')\"><xsl:sort select=\".\"/><xsl:value-of select=\".\"/></xsl:for-each>";
        var blind = new ConstructionHarness(sort, rootAttributes: $"default-collation=\"{CaseBlind}\"");
        var plain = new ConstructionHarness(sort);

        await Assert.That(blind.CompileCodes).IsEqualTo(string.Empty);
        await Assert.That(blind.Tree()).IsEqualTo("AabB");
        await Assert.That(plain.Tree()).IsEqualTo("ABab");
    }

    [Test]
    public async Task Sort_WithACollationAttribute_KeepsThatCollation()
    {
        var harness = new ConstructionHarness(
            $"<xsl:for-each select=\"('b', 'A', 'a', 'B')\"><xsl:sort select=\".\" collation=\"{Codepoint}\"/><xsl:value-of select=\".\"/></xsl:for-each>",
            rootAttributes: $"default-collation=\"{CaseBlind}\""
        );

        await Assert.That(harness.Tree()).IsEqualTo("ABab");
    }

    private static ConstructionHarness Under(string fragment) =>
        new(fragment, rootAttributes: $"exclude-result-prefixes=\"#all\" default-collation=\"{CaseBlind}\"");

    [Test]
    public async Task Iterate_ParamSelect_WhileAndOnCompletion_KeepTheDefaultCollation()
    {
        var harness = Under(
            "<xsl:iterate select=\"(1)\"><xsl:param name=\"p\" select=\"101\"/><xsl:on-completion select=\"102\"/></xsl:iterate>"
        );

        await Assert.That(harness.Executable).IsNotNull();
        await Assert.That(DefaultOf(harness, "101")).IsEqualTo(CaseBlind);
        await Assert.That(DefaultOf(harness, "102")).IsEqualTo(CaseBlind);
    }

    [Test]
    public async Task NextIteration_ParamSelect_KeepsTheDefaultCollation()
    {
        var harness = Under(
            "<xsl:iterate select=\"(1)\"><xsl:param name=\"p\" select=\"0\"/><xsl:next-iteration><xsl:with-param name=\"p\" select=\"103\"/></xsl:next-iteration></xsl:iterate>"
        );

        await Assert.That(harness.Executable).IsNotNull();
        await Assert.That(DefaultOf(harness, "103")).IsEqualTo(CaseBlind);
    }

    [Test]
    public async Task Catch_Select_KeepsTheDefaultCollation()
    {
        var harness = Under("<xsl:try><xsl:sequence select=\"1\"/><xsl:catch select=\"104\"/></xsl:try>");

        await Assert.That(harness.Executable).IsNotNull();
        await Assert.That(DefaultOf(harness, "104")).IsEqualTo(CaseBlind);
    }
}
