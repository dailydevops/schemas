namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>The <c>match</c> of an <c>xsl:key</c> uses <c>xpath-default-namespace</c> for unprefixed element names (#1917).</summary>
public class XpathDefaultNamespaceKeyTests
{
    private const string Schema =
        "<xsl:key xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" name=\"k\" match=\"item\" use=\"@id\" xpath-default-namespace=\"urn:x\"/>"
        + "<pattern><rule context=\"/*\"><assert test=\"exists(key('k', '1'))\">item 1 is missing</assert></rule></pattern>";

    [Test]
    public async Task KeyMatch_UnprefixedElementName_UsesTheXpathDefaultNamespace()
    {
        var validator = Build(Wrap(Schema, " queryBinding=\"xslt2\""));

        var result = Validate(validator, "<item xmlns=\"urn:x\" id=\"1\"/>");

        await Assert.That(result.Issues.Count).IsEqualTo(0);
    }
}
