namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:strip-space</c> and <c>xsl:preserve-space</c> (XSLT 2.0 section 4.3, #36): the whitespace-only text nodes of the validated
/// instance that the declarations strip are not in the tree the rules see.
/// </summary>
public class WhitespaceStrippingRunTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Instance = "<doc> <a> </a> <b> x </b> </doc>";

    private static ISchematronValidator Inline(string declarations, string test) =>
        Build(
            Wrap(
                declarations
                    + "<ns prefix=\"n\" uri=\"urn:n\"/>"
                    + $"<pattern id=\"p\"><rule context=\"/*\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
                $" queryBinding=\"xslt2\" schematronEdition=\"2025\" {Xsl} xmlns:n=\"urn:n\""
            )
        );

    // The text nodes of the instance: three whitespace nodes of doc, one of a, and a mixed one of b.
    [Test]
    public async Task WithoutADeclaration_EveryTextNodeStays()
    {
        var validator = Inline(string.Empty, "count(text()) = 3 and count(a/text()) = 1 and count(b/text()) = 1");

        await Assert.That(Validate(validator, Instance).IsValid).IsTrue();
    }

    [Test]
    public async Task StripSpace_Star_RemovesTheWhitespaceOnlyNodesAndKeepsTheOthers()
    {
        var validator = Inline(
            "<xsl:strip-space elements=\"*\"/>",
            "count(text()) = 0 and count(a/text()) = 0 and b/text() = ' x '"
        );

        await Assert.That(Validate(validator, Instance).IsValid).IsTrue();
    }

    [Test]
    [Arguments("a", "count(text()) = 3 and count(a/text()) = 0")]
    [Arguments("doc a", "count(text()) = 0 and count(a/text()) = 0")]
    [Arguments("*:a", "count(text()) = 3 and count(a/text()) = 0")]
    [Arguments("Q{}a", "count(text()) = 3 and count(a/text()) = 0")]
    [Arguments("  doc\n\t", "count(text()) = 0 and count(a/text()) = 1")]
    public async Task StripSpace_NameTestList_StripsTheMatchedElementsOnly(string elements, string test)
    {
        var validator = Inline($"<xsl:strip-space elements=\"{elements}\"/>", test);

        await Assert.That(Validate(validator, Instance).IsValid).IsTrue();
    }

    [Test]
    public async Task StripSpace_PrefixAndNamespaceWildcards_MatchTheNamespaceOfTheElement()
    {
        const string Namespaced = "<n:doc xmlns:n=\"urn:n\"> <a> </a> </n:doc>";

        var byPrefix = Inline("<xsl:strip-space elements=\"n:*\"/>", "count(text()) = 0 and count(*:a/text()) = 1");
        var byUri = Inline("<xsl:strip-space elements=\"Q{urn:n}*\"/>", "count(text()) = 0 and count(*:a/text()) = 1");
        var unmatched = Inline("<xsl:strip-space elements=\"doc\"/>", "count(text()) = 2");

        await Assert.That(Validate(byPrefix, Namespaced).IsValid).IsTrue();
        await Assert.That(Validate(byUri, Namespaced).IsValid).IsTrue();
        await Assert.That(Validate(unmatched, Namespaced).IsValid).IsTrue();
    }

    // Priority: a QName test beats a wildcard, so preserve-space of doc keeps its text although everything else is stripped.
    [Test]
    public async Task PreserveSpace_WithAHigherPriority_WinsOverStripSpaceOfTheWildcard()
    {
        var validator = Inline(
            "<xsl:strip-space elements=\"*\"/><xsl:preserve-space elements=\"doc\"/>",
            "count(text()) = 3 and count(a/text()) = 0"
        );

        await Assert.That(Validate(validator, Instance).IsValid).IsTrue();
    }

    [Test]
    public async Task PreserveSpace_WithTheSamePriority_LastDeclarationWins()
    {
        var preserved = Inline(
            "<xsl:strip-space elements=\"doc\"/><xsl:preserve-space elements=\"doc\"/>",
            "count(text()) = 3"
        );
        var stripped = Inline(
            "<xsl:preserve-space elements=\"doc\"/><xsl:strip-space elements=\"doc\"/>",
            "count(text()) = 0"
        );

        await Assert.That(Validate(preserved, Instance).IsValid).IsTrue();
        await Assert.That(Validate(stripped, Instance).IsValid).IsTrue();
    }

    [Test]
    public async Task XmlSpace_PreserveOnAnAncestor_KeepsTheTextUntilACloserDefault()
    {
        const string Spaces =
            "<doc><a xml:space=\"preserve\"> <b> </b><c xml:space=\"default\"> </c></a><d> </d></doc>";
        var validator = Inline(
            "<xsl:strip-space elements=\"*\"/>",
            "count(a/text()) = 1 and count(a/b/text()) = 1 and count(a/c/text()) = 0 and count(d/text()) = 0"
        );

        await Assert.That(Validate(validator, Spaces).IsValid).IsTrue();
    }

    [Test]
    public async Task StripSpace_KeepsCommentsAttributesAndProcessingInstructionsOfTheInstance()
    {
        const string Rich = "<doc id=\"1\"> <!--c--> <?pi x?> <a/> </doc>";
        var validator = Inline(
            "<xsl:strip-space elements=\"*\"/>",
            "@id = '1' and count(comment()) = 1 and count(processing-instruction()) = 1 and count(node()) = 3"
        );

        await Assert.That(Validate(validator, Rich).IsValid).IsTrue();
    }

    [Test]
    public async Task StripSpace_KeepsTheLineOfAnElementInTheIssueLocation()
    {
        var validator = Build(
            Wrap(
                "<xsl:strip-space elements=\"*\"/>"
                    + "<pattern id=\"p\"><rule context=\"b\"><assert test=\"false()\">Failed.</assert></rule></pattern>",
                $" queryBinding=\"xslt2\" schematronEdition=\"2025\" {Xsl}"
            )
        );

        var result = Validate(validator, "<doc>\n  <a/>\n  <b/>\n</doc>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[0].Location.Line).IsEqualTo(3);
    }

    [Test]
    public async Task StripSpace_IsPerRunAndLeavesTheNextRunWithItsOwnTree()
    {
        var validator = Inline("<xsl:strip-space elements=\"*\"/>", "count(.//text()) = 1");

        var first = Validate(validator, "<doc> <a>x</a> </doc>");
        var second = Validate(validator, "<doc> <a> </a> <b>y</b> </doc>");

        await Assert.That(first.IsValid).IsTrue();
        await Assert.That(second.IsValid).IsTrue();
    }
}
