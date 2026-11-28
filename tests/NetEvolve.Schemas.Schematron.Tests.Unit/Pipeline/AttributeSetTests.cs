namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:attribute-set</c> and <c>use-attribute-sets</c> (XSLT 2.0 section 7.1, #34): the real XPath evaluator and the public builder.
/// A set is a named list of <c>xsl:attribute</c> instructions that <c>xsl:element</c>, <c>xsl:copy</c>, and a literal result element
/// run before their own attributes and content.
/// </summary>
public class AttributeSetTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Ns =
        "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>";

    private static string Rule(string test) =>
        $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>";

    private static string Principal(string declarations, string test) =>
        Wrap(
            Ns + declarations + Rule(test),
            $" queryBinding=\"xslt2\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
        );

    private static ISchematronValidator Inline(string declarations, string test) =>
        Build(Principal(declarations, test));

    private static string Set(string name, string attributes, string? use = null) =>
        $"<xsl:attribute-set name=\"{name}\""
        + (use is null ? string.Empty : $" use-attribute-sets=\"{use}\"")
        + $">{attributes}</xsl:attribute-set>";

    private static string Attr(string name, string value) => $"<xsl:attribute name=\"{name}\">{value}</xsl:attribute>";

    private static string Var(string content) => $"<xsl:variable name=\"t\">{content}</xsl:variable>";

    [Test]
    public async Task Element_WithTheSet_HasItsAttributes()
    {
        var validator = Inline(
            Set("s", Attr("x", "1") + Attr("y", "2"))
                + Var("<xsl:element name=\"e\" namespace=\"\" use-attribute-sets=\"s\"/>"),
            "$t/e/@x = '1' and $t/e/@y = '2'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task LiteralResultElement_WithTheSet_HasItsAttributes()
    {
        var validator = Inline(
            Set("s", Attr("x", "1")) + Var($"<e xmlns=\"\" xsl:use-attribute-sets=\"s\"/>"),
            "$t/e/@x = '1'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Copy_OfAnElement_WithTheSet_HasItsAttributes()
    {
        var validator = Inline(
            Set("s", Attr("x", "1"))
                + "<xsl:function name=\"f:c\" as=\"element()\"><xsl:param name=\"e\" as=\"element()\"/>"
                + "<xsl:for-each select=\"$e\"><xsl:copy use-attribute-sets=\"s\"/></xsl:for-each></xsl:function>",
            "f:c(.)/@x = '1'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Set_WithSeveralNames_AppliesThemInOrder_TheLaterOverridesTheEarlier()
    {
        var validator = Inline(
            Set("s1", Attr("x", "first") + Attr("y", "only"))
                + Set("s2", Attr("x", "second"))
                + Var("<xsl:element name=\"e\" namespace=\"\" use-attribute-sets=\"s1 s2\"/>"),
            "$t/e/@x = 'second' and $t/e/@y = 'only'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Set_NestedByUseAttributeSets_IncludesTheAttributesOfTheOtherSet()
    {
        var validator = Inline(
            Set("inner", Attr("x", "inner") + Attr("y", "inner"))
                + Set("outer", Attr("x", "outer"), "inner")
                + Var("<xsl:element name=\"e\" namespace=\"\" use-attribute-sets=\"outer\"/>"),
            "$t/e/@x = 'outer' and $t/e/@y = 'inner'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Set_DeclaredAfterItsUse_IsFound()
    {
        var validator = Inline(
            Var("<xsl:element name=\"e\" namespace=\"\" use-attribute-sets=\"s\"/>") + Set("s", Attr("x", "late")),
            "$t/e/@x = 'late'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task LocalAttribute_OverridesTheSet()
    {
        var validator = Inline(
            Set("s", Attr("x", "set") + Attr("y", "set"))
                + Var(
                    "<e xmlns=\"\" xsl:use-attribute-sets=\"s\" x=\"literal\"><xsl:attribute name=\"y\">content</xsl:attribute></e>"
                ),
            "$t/e/@x = 'literal' and $t/e/@y = 'content'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Declarations_OfOneName_AreMerged_TheLaterOverridesTheEarlier()
    {
        var validator = Inline(
            Set("s", Attr("x", "1") + Attr("y", "1"))
                + Set("s", Attr("x", "2"))
                + Var("<xsl:element name=\"e\" namespace=\"\" use-attribute-sets=\"s\"/>"),
            "$t/e/@x = '2' and $t/e/@y = '1'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Declarations_OfOneName_InAnImportedModule_RankBelowThePrincipalModule()
    {
        var module =
            $"<xsl:stylesheet version=\"2.0\" {Xsl}>"
            + Set("s", Attr("x", "low") + Attr("y", "low"))
            + "</xsl:stylesheet>";
        var validator = Builder(
                Principal(
                    "<xsl:import href=\"lib.xsl\"/>"
                        + Set("s", Attr("x", "high"))
                        + Var("<xsl:element name=\"e\" namespace=\"\" use-attribute-sets=\"s\"/>"),
                    "$t/e/@x = 'high' and $t/e/@y = 'low'"
                )
            )
            .WithResolver(new InMemoryResourceResolver().Add("file:///lib.xsl", Encoding.UTF8.GetBytes(module)))
            .BuildNow();

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Attribute_OfTheSet_ReadsAGlobalVariable()
    {
        var validator = Inline(
            "<xsl:variable name=\"n\" select=\"21 * 2\"/>"
                + Set("s", "<xsl:attribute name=\"x\" select=\"$n\"/>")
                + Var("<xsl:element name=\"e\" namespace=\"\" use-attribute-sets=\"s\"/>"),
            "$t/e/@x = '42'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Set_WithAPrefixedName_IsFoundByItsExpandedName()
    {
        var validator = Inline(
            Set("f:s", Attr("x", "1")) + Var("<xsl:element name=\"e\" namespace=\"\" use-attribute-sets=\"f:s\"/>"),
            "$t/e/@x = '1'"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Set_NotUsed_StillBuilds()
    {
        var validator = Inline(Set("s", Attr("x", "1")), "true()");

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Set_ThatUsesItself_IsXtse0720()
    {
        var failure = BuildFailure(
            Principal(
                Set("s", Attr("x", "1"), "s")
                    + Var("<xsl:element name=\"e\" namespace=\"\" use-attribute-sets=\"s\"/>"),
                "true()"
            )
        );

        await Assert.That(failure.Issues.Any(issue => issue.Constraint == "XTSE0720")).IsTrue();
    }

    [Test]
    public async Task Sets_ThatUseEachOther_AreXtse0720_AlsoWhenNoInstructionUsesThem()
    {
        var failure = BuildFailure(Principal(Set("a", Attr("x", "1"), "b") + Set("b", Attr("y", "1"), "a"), "true()"));

        await Assert.That(failure.Issues.Any(issue => issue.Constraint == "XTSE0720")).IsTrue();
    }

    [Test]
    public async Task UseAttributeSets_WithoutADeclaration_IsXtse0710()
    {
        var failure = BuildFailure(
            Principal(Var("<xsl:element name=\"e\" namespace=\"\" use-attribute-sets=\"missing\"/>"), "true()")
        );

        await Assert.That(failure.Issues.Any(issue => issue.Constraint == "XTSE0710")).IsTrue();
    }

    [Test]
    public async Task Set_WithoutAName_FailsTheBuild()
    {
        var failure = BuildFailure(
            Principal("<xsl:attribute-set>" + Attr("x", "1") + "</xsl:attribute-set>", "true()")
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task Set_WithAChildThatIsNotAnAttribute_IsXtse0010()
    {
        var failure = BuildFailure(
            Principal("<xsl:attribute-set name=\"s\"><xsl:text>x</xsl:text></xsl:attribute-set>", "true()")
        );

        await Assert.That(failure.Issues.Any(issue => issue.Constraint == "XTSE0010")).IsTrue();
    }

    [Test]
    public async Task Set_WithAnAttributeThatDoesNotCompile_FailsTheBuild_AlsoWhenNotUsed()
    {
        var failure = BuildFailure(Principal(Set("s", "<xsl:attribute name=\"x\" select=\"1 +\"/>"), "true()"));

        await Assert.That(failure.Issues.Any(issue => issue.Constraint == "XPST0003")).IsTrue();
    }
}
