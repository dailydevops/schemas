namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>Conditional element inclusion with <c>use-when</c> (XSLT 2.0 section 3.12, #40): a static condition removes an element and its subtree before compile.</summary>
public class UseWhenTests
{
    private const string Attributes =
        " queryBinding=\"xslt2\" schematronEdition=\"2025\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:f=\"urn:f\"";

    private const string Ns = "<ns prefix=\"f\" uri=\"urn:f\"/>";

    private const string Document = "<doc/>";

    private static ISchematronValidator Of(string declarations, string test) =>
        Builder(
                Wrap(
                    Ns
                        + declarations
                        + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
                    Attributes
                ),
                "file:///schemas/rules.sch"
            )
            .BuildNow();

    private static async Task Holds(string declarations, string test) =>
        await Assert.That(Validate(Of(declarations, test), Document).IsValid).IsTrue().Because(test);

    [Test]
    public async Task Function_WithFalseCondition_IsNotCompiledAndNotDeclared() =>
        await Holds(
            "<xsl:function name=\"f:x\" use-when=\"false()\"><xsl:param name=\"n\"/><xsl:sequence select=\"$n +\"/></xsl:function>"
                + "<xsl:function name=\"f:x\"><xsl:param name=\"n\"/><xsl:sequence select=\"$n + 1\"/></xsl:function>",
            "f:x(1) = 2"
        );

    [Test]
    public async Task Function_WithTrueCondition_IsCompiled() =>
        await Holds(
            "<xsl:function name=\"f:x\" use-when=\"true()\"><xsl:param name=\"n\"/><xsl:sequence select=\"$n + 1\"/></xsl:function>",
            "f:x(1) = 2"
        );

    [Test]
    public async Task Function_WithStaticSystemPropertyCondition_PicksTheMatchingDeclaration() =>
        await Holds(
            "<xsl:function xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" name=\"f:x\" use-when=\"system-property('xsl:version') = '2.0'\"><xsl:param name=\"n\"/><xsl:sequence select=\"1\"/></xsl:function>"
                + "<xsl:function xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" name=\"f:x\" use-when=\"system-property('xsl:version') != '2.0'\"><xsl:param name=\"n\"/><xsl:sequence select=\"2\"/></xsl:function>",
            "f:x(0) = 1 or f:x(0) = 2"
        );

    [Test]
    public async Task Function_WithFunctionAvailableCondition_IsChosenByTheCondition() =>
        await Holds(
            "<xsl:function name=\"f:x\" use-when=\"function-available('no-such-function')\"><xsl:sequence select=\"no-such-function()\"/></xsl:function>"
                + "<xsl:function name=\"f:x\" use-when=\"not(function-available('no-such-function'))\"><xsl:sequence select=\"7\"/></xsl:function>",
            "f:x() = 7"
        );

    [Test]
    public async Task Instruction_WithFalseCondition_IsDroppedFromTheBody() =>
        await Holds(
            "<xsl:function name=\"f:x\"><xsl:sequence select=\"1\"/><xsl:sequence select=\"1 +\" use-when=\"false()\"/><xsl:sequence select=\"2\"/></xsl:function>",
            "count(f:x()) = 2"
        );

    [Test]
    public async Task LiteralResultElement_WithTheXslUseWhenAttribute_IsDroppedWhenFalse() =>
        await Holds(
            "<xsl:function name=\"f:x\"><a xsl:use-when=\"false()\"/><b xsl:use-when=\"true()\"/></xsl:function>",
            "count(f:x()) = 1"
        );

    [Test]
    public async Task Choose_BranchWithFalseCondition_IsDropped() =>
        await Holds(
            "<xsl:function name=\"f:x\"><xsl:choose><xsl:when test=\"true()\" use-when=\"false()\"><xsl:sequence select=\"1\"/></xsl:when><xsl:when test=\"false()\"><xsl:sequence select=\"3\"/></xsl:when><xsl:otherwise><xsl:sequence select=\"2\"/></xsl:otherwise></xsl:choose></xsl:function>",
            "f:x() = 2"
        );

    [Test]
    public async Task Instruction_WithTrueCondition_IsKeptInTheBody() =>
        await Holds(
            "<xsl:function name=\"f:x\"><xsl:sequence select=\"1\"/><xsl:sequence select=\"2\" use-when=\"true()\"/></xsl:function>",
            "count(f:x()) = 2"
        );

    [Test]
    public async Task Choose_BranchWithTrueCondition_IsKept() =>
        await Holds(
            "<xsl:function name=\"f:x\"><xsl:choose><xsl:when test=\"true()\" use-when=\"true()\"><xsl:sequence select=\"1\"/></xsl:when><xsl:otherwise><xsl:sequence select=\"2\"/></xsl:otherwise></xsl:choose></xsl:function>",
            "f:x() = 1"
        );

    [Test]
    public async Task LiteralResultElement_WithTheUnprefixedUseWhenAttribute_KeepsItAsAnOrdinaryAttribute() =>
        await Holds(
            "<xsl:function name=\"f:x\"><a use-when=\"false()\"/></xsl:function>",
            "count(f:x()) = 1 and f:x()/@use-when = 'false()'"
        );

    [Test]
    public async Task Condition_ReadingTheContextItem_FailsTheBuild()
    {
        var failure = BuildFailure(
            Wrap(
                Ns
                    + "<xsl:function name=\"f:x\" use-when=\"boolean(.)\"><xsl:sequence select=\"1\"/></xsl:function>"
                    + "<pattern id=\"p\"><rule context=\"doc\"><assert test=\"true()\">Failed.</assert></rule></pattern>",
                Attributes
            ),
            "file:///schemas/rules.sch"
        );

        await Assert.That(failure.Message).Contains("NES3300");
    }

    [Test]
    public async Task Condition_ThatIsNotAnExpression_FailsTheBuild()
    {
        var failure = BuildFailure(
            Wrap(
                Ns
                    + "<xsl:function name=\"f:x\" use-when=\"1 +\"><xsl:sequence select=\"1\"/></xsl:function>"
                    + "<pattern id=\"p\"><rule context=\"doc\"><assert test=\"true()\">Failed.</assert></rule></pattern>",
                Attributes
            ),
            "file:///schemas/rules.sch"
        );

        await Assert.That(failure.Message).Contains("NES3202");
    }
}
