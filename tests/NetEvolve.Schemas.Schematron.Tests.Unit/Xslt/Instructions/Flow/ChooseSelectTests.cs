namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The <see langword="select"/> attribute of <c>xsl:when</c> and <c>xsl:otherwise</c> under the <c>xslt4</c> binding (XSLT 4.0 draft, section
/// "Conditional processing", #3076). Under <c>xslt3</c> nothing changes.
/// </summary>
public class ChooseSelectTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Namespaces = "xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"";

    private static string Schema(string binding, string branches, string test = "f:pick(1) = 'a'") =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>"
                + "<xsl:function name=\"f:pick\" as=\"xs:string*\"><xsl:param name=\"n\"/><xsl:choose>"
                + branches
                + "</xsl:choose></xsl:function>"
                + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} {Namespaces}"
        );

    private static bool IsValid(string binding, string branches, string test = "f:pick(1) = 'a'") =>
        Validate(Build(Schema(binding, branches, test)), "<doc/>").IsValid;

    [Test]
    public async Task Xslt4_WhenWithSelect_ReturnsTheValueOfTheExpression()
    {
        await Assert.That(IsValid("xslt4", "<xsl:when test=\"$n = 1\" select=\"'a'\"/>")).IsTrue();
        await Assert.That(IsValid("xslt4", "<xsl:when test=\"$n = 1\" select=\"'b'\"/>")).IsFalse();
        await Assert.That(IsValid("xslt4", "<xsl:when test=\"$n = 2\" select=\"'a'\"/>", "empty(f:pick(1))")).IsTrue();
    }

    [Test]
    public async Task Xslt4_OtherwiseWithSelect_ReturnsTheValueOfTheExpression()
    {
        const string When = "<xsl:when test=\"$n = 2\" select=\"'b'\"/>";

        await Assert.That(IsValid("xslt4", When + "<xsl:otherwise select=\"'a'\"/>")).IsTrue();
        await Assert.That(IsValid("xslt4", When + "<xsl:otherwise select=\"'b'\"/>")).IsFalse();
    }

    [Test]
    [Arguments("<xsl:when test=\"true()\" select=\"'a'\"><xsl:sequence select=\"'a'\"/></xsl:when>", "xsl:when")]
    [Arguments(
        "<xsl:when test=\"false()\"/><xsl:otherwise select=\"'a'\"><xsl:sequence select=\"'a'\"/></xsl:otherwise>",
        "xsl:otherwise"
    )]
    public async Task Xslt4_SelectAndSequenceConstructor_IsRejected(string branches, string element)
    {
        var failure = BuildFailure(Schema("xslt4", branches));

        await Assert.That(failure.Issues.Any(i => i.Constraint == "XTSE3185")).IsTrue();
        await Assert
            .That(failure.Issues.Any(i => i.Message.Contains(element, System.StringComparison.Ordinal)))
            .IsTrue();
    }

    [Test]
    public async Task Xslt3_Select_IsUnchanged_AndTheAttributeHasNoEffect() =>
        await Assert
            .That(IsValid("xslt3", "<xsl:when test=\"false()\"/><xsl:otherwise select=\"'a'\"/>", "empty(f:pick(1))"))
            .IsTrue();
}
