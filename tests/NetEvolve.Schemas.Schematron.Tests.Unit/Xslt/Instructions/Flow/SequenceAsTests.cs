namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The <see langword="as"/> attribute of <c>xsl:sequence</c> under the <c>xslt4</c> binding (XSLT 4.0 draft, section "The xsl:sequence
/// Instruction", #2896, design #51): the result is converted to the type by the coercion rules of XPath 4.0. Under <c>xslt3</c> the
/// attribute has no effect.
/// </summary>
public class SequenceAsTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Namespaces = "xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"";

    private static string Schema(string binding, string sequence, string test) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>"
                + "<xsl:function name=\"f:run\" as=\"item()*\">"
                + sequence
                + "</xsl:function>"
                + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} {Namespaces}"
        );

    private static bool IsValid(string binding, string sequence, string test) =>
        Validate(Build(Schema(binding, sequence, test)), "<doc/>").IsValid;

    [Test]
    public async Task Xslt4_ValueThatMatchesTheType_IsReturned() =>
        await Assert
            .That(IsValid("xslt4", "<xsl:sequence select=\"(1, 2)\" as=\"xs:integer+\"/>", "count(f:run()) = 2"))
            .IsTrue();

    [Test]
    public async Task Xslt4_AtomicValueOfAPromotableType_IsConverted() =>
        await Assert
            .That(IsValid("xslt4", "<xsl:sequence select=\"1\" as=\"xs:double\"/>", "f:run() instance of xs:double"))
            .IsTrue();

    [Test]
    public async Task Xslt4_ArrayMembers_AreCoercedMemberByMember() =>
        await Assert
            .That(
                IsValid(
                    "xslt4",
                    "<xsl:sequence select=\"[1, 2]\" as=\"array(xs:double)\"/>",
                    "f:run()?1 instance of xs:double"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_WithoutAs_ReturnsTheValueUnchanged() =>
        await Assert.That(IsValid("xslt4", "<xsl:sequence select=\"1\"/>", "f:run() instance of xs:integer")).IsTrue();

    [Test]
    [Arguments("'a'", "xs:integer")]
    [Arguments("(1, 2)", "xs:integer")]
    [Arguments("()", "xs:integer")]
    [Arguments("1", "empty-sequence()")]
    public async Task Xslt4_ValueThatDoesNotMatchTheType_FailsTheRun(string select, string type)
    {
        var validator = Build(
            Schema("xslt4", $"<xsl:sequence select=\"{select}\" as=\"{type}\"/>", "exists(f:run()) or empty(f:run())")
        );

        var result = Validate(validator, "<doc/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Any(i => i.Constraint == "XPTY0004")).IsTrue();
    }

    [Test]
    public async Task Xslt4_AsThatIsNotASequenceType_IsRejectedAtBuild()
    {
        var failure = BuildFailure(Schema("xslt4", "<xsl:sequence select=\"1\" as=\"xs:\"/>", "true()"));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task Xslt3_As_HasNoEffect() =>
        await Assert
            .That(IsValid("xslt3", "<xsl:sequence select=\"'a'\" as=\"xs:integer\"/>", "f:run() = 'a'"))
            .IsTrue();
}
