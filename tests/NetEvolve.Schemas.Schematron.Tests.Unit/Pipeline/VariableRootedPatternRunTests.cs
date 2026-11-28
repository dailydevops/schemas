namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// A rule context and an <c>xsl:key</c> match pattern rooted at a variable reference (#1091, XSLT 3.0 section 5.5): the
/// node, its parent, or after <c>//</c> an ancestor must be one of the nodes of the variable.
/// </summary>
public class VariableRootedPatternRunTests
{
    private const string Xsl = " xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Let = "<let name=\"v\" value=\"/doc/item[@id = 'x']\"/>";

    private const string Document =
        "<doc><item id=\"x\"><c n=\"1\"/><g><c n=\"2\"/></g></item><item id=\"y\"><c n=\"3\"/></item>"
        + "<item id=\"x\"><c n=\"4\"/></item><other><c n=\"5\"/></other></doc>";

    private static ISchematronValidator Context(string context, string binding = "xslt2") =>
        Build(
            Wrap(
                Let
                    + $"<pattern id=\"p\"><rule context=\"{context}\"><assert test=\"false()\">hit</assert></rule></pattern>",
                $" queryBinding=\"{binding}\" schematronEdition=\"2025\"{Xsl}"
            )
        );

    [Test]
    [Arguments("$v", 2)]
    [Arguments("$v/c", 2)]
    [Arguments("$v/*", 3)]
    [Arguments("$v/c/@n", 2)]
    [Arguments("$v//c", 3)]
    [Arguments("$v//@n", 3)]
    [Arguments("$v/g/c", 1)]
    [Arguments("$v/c[@n = '4']", 1)]
    [Arguments("$v/c | other/c", 3)]
    public async Task RuleContext_StartsWithVariable_MatchesTheNodesBelowTheVariableOnes(
        string context,
        int expected
    ) => await Assert.That(Validate(Context(context), Document).Issues.Count).IsEqualTo(expected);

    [Test]
    [Arguments("xslt")]
    [Arguments("xslt2")]
    [Arguments("xslt3")]
    public async Task RuleContext_StartsWithVariable_IsAcceptedUnderTheXsltBindings(string binding) =>
        await Assert.That(Validate(Context("$v//c", binding), Document).Issues.Count).IsEqualTo(3);

    [Test]
    [Arguments("xpath")]
    [Arguments("xpath2")]
    [Arguments("xpath3")]
    public async Task RuleContext_StartsWithVariable_IsRejectedUnderTheXPathBindings(string binding)
    {
        var result = Validate(Context("$v//c", binding), Document);

        await Assert.That(result.Issues.Count).IsEqualTo(1);
        await Assert.That(result.Issues[0].Constraint).IsEqualTo("NES3203");
    }

    [Test]
    public async Task XslKeyMatch_StartsWithVariable_IndexesTheNodesBelowTheVariableOnes()
    {
        const string key = "<xsl:key name=\"c\" match=\"$v//c\" use=\"@n\"/>";
        var validator = Build(
            Wrap(
                Let
                    + key
                    + "<pattern id=\"p\"><rule context=\"doc\"><assert test=\"count(key('c', ('1', '2', '4'))) = 3 and empty(key('c', ('3', '5')))\">Failed.</assert></rule></pattern>",
                $" queryBinding=\"xslt2\" schematronEdition=\"2025\"{Xsl}"
            )
        );

        await Assert.That(Validate(validator, Document).IsValid).IsTrue();
    }
}
