namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The default pipeline hands an embedded content to the slot binder and to the assertion evaluator (#914): a <see langword="let"/>
/// with element content and a property with <c>xsl:copy-of</c> are built instead of reported as NES3204.
/// </summary>
public class EmbeddedContentWiringTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    [Test]
    public async Task LetWithElementContent_IsBound_AndTheAssertionSeesIt()
    {
        var schema = Wrap(
            "<let name=\"v\"><item>hello</item></let>"
                + "<pattern><rule context=\"a\"><assert test=\"contains($v, 'hello')\">Missing.</assert></rule></pattern>"
        );

        var result = Validate(Build(schema), "<a/>");

        await Assert.That(result.Issues.Select(i => i.Message)).IsEmpty();
    }

    [Test]
    public async Task PropertyWithCopyOf_IsBuilt_AndReportedWithoutAProblem()
    {
        var schema = Wrap(
            "<properties><property id=\"p\"><xsl:copy-of select=\"@id\"/></property></properties>"
                + "<pattern><rule context=\"a\"><assert test=\"false()\" properties=\"p\">Failed.</assert></rule></pattern>",
            " " + Xsl
        );

        var result = Validate(Build(schema), "<a id=\"7\"/>");

        await Assert.That(result.Issues.Select(i => i.Message)).IsEquivalentTo(["Failed."]);
    }

    // The assertion fails when the test is false, so an empty issue list means the test held.
    private static async Task AssertHolds(string let, string test, string attributes = "")
    {
        var schema = Wrap(
            let + "<pattern><rule context=\"a\"><assert test=\"" + test + "\">Missing.</assert></rule></pattern>",
            attributes
        );

        var result = Validate(Build(schema), "<a/>");

        await Assert.That(result.Issues.Select(i => i.Message)).IsEmpty();
    }

    [Test]
    public async Task LetContent_PrefixedElement_KeepsThePrefix() =>
        await AssertHolds(
            "<let name=\"v\"><p:item xmlns:p=\"urn:p\"/></let>",
            "name($v/*) = 'p:item' and namespace-uri($v/*) = 'urn:p'"
        );

    [Test]
    public async Task LetContent_PrefixedAttribute_KeepsThePrefix() =>
        await AssertHolds("<let name=\"v\"><item xmlns:q=\"urn:q\" q:k=\"1\"/></let>", "name($v/*/@*) = 'q:k'");

    [Test]
    public async Task LetContent_DeclarationOnAnAncestor_IsInScopeInTheContent() =>
        await AssertHolds("<let name=\"v\"><r:item/></let>", "name($v/*) = 'r:item'", " xmlns:r=\"urn:r\"");

    [Test]
    public async Task LetContent_DefaultNamespace_StaysTheDefaultNamespace() =>
        await AssertHolds(
            "<let name=\"v\"><item xmlns=\"urn:d\"><sub/></item></let>",
            "name($v/*) = 'item' and namespace-uri($v/*/*) = 'urn:d' and name($v/*/*) = 'sub'"
        );
}
