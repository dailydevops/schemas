namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The <see langword="then"/> and <see langword="else"/> attributes of <c>xsl:if</c> under the <c>xslt4</c> binding (XSLT 4.0 draft, section
/// "Conditional processing", #2890, design #51). Under <c>xslt3</c> nothing changes.
/// </summary>
public class IfThenElseTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Namespaces = "xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"";

    private static string Schema(string binding, string body, string test = "f:pick(1) = 'a'") =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>"
                + "<xsl:function name=\"f:pick\" as=\"xs:string*\"><xsl:param name=\"n\"/>"
                + body
                + "</xsl:function>"
                + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} {Namespaces}"
        );

    private static bool IsValid(string binding, string body, string test = "f:pick(1) = 'a'") =>
        Validate(Build(Schema(binding, body, test)), "<doc/>").IsValid;

    [Test]
    public async Task Xslt4_IfWithThenAndElse_ReturnsTheValueOfTheChosenExpression()
    {
        await Assert.That(IsValid("xslt4", "<xsl:if test=\"$n = 1\" then=\"'a'\" else=\"'b'\"/>")).IsTrue();
        await Assert.That(IsValid("xslt4", "<xsl:if test=\"$n = 2\" then=\"'b'\" else=\"'a'\"/>")).IsTrue();
        await Assert.That(IsValid("xslt4", "<xsl:if test=\"$n = 2\" then=\"'a'\" else=\"'b'\"/>")).IsFalse();
    }

    [Test]
    public async Task Xslt4_IfWithThenOnly_ReturnsTheEmptySequenceWhenTheTestIsFalse()
    {
        await Assert.That(IsValid("xslt4", "<xsl:if test=\"$n = 1\" then=\"'a'\"/>")).IsTrue();
        await Assert.That(IsValid("xslt4", "<xsl:if test=\"$n = 2\" then=\"'a'\"/>", "empty(f:pick(1))")).IsTrue();
    }

    [Test]
    public async Task Xslt4_IfWithElseAndSequenceConstructor_RunsTheConstructorOrTheElse()
    {
        await Assert
            .That(IsValid("xslt4", "<xsl:if test=\"$n = 1\" else=\"'b'\"><xsl:sequence select=\"'a'\"/></xsl:if>"))
            .IsTrue();
        await Assert
            .That(IsValid("xslt4", "<xsl:if test=\"$n = 2\" else=\"'a'\"><xsl:sequence select=\"'b'\"/></xsl:if>"))
            .IsTrue();
    }

    [Test]
    public async Task Xslt4_IfWithoutElse_KeepsTheEmptySequenceResult()
    {
        await Assert
            .That(
                IsValid("xslt4", "<xsl:if test=\"$n = 2\"><xsl:sequence select=\"'a'\"/></xsl:if>", "empty(f:pick(1))")
            )
            .IsTrue();
    }

    [Test]
    public async Task Xslt4_IfWithThenAndSequenceConstructor_IsRejected()
    {
        var failure = BuildFailure(
            Schema("xslt4", "<xsl:if test=\"$n = 1\" then=\"'a'\"><xsl:sequence select=\"'a'\"/></xsl:if>")
        );

        await Assert.That(failure.Issues.Any(i => i.Constraint == "XTSE0010")).IsTrue();
        await Assert
            .That(failure.Issues.Any(i => i.Message.Contains("then", System.StringComparison.Ordinal)))
            .IsTrue();
    }

    [Test]
    public async Task Xslt4_IfWithInvalidThenExpression_IsRejected()
    {
        var failure = BuildFailure(Schema("xslt4", "<xsl:if test=\"$n = 1\" then=\"1 +\"/>"));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    [Arguments("then=\"'a'\"")]
    [Arguments("else=\"'a'\"")]
    public async Task Xslt3_IfWithThenOrElse_IsUnchanged_AndTheAttributeHasNoEffect(string attribute)
    {
        var validator = Build(Schema("xslt3", $"<xsl:if test=\"$n = 2\" {attribute}/>", "empty(f:pick(1))"));

        await Assert.That(Validate(validator, "<doc/>").IsValid).IsTrue();
    }
}
