namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The content of <c>xsl:message</c> that reaches nodes through templates (#1571): the message is built as a temporary tree, so a
/// template body that constructs elements is accepted, exactly like a literal result element in the message itself.
/// </summary>
public class MessageTemplateContentTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Ns = "<ns prefix=\"f\" uri=\"urn:f\"/>";

    private static ISchematronValidator Inline(string declarations) =>
        Build(
            Wrap(
                Ns
                    + declarations
                    + "<pattern id=\"p\"><rule context=\"a\"><assert test=\"f:run(.) = 1\">Failed.</assert></rule></pattern>",
                $" queryBinding=\"xslt2\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
            )
        );

    private static string Run(string message) =>
        $"<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:message>{message}</xsl:message><xsl:sequence select=\"1\"/></xsl:function>";

    [Test]
    public async Task Message_CallingANamedTemplateThatBuildsElements_IsAccepted()
    {
        var validator = Inline(
            "<xsl:template name=\"t\"><e>v</e></xsl:template>" + Run("<xsl:call-template name=\"t\"/>")
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Message_ApplyingATemplateThatBuildsElements_IsAccepted()
    {
        var validator = Inline(
            "<xsl:template match=\"a\"><e>v</e></xsl:template>" + Run("<xsl:apply-templates select=\"$n\"/>")
        );

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }
}
