namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// An <c>xsl:key</c> match pattern rooted at a global variable (#1535, XSLT 3.0 section 5.5): the key indexes
/// only the nodes below the variable nodes, and a variable that reads the key is a circularity.
/// </summary>
public class VariableRootedKeyMatchRunTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private const string Document =
        "<doc><item id=\"x\"/><g><item id=\"x\"/><sub><item id=\"x\"/></sub></g><h><item id=\"x\"/></h></doc>";

    private static ISchematronValidator Inline(string declarations, string test) =>
        Build(
            Wrap(
                declarations
                    + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
                $" queryBinding=\"xslt2\" schematronEdition=\"2025\" {Xsl}"
            )
        );

    [Test]
    [Arguments("$v//item", 2)]
    [Arguments("$v/item", 1)]
    [Arguments("$v/sub/item", 1)]
    [Arguments("$v//item[@id = 'x']", 2)]
    public async Task Key_MatchStartsWithSchemaLet_IndexesOnlyNodesBelowTheVariable(string match, int expected)
    {
        var validator = Inline(
            $"<let name=\"v\" value=\"/doc/g\"/><xsl:key name=\"k\" match=\"{match}\" use=\"@id\"/>",
            $"count(key('k', 'x')) = {expected}"
        );

        await Assert.That(Validate(validator, Document).IsValid).IsTrue();
    }

    [Test]
    public async Task Key_MatchStartsWithGlobalVariable_IndexesOnlyNodesBelowTheVariable()
    {
        var validator = Inline(
            "<xsl:variable name=\"v\" select=\"/doc/h\"/><xsl:key name=\"k\" match=\"$v//item\" use=\"@id\"/>",
            "count(key('k', 'x')) = 1"
        );

        await Assert.That(Validate(validator, Document).IsValid).IsTrue();
    }

    [Test]
    public async Task Key_VariableThatCallsTheKey_IsReportedAsCycle()
    {
        var validator = Inline(
            "<xsl:variable name=\"v\" select=\"key('k', 'x')\"/><xsl:key name=\"k\" match=\"$v//item\" use=\"@id\"/>",
            "count(key('k', 'x')) = 0"
        );

        var result = Validate(validator, Document);

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(string.Join("|", result.Issues.Select(i => i.Message))).Contains("is circular");
    }
}
