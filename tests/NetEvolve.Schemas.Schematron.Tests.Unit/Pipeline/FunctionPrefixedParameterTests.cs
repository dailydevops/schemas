namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>A parameter of <c>xsl:function</c> with a prefixed name is referenced by its expanded QName (#3132).</summary>
public class FunctionPrefixedParameterTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static string Principal(string parameters, string body, string test, string binding) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"g\" uri=\"urn:f\"/>"
                + $"<xsl:function name=\"f:x\">{parameters}<xsl:sequence select=\"{body}\"/></xsl:function>"
                + $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\" xmlns:g=\"urn:f\""
        );

    [Test]
    [Arguments("xslt2", "$f:a")]
    [Arguments("xslt3", "$f:a")]
    [Arguments("xslt3", "$g:a")]
    [Arguments("xslt4", "$f:a")]
    public async Task PrefixedParameter_IsReadByTheBody(string binding, string reference)
    {
        var result = Validate(Build(Principal("<xsl:param name=\"f:a\"/>", reference, "f:x(1) = 1", binding)), "<a/>");

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    [Test]
    public async Task PrefixedParameters_WithTheSameExpandedName_FailTheBuild()
    {
        var failure = BuildFailure(
            Principal("<xsl:param name=\"f:a\"/><xsl:param name=\"g:a\"/>", "1", "true()", "xslt3")
        );

        await Assert.That(failure.Issues.Any(issue => issue.Constraint == "XTSE0580")).IsTrue();
    }
}
