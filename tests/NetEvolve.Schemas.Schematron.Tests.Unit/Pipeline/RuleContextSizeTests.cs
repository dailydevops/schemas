namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The size of the context of a rule (#1600): <c>last()</c> in an assertion is the number of sibling nodes the rule context
/// selects for the parent step, resolved only when <c>last()</c> is used.
/// </summary>
public class RuleContextSizeTests
{
    private const string Xslt3 =
        " queryBinding=\"xslt3\" schematronEdition=\"2025\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static string Messages(string schema, string instance) =>
        string.Join("|", Validate(Build(schema), instance).Issues.Select(issue => issue.Message));

    private static string Rule(string test, string context = "a", string attributes = "") =>
        Wrap(
            "<pattern id=\"p\"><rule context=\""
                + context
                + "\"><assert test=\""
                + test
                + "\">fail</assert></rule></pattern>",
            attributes
        );

    [Test]
    [Arguments("<r><a/><a/><a/></r>", "a", "last() = 3")]
    [Arguments("<r><a/><b/><a/></r>", "a", "last() = 2")]
    [Arguments("<r><a/><b/><a/></r>", "r/*", "last() = 3")]
    [Arguments("<r><a/></r>", "a", "last() = 1")]
    [Arguments("<a/>", "a", "last() = 1")]
    [Arguments("<a/>", "/", "last() = 1")]
    [Arguments("<a x='1' y='2' z='3'/>", "@*", "last() = 3")]
    [Arguments("<a x='1' y='2' z='3'/>", "@x", "last() = 1")]
    [Arguments("<r><a/><a/></r>", "a[last() = 2]", "last() = 2")]
    public async Task Last_InAnAssertion_IsTheNumberOfMatchingSiblings(string instance, string context, string test) =>
        await Assert.That(Messages(Rule(test, context), instance)).IsEqualTo(string.Empty);

    [Test]
    public async Task Last_WhenASiblingFailsTheContext_DoesNotCountIt()
    {
        var schema = Wrap(
            "<ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/><pattern id=\"p\"><rule context=\"a[xs:integer(@v) = 1]\"><assert test=\"last() = 2\">fail</assert></rule></pattern>",
            " queryBinding=\"xslt2\" schematronEdition=\"2025\""
        );

        await Assert.That(Messages(schema, "<r><a v='1'/><a v='x'/><a v='1'/></r>")).DoesNotContain("fail");
    }

    [Test]
    public async Task Last_ForEveryNodeOfTheMatchSet_IsTheSame() =>
        await Assert.That(Messages(Rule("last() = 4"), "<r><a/><a/><a/><a/></r>")).IsEqualTo(string.Empty);

    [Test]
    public async Task Last_InADifferentParent_CountsOnlyItsOwnSiblings() =>
        await Assert
            .That(Messages(Rule("last() = count(../a)"), "<r><s><a/><a/></s><t><a/><a/><a/></t></r>"))
            .IsEqualTo(string.Empty);

    [Test]
    public async Task Last_InAMessage_IsTheSize() =>
        await Assert
            .That(
                Messages(
                    Wrap(
                        "<pattern id=\"p\"><rule context=\"a\"><assert test=\"false()\"><value-of select=\"last()\"/></assert></rule></pattern>"
                    ),
                    "<r><a/><b/><a/></r>"
                )
            )
            .IsEqualTo("2|2");

    [Test]
    public async Task Last_InAForEachBody_IsTheSizeOfTheSelectSequence()
    {
        var schema = Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/>"
                + "<xsl:function name=\"f:n\"><xsl:for-each select=\"(1, 2, 3)\"><xsl:sequence select=\"last()\"/></xsl:for-each></xsl:function>"
                + "<pattern id=\"p\"><rule context=\"a\"><assert test=\"string-join(for $x in f:n() return string($x), '') = '333' and last() = 2\">fail</assert></rule></pattern>",
            Xslt3 + " xmlns:f=\"urn:f\""
        );

        await Assert.That(Messages(schema, "<r><a/><a/></r>")).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Last_WhenTheRuleContextIsNotUsedByLast_IsNeverCounted() =>
        await Assert.That(Messages(Rule("position() = 1"), "<r><a/><a/></r>")).IsEqualTo(string.Empty);
}
