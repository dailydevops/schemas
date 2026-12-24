namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// A JNode (item model of #3011, slice 1) under <c>xslt4</c>: it passes through <c>xsl:sequence</c> and a variable, and every place that
/// needs an atomic value or a node of an XML tree raises a defined error until the consumers of slice 6 exist.
/// </summary>
public class JNodeItemTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static ValidationResult Run(string declaration, string test)
    {
        var validator = Build(
            Wrap(
                declaration
                    + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
                $" queryBinding=\"xslt4\" schematronEdition=\"2025\" {Xsl}"
            )
        );

        return Validate(validator, "<doc/>");
    }

    [Test]
    public async Task Sequence_PassesAJNodeThrough()
    {
        var result = Run(
            "<xsl:variable name=\"v\" as=\"item()*\"><xsl:sequence select=\"jtree(1)\"/></xsl:variable>",
            "count($v) = 1 and jvalue($v) = 1"
        );

        await Assert.That(result.IsValid).IsTrue().Because(Describe(result));
    }

    [Test]
    [Arguments("<xsl:variable name=\"v\" as=\"item()*\"><xsl:value-of select=\"jtree(1)\"/></xsl:variable>", "NES3301")]
    [Arguments(
        "<xsl:variable name=\"v\" as=\"item()*\"><e xmlns=\"\"><xsl:sequence select=\"jtree(1)\"/></e></xsl:variable>",
        "NES3301"
    )]
    [Arguments(
        "<xsl:variable name=\"v\" as=\"item()*\"><e xmlns=\"\"><xsl:copy-of select=\"jtree(1)\"/></e></xsl:variable>",
        "NES3301"
    )]
    [Arguments(
        "<xsl:variable name=\"v\" as=\"item()*\"><xsl:map><xsl:map-entry key=\"jtree(1)\" select=\"1\"/></xsl:map></xsl:variable>",
        "XPTY0004"
    )]
    public async Task ATextOrATreeOrAMapKey_RaisesADefinedError(string declaration, string code)
    {
        var result = Run(declaration, "exists($v)");

        await Assert.That(result.IsValid).IsFalse();
        await Assert
            .That(result.Issues.Any(issue => issue.Constraint == code || issue.Code.ToString() == code))
            .IsTrue()
            .Because(Describe(result));
    }

    [Test]
    public async Task CopyOf_OfAJNodeAtTheTopLevel_KeepsTheItem()
    {
        var result = Run(
            "<xsl:variable name=\"v\" as=\"item()*\"><xsl:copy-of select=\"jtree(1)\"/></xsl:variable>",
            "count($v) = 1 and jvalue($v) = 1"
        );

        await Assert.That(result.IsValid).IsTrue().Because(Describe(result));
    }
}
