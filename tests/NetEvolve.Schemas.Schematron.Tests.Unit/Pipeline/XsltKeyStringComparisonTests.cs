namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>Under the XSLT 1.0 bindings the values of a key and the argument of <c>key()</c> compare as strings (XSLT 1.0 section 12.2, #1920).</summary>
public class XsltKeyStringComparisonTests
{
    private const string Instance = "<r><item n=\"1\"/><item n=\"2\"/></r>";

    private static string Schema(string binding) =>
        Wrap(
            "<xsl:key xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" name=\"k\" match=\"item\" use=\"@n\"/>"
                + "<pattern><rule context=\"item\"><assert test=\"key('k', count(preceding-sibling::item) + 1)\">no item with this number</assert></rule></pattern>",
            $" queryBinding=\"{binding}\""
        );

    [Test]
    [Arguments("xslt")]
    [Arguments("xslt1")]
    public async Task Key_NumberArgumentAgainstAStringValue_ComparesAsStrings(string binding)
    {
        var result = Validate(Build(Schema(binding)), Instance);

        await Assert.That(result.Issues.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Key_NumberArgumentAgainstAStringValue_NeverEqualUnderXslt2()
    {
        var result = Validate(Build(Schema("xslt2")), Instance);

        await Assert.That(result.Issues.Count).IsEqualTo(2);
    }
}
