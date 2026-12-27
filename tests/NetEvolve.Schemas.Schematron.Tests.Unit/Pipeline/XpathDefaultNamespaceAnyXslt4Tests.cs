namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The value <c>##any</c> of <c>xpath-default-namespace</c> under <c>xslt4</c> (XSLT 4.0 draft, section "Unprefixed Lexical QNames", #2908): an unprefixed
/// element name of an expression or a pattern matches in any namespace or none, and an unprefixed type name is in the XML Schema namespace. Under
/// <c>xslt3</c> the value is a namespace name as before.
/// </summary>
public class XpathDefaultNamespaceAnyXslt4Tests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    // The items are in three namespaces and one has two attributes of the same local name.
    private const string Instance =
        "<doc xmlns=\"urn:a\"><item/><item xmlns=\"urn:b\" a=\"1\" xmlns:x=\"urn:x\" x:a=\"2\"/><item xmlns=\"\"/></doc>";

    private static string Principal(string function, string expected, string binding = "xslt4", string extra = "") =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/><ns prefix=\"b\" uri=\"urn:b\"/>"
                + function
                + extra
                + $"<pattern id=\"p\"><rule context=\"/*\"><assert test=\"f:run(.) = {expected}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\""
        );

    private static string Run(string select, string attributes) =>
        $"<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:sequence select=\"{select}\" {attributes}/></xsl:function>";

    private static async Task AssertValid(string principal)
    {
        var result = Validate(Build(principal), Instance);

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    [Test]
    public async Task Expression_UnprefixedElementName_MatchesInEveryNamespaceAndInNone() =>
        await AssertValid(Principal(Run("count($n/item)", "xpath-default-namespace=\"##any\""), "3"));

    [Test]
    public async Task Expression_UnprefixedAttributeName_StaysInNoNamespace() =>
        await AssertValid(Principal(Run("count($n/*/@a)", "xpath-default-namespace=\"##any\""), "1"));

    [Test]
    public async Task Expression_PrefixedElementName_IsNotAWildcard() =>
        await AssertValid(Principal(Run("count($n/b:item)", "xpath-default-namespace=\"##any\""), "1"));

    [Test]
    public async Task Expression_ElementTest_MatchesInEveryNamespace() =>
        await AssertValid(Principal(Run("count($n/element(item))", "xpath-default-namespace=\"##any\""), "3"));

    [Test]
    public async Task Expression_InnerEmptyValue_ResetsTheWildcard()
    {
        var function =
            "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/>"
            + "<xsl:if test=\"true()\" xpath-default-namespace=\"##any\">"
            + "<xsl:sequence select=\"count($n/item)\" xpath-default-namespace=\"\"/></xsl:if></xsl:function>";

        await AssertValid(Principal(function, "1"));
    }

    [Test]
    public async Task Expression_InnerNamespace_ReplacesTheWildcard()
    {
        var function =
            "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/>"
            + "<xsl:if test=\"true()\" xpath-default-namespace=\"##any\">"
            + "<xsl:sequence select=\"count($n/item)\" xpath-default-namespace=\"urn:b\"/></xsl:if></xsl:function>";

        await AssertValid(Principal(function, "1"));
    }

    [Test]
    public async Task Expression_Wildcard_OnALiteralResultElement_ReachesItsAttributeValueTemplates()
    {
        var function =
            "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/>"
            + "<xsl:variable name=\"e\"><r xsl:xpath-default-namespace=\"##any\" c=\"{count($n/item)}\"/></xsl:variable>"
            + "<xsl:sequence select=\"xs:integer($e/*/@c)\"/></xsl:function>";

        await AssertValid(Principal(function, "3"));
    }

    [Test]
    public async Task Expression_UnprefixedTypeName_IsInTheSchemaNamespace() =>
        await AssertValid(
            Principal(Run("count($n/item) instance of integer", "xpath-default-namespace=\"##any\""), "true()")
        );

    [Test]
    public async Task Expression_WithAnyAndWithoutAny_GiveDifferentResultsForOneExpressionText()
    {
        var function =
            "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/>"
            + "<xsl:variable name=\"a\" select=\"count($n/item)\" xpath-default-namespace=\"##any\"/>"
            + "<xsl:variable name=\"b\" select=\"count($n/item)\" xpath-default-namespace=\"urn:a\"/>"
            + "<xsl:sequence select=\"$a * 10 + $b\"/></xsl:function>";

        await AssertValid(Principal(function, "31"));
    }

    [Test]
    public async Task Expression_UnderXslt3_TheValueIsANamespaceName() =>
        await AssertValid(Principal(Run("count($n/item)", "xpath-default-namespace=\"##any\""), "0", "xslt3"));

    // Two rules for item: the wildcard has the priority -0.25, as *:item has, so the later rule wins, where a name in one namespace (priority 0) would win.
    [Test]
    public async Task Pattern_UnprefixedName_HasTheDefaultPriorityOfAWildcardOnTheNamespace()
    {
        var function =
            "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"$n/*[1]\" mode=\"m\"/></xsl:function>"
            + "<xsl:template match=\"item\" mode=\"m\" xpath-default-namespace=\"##any\"><xsl:sequence select=\"1\"/></xsl:template>"
            + "<xsl:template match=\"*:item\" mode=\"m\"><xsl:sequence select=\"2\"/></xsl:template>";

        await AssertValid(Principal(function, "2"));
    }

    [Test]
    public async Task Pattern_UnprefixedName_MatchesInEveryNamespace()
    {
        var function =
            "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"$n/*\" mode=\"m\"/></xsl:function>"
            + "<xsl:template match=\"item\" mode=\"m\" xpath-default-namespace=\"##any\"><xsl:sequence select=\"1\"/></xsl:template>";

        await AssertValid(Principal(function, "(1, 1, 1)"));
    }

    [Test]
    public async Task Pattern_WithoutAny_StillNeedsTheNamespace()
    {
        var function =
            "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"$n/*\" mode=\"m\"/></xsl:function>"
            + "<xsl:template match=\"item\" mode=\"m\" xpath-default-namespace=\"urn:b\"><xsl:sequence select=\"1\"/></xsl:template>";

        await AssertValid(Principal(function, "1"));
    }

    [Test]
    public async Task Types_ElementTestAndTypedVariable_UseTheWildcard()
    {
        var function =
            "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/>"
            + "<xsl:variable name=\"v\" as=\"element(item)*\" select=\"$n/item\" xpath-default-namespace=\"##any\"/>"
            + "<xsl:variable name=\"w\" as=\"element()*\" select=\"$n/item\" xpath-default-namespace=\"##any\"/>"
            + "<xsl:variable name=\"c\" as=\"integer\" select=\"count($v)\" xpath-default-namespace=\"##any\"/>"
            + "<xsl:sequence select=\"$c + count($w)\"/></xsl:function>";

        await AssertValid(Principal(function, "6"));
    }

    [Test]
    public async Task Pattern_ElementTest_MatchesInEveryNamespace()
    {
        var function =
            "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:apply-templates select=\"$n/*\" mode=\"m\"/></xsl:function>"
            + "<xsl:template match=\"element(item)\" mode=\"m\" xpath-default-namespace=\"##any\"><xsl:sequence select=\"1\"/></xsl:template>";

        await AssertValid(Principal(function, "(1, 1, 1)"));
    }

    [Test]
    public async Task Expression_CastAndTypeAvailable_UseTheSchemaNamespaceForTypeNames() =>
        await AssertValid(
            Principal(
                Run(
                    "(count($n/item) cast as integer) + (if (type-available('integer')) then 0 else 100)",
                    "xpath-default-namespace=\"##any\""
                ),
                "3"
            )
        );
}
