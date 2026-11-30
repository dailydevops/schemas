namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

/// <summary>
/// <c>xsl:where-populated</c>, <c>xsl:on-empty</c>, and <c>xsl:on-non-empty</c> (XSLT 3.0 section 8.4): the vacuous items of the
/// specification, the deemed-empty nodes, the order of the results, and the static rules of the three instructions.
/// </summary>
public class ConditionalContentTests
{
    [Test]
    [Arguments("<r><xsl:where-populated><e/></xsl:where-populated></r>", "<r/>")]
    [Arguments("<r><xsl:where-populated><e><xsl:value-of select=\"''\"/></e></xsl:where-populated></r>", "<r/>")]
    [Arguments("<r><xsl:where-populated><e>x</e></xsl:where-populated></r>", "<r><e>x</e></r>")]
    [Arguments("<r><xsl:where-populated><e a=\"1\"/></xsl:where-populated></r>", "<r/>")]
    [Arguments("<r><xsl:where-populated><e><i/></e></xsl:where-populated></r>", "<r><e><i/></e></r>")]
    [Arguments("<r><xsl:where-populated><xsl:text> </xsl:text></xsl:where-populated></r>", "<r> </r>")]
    [Arguments("<r><xsl:where-populated><xsl:text></xsl:text></xsl:where-populated></r>", "<r/>")]
    [Arguments("<r><xsl:where-populated><xsl:value-of select=\"''\"/></xsl:where-populated></r>", "<r/>")]
    [Arguments("<r><xsl:where-populated/></r>", "<r/>")]
    [Arguments(
        "<r><xsl:where-populated><a><i/></a><e/><b>t</b></xsl:where-populated></r>",
        "<r><a><i/></a><b>t</b></r>"
    )]
    public async Task WherePopulated_KeepsOnlyTheItemsThatAreNotDeemedEmpty(string fragment, string expected)
    {
        ArgumentNullException.ThrowIfNull(fragment);

        await Assert.That(new ConstructionHarness(fragment).Tree()).IsEqualTo(expected);
    }

    [Test]
    public async Task WherePopulated_AtomicItem_IsKept()
    {
        var harness = new ConstructionHarness(
            "<xsl:where-populated><xsl:sequence select=\"1\"/></xsl:where-populated>"
        );

        await Assert.That(harness.Items()).IsEqualTo("atomic");
    }

    [Test]
    [Arguments("<r><xsl:on-empty><x/></xsl:on-empty></r>", "<r><x/></r>")]
    [Arguments("<r><a/><xsl:on-empty><x/></xsl:on-empty></r>", "<r><a/></r>")]
    [Arguments("<r><xsl:value-of select=\"''\"/><xsl:on-empty><x/></xsl:on-empty></r>", "<r><x/></r>")]
    [Arguments("<r><xsl:on-empty select=\"'none'\"/></r>", "<r>none</r>")]
    [Arguments("<r><xsl:text> </xsl:text><xsl:on-empty><x/></xsl:on-empty></r>", "<r> </r>")]
    [Arguments("<r><xsl:if test=\"false()\"><a/></xsl:if><xsl:on-empty><x/></xsl:on-empty></r>", "<r><x/></r>")]
    [Arguments("<r><xsl:sequence select=\"''\"/><xsl:on-empty><x/></xsl:on-empty></r>", "<r><x/></r>")]
    [Arguments("<r><xsl:sequence select=\"1\"/><xsl:on-empty><x/></xsl:on-empty></r>", "<r>1</r>")]
    [Arguments("<r><xsl:document/><xsl:on-empty><x/></xsl:on-empty></r>", "<r><x/></r>")]
    [Arguments("<r><xsl:document><e/></xsl:document><xsl:on-empty><x/></xsl:on-empty></r>", "<r><e/></r>")]
    public async Task OnEmpty_RunsOnlyWhenTheOrdinaryResultIsVacuous(string fragment, string expected)
    {
        ArgumentNullException.ThrowIfNull(fragment);

        await Assert.That(new ConstructionHarness(fragment).Tree()).IsEqualTo(expected);
    }

    [Test]
    [Arguments("<r><xsl:on-non-empty><h/></xsl:on-non-empty></r>", "<r/>")]
    [Arguments("<r><xsl:on-non-empty><h/></xsl:on-non-empty><a/></r>", "<r><h/><a/></r>")]
    [Arguments("<r><a/><xsl:on-non-empty><f/></xsl:on-non-empty></r>", "<r><a/><f/></r>")]
    [Arguments(
        "<r><xsl:on-non-empty><h/></xsl:on-non-empty><a/><xsl:on-non-empty><f/></xsl:on-non-empty></r>",
        "<r><h/><a/><f/></r>"
    )]
    [Arguments("<r><xsl:on-non-empty><h/></xsl:on-non-empty><xsl:value-of select=\"''\"/></r>", "<r/>")]
    [Arguments("<r><xsl:on-non-empty select=\"'h'\"/><a/></r>", "<r>h<a/></r>")]
    [Arguments(
        "<r><xsl:on-non-empty><h/></xsl:on-non-empty><a/><xsl:on-empty><x/></xsl:on-empty></r>",
        "<r><h/><a/></r>"
    )]
    [Arguments("<r><xsl:on-non-empty><h/></xsl:on-non-empty><xsl:on-empty><x/></xsl:on-empty></r>", "<r><x/></r>")]
    public async Task OnNonEmpty_RunsOnlyWhenAnOrdinaryItemIsNotVacuous_InItsPosition(string fragment, string expected)
    {
        ArgumentNullException.ThrowIfNull(fragment);

        await Assert.That(new ConstructionHarness(fragment).Tree()).IsEqualTo(expected);
    }

    [Test]
    public async Task OnEmpty_SeesTheLocalVariableOfTheBody()
    {
        var harness = new ConstructionHarness(
            "<r><xsl:variable name=\"v\" select=\"'z'\"/><xsl:on-empty select=\"$v\"/></r>"
        );

        await Assert.That(harness.Tree()).IsEqualTo("<r>z</r>");
    }

    [Test]
    [Arguments("<r><xsl:on-empty><x/></xsl:on-empty><a/></r>", "NES3003/XTSE0010")]
    [Arguments("<r><xsl:on-empty><x/></xsl:on-empty><xsl:on-empty><y/></xsl:on-empty></r>", "NES3003/XTSE0010")]
    [Arguments("<r><xsl:on-empty select=\"1\"><x/></xsl:on-empty></r>", "NES3003/XTSE3185")]
    [Arguments("<r><xsl:on-non-empty select=\"1\"><x/></xsl:on-non-empty></r>", "NES3003/XTSE3185")]
    public async Task StaticRules_AreReported(string fragment, string codes)
    {
        ArgumentNullException.ThrowIfNull(fragment);

        var harness = new ConstructionHarness(fragment);

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsEqualTo(codes);
    }

    [Test]
    [Arguments("<xsl:where-populated><xsl:document/></xsl:where-populated>", "")]
    [Arguments("<xsl:where-populated><xsl:document><e/></xsl:document></xsl:where-populated>", "<e/>")]
    [Arguments("<xsl:where-populated><xsl:comment>c</xsl:comment></xsl:where-populated>", "<!--c-->")]
    public async Task WherePopulated_DocumentCommentAndEmptyString_FollowTheVacuityRules(
        string fragment,
        string expected
    )
    {
        ArgumentNullException.ThrowIfNull(fragment);

        var items = new ConstructionHarness(fragment).Items();

        await Assert.That(items).IsEqualTo(expected);
    }

    [Test]
    [Arguments("<xsl:where-populated><e/></xsl:where-populated>")]
    [Arguments("<xsl:if test=\"true()\"><a/><xsl:on-non-empty><h/></xsl:on-non-empty></xsl:if>")]
    public async Task Execute_IntoASinkWithoutATree_IsAProblem(string fragment)
    {
        ArgumentNullException.ThrowIfNull(fragment);

        var harness = new ConstructionHarness(fragment);
        using var buffer = new ItemBuffer(10);

        await Assert.That(harness.Execute(buffer)).IsEqualTo(QueryStatus.Problem);
    }

    [Test]
    [Arguments("<xsl:where-populated><xsl:sequence select=\"integer('x')\"/></xsl:where-populated>")]
    [Arguments(
        "<xsl:if test=\"true()\"><xsl:sequence select=\"integer('x')\"/><xsl:on-non-empty><h/></xsl:on-non-empty></xsl:if>"
    )]
    [Arguments("<xsl:if test=\"true()\"><a/><xsl:on-non-empty select=\"integer('x')\"/></xsl:if>")]
    [Arguments("<xsl:if test=\"true()\"><xsl:on-empty select=\"integer('x')\"/></xsl:if>")]
    public async Task Execute_WithAFailingBody_IsAProblem(string fragment)
    {
        ArgumentNullException.ThrowIfNull(fragment);

        var harness = new ConstructionHarness(fragment);

        await Assert.That(harness.Tree()).StartsWith("problem:");
    }

    [Test]
    [Arguments("<xsl:where-populated><xsl:bogus/></xsl:where-populated>")]
    [Arguments("<xsl:if test=\"true()\"><xsl:on-empty><xsl:bogus/></xsl:on-empty></xsl:if>")]
    public async Task Compile_WithABrokenBody_ReportsTheProblemAndNoExecutable(string fragment)
    {
        ArgumentNullException.ThrowIfNull(fragment);

        var harness = new ConstructionHarness(fragment);

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsNotEmpty();
    }

    [Test]
    [Arguments("<r><xsl:on-empty select=\"'none'\"> </xsl:on-empty></r>", "<r>none</r>")]
    [Arguments("<r><xsl:on-empty select=\"'none'\"><xsl:fallback/></xsl:on-empty></r>", "<r>none</r>")]
    public async Task OnEmpty_SelectWithOnlyWhitespaceOrFallback_HasNoContent(string fragment, string expected)
    {
        ArgumentNullException.ThrowIfNull(fragment);

        await Assert.That(new ConstructionHarness(fragment).Tree()).IsEqualTo(expected);
    }
}
