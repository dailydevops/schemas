namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:context-item</c> of a named template (XSLT 3.0 section 10.3.1, #1546): the <see langword="use"/> and <see langword="as"/>
/// attributes are checked against the context item of the <c>xsl:call-template</c> before the body runs.
/// </summary>
public class TemplateContextItemTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Ns =
        "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>";

    private static ISchematronValidator Inline(string declarations, string test) =>
        Build(
            Wrap(
                Ns
                    + declarations
                    + $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
                $" queryBinding=\"xslt2\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
            )
        );

    private static string Tpl(string contextItem, string body = "<xsl:sequence select=\"1\"/>", string rest = "") =>
        $"<xsl:template name=\"t\">{contextItem}{rest}{body}</xsl:template>";

    // The call runs with the focus of an xsl:for-each over the given item, or without a focus when the item is empty.
    private static string Run(string item) =>
        item.Length == 0
            ? "<xsl:function name=\"f:run\"><xsl:call-template name=\"t\"/></xsl:function>"
            : $"<xsl:function name=\"f:run\"><xsl:for-each select=\"{item}\"><xsl:call-template name=\"t\"/></xsl:for-each></xsl:function>";

    private static string Messages(ValidationResult result) =>
        string.Join("|", result.Issues.Select(issue => issue.Constraint + issue.Message));

    private static string Item(string use, string type) => $"<xsl:context-item use=\"{use}\" as=\"{type}\"/>";

    [Test]
    [Arguments("required", "xs:integer", "42")]
    [Arguments("optional", "xs:integer", "42")]
    [Arguments("required", "item()", "'x'")]
    [Arguments("optional", "xs:string", "'x'")]
    public async Task Call_WithAMatchingContextItem_Runs(string use, string type, string item)
    {
        ArgumentNullException.ThrowIfNull(item);

        var validator = Inline(Tpl(Item(use, type)) + Run(item), "f:run() = 1");

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    [Arguments("required")]
    [Arguments("optional")]
    public async Task Call_WithAMismatchingContextItem_IsXTTE3090(string use)
    {
        var validator = Inline(Tpl(Item(use, "xs:integer")) + Run("'x'"), "f:run() = 1");

        var result = Validate(validator, "<a/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(Messages(result)).Contains("XTTE3090").And.Contains("xs:integer");
    }

    [Test]
    public async Task Required_WithoutAContextItem_IsXTTE3090()
    {
        var validator = Inline(Tpl(Item("required", "xs:integer")) + Run(string.Empty), "f:run() = 1");

        var result = Validate(validator, "<a/>");

        await Assert.That(Messages(result)).Contains("XTTE3090").And.Contains("requires a context item");
    }

    [Test]
    public async Task Optional_WithoutAContextItem_Runs()
    {
        var validator = Inline(Tpl(Item("optional", "xs:integer")) + Run(string.Empty), "f:run() = 1");

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Absent_WithAContextItem_Runs()
    {
        var validator = Inline(Tpl("<xsl:context-item use=\"absent\"/>") + Run("42"), "f:run() = 1");

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Absent_HidesTheContextItemFromTheBody()
    {
        var validator = Inline(
            Tpl("<xsl:context-item use=\"absent\"/>", "<xsl:sequence select=\".\"/>") + Run("42"),
            "f:run() = 1"
        );

        var result = Validate(validator, "<a/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(Messages(result)).Contains("XPDY0002");
    }

    [Test]
    public async Task Absent_RestoresTheFocusOfTheCaller()
    {
        var declarations =
            Tpl("<xsl:context-item use=\"absent\"/>")
            + "<xsl:function name=\"f:run\"><xsl:for-each select=\"42\"><xsl:call-template name=\"t\"/><xsl:sequence select=\".\"/></xsl:for-each></xsl:function>";
        var validator = Inline(declarations, "string-join(for $i in f:run() return string($i), ',') = '1,42'");

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Default_IsOptionalWithTheTypeItem()
    {
        var validator = Inline(Tpl("<xsl:context-item/>") + Run("'x'"), "f:run() = 1");

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Parameters_AfterTheContextItem_AreBound()
    {
        var validator = Inline(
            "<xsl:template name=\"t\"><xsl:context-item as=\"xs:integer\"/><xsl:param name=\"x\"/><xsl:sequence select=\"$x\"/></xsl:template>"
                + "<xsl:function name=\"f:run\"><xsl:for-each select=\"42\"><xsl:call-template name=\"t\"><xsl:with-param name=\"x\" select=\"1\"/></xsl:call-template></xsl:for-each></xsl:function>",
            "f:run() = 1"
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    [Arguments("absent-with-as", "XTSE3089")]
    [Arguments("invalid-use", "XTSE0020")]
    [Arguments("invalid-type", "XPST0003")]
    [Arguments("after-param", "XTSE0010")]
    [Arguments("twice", "XTSE0010")]
    public async Task StaticError_IsReportedWithTheConstraintOfTheRule(string scenario, string constraint)
    {
        var declarations = scenario switch
        {
            "absent-with-as" => Tpl(Item("absent", "item()")),
            "invalid-use" => Tpl("<xsl:context-item use=\"maybe\"/>"),
            "invalid-type" => Tpl("<xsl:context-item as=\"xs:\"/>"),
            "after-param" => Tpl(string.Empty, rest: "<xsl:param name=\"x\"/><xsl:context-item/>"),
            _ => Tpl("<xsl:context-item/><xsl:context-item/>"),
        };

        var failure = Capture(() => _ = Inline(declarations, "true()"));

        await Assert.That(failure.Issues.Select(issue => issue.Constraint)).Contains(constraint);
    }

    [Test]
    public async Task Absent_HidesTheContextItemFromParameterDefaults()
    {
        var validator = Inline(
            "<xsl:template name=\"t\"><xsl:context-item use=\"absent\"/><xsl:param name=\"x\" select=\".\"/><xsl:sequence select=\"$x\"/></xsl:template>"
                + Run("42"),
            "f:run() = 1"
        );

        var result = Validate(validator, "<a/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(Messages(result)).Contains("XPDY0002");
    }

    [Test]
    public async Task Parameters_AfterTheContextItem_AreKnownToTheCall()
    {
        var declarations =
            "<xsl:template name=\"t\"><xsl:context-item as=\"xs:integer\"/><xsl:param name=\"x\" required=\"yes\"/><xsl:sequence select=\"$x\"/></xsl:template>"
            + "<xsl:function name=\"f:run\"><xsl:for-each select=\"42\"><xsl:call-template name=\"t\"/></xsl:for-each></xsl:function>";

        var failure = Capture(() => _ = Inline(declarations, "true()"));

        await Assert.That(failure.Issues.Select(issue => issue.Constraint)).Contains("XTSE0690");
    }

    [Test]
    [Arguments("<xsl:template name=\"t\"><xsl:sequence select=\"1\"/><xsl:context-item/></xsl:template>")]
    [Arguments("<xsl:function name=\"f:run\"><xsl:context-item/><xsl:sequence select=\"1\"/></xsl:function>")]
    public async Task ContextItem_OutsideTheHeadOfATemplate_IsReported(string declarations)
    {
        ArgumentNullException.ThrowIfNull(declarations);

        var failure = Capture(() => _ = Inline(declarations, "true()"));

        await Assert
            .That(failure.Issues.Select(issue => issue.Message))
            .Contains(m => m.Contains("context-item", StringComparison.Ordinal));
    }
}
