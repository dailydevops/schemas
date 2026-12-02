namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>The public switch <c>EnableXsltAssertions</c> (#27) on the real engines: off by default, and a failing assertion reports when on.</summary>
public class XsltAssertionsTests
{
    private const string Attributes =
        " queryBinding=\"xslt2\" schematronEdition=\"2025\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:f=\"urn:f\"";

    private const string Ns = "<ns prefix=\"f\" uri=\"urn:f\"/>";

    private static string Source(string assertion) =>
        Wrap(
            Ns
                + $"<xsl:function name=\"f:check\"><xsl:param name=\"n\"/>{assertion}<xsl:sequence select=\"true()\"/></xsl:function>"
                + "<pattern id=\"p\"><rule context=\"a\"><assert test=\"f:check(.)\">Failed.</assert></rule></pattern>",
            Attributes
        );

    private const string Plain =
        "<xsl:assert test=\"number($n) &lt; 10\">Too big: <xsl:value-of select=\"$n\"/></xsl:assert>";

    [Test]
    public async Task Default_IsOff()
    {
        var builder = Builder(Source(Plain));

        await Assert.That(builder.EnableXsltAssertions).IsFalse();
        await Assert.That(builder.WithXsltAssertions(true).EnableXsltAssertions).IsTrue();
    }

    [Test]
    public async Task Disabled_FalseAssertion_HasNoEffect()
    {
        var validator = Builder(Source(Plain)).BuildNow();

        await Assert.That(Validate(validator, "<a>50</a>").IsValid).IsTrue();
    }

    [Test]
    public async Task Enabled_PassingAssertion_HasNoEffect()
    {
        var validator = Builder(Source(Plain)).WithXsltAssertions(true).BuildNow();

        await Assert.That(Validate(validator, "<a>5</a>").IsValid).IsTrue();
    }

    [Test]
    [Arguments(null, "XTMM9001")]
    [Arguments("app:bad", "app:bad")]
    public async Task Enabled_FailingAssertion_Reports(string? errorCode, string expected)
    {
        var assertion = errorCode is null
            ? Plain
            : Plain.Replace("test=", $"error-code=\"{errorCode}\" test=", System.StringComparison.Ordinal);
        var validator = Builder(Source(assertion)).WithXsltAssertions(true).BuildNow();

        var result = Validate(validator, "<a>50</a>");

        await Assert.That(result.IsValid).IsFalse();
        var issue = result.Issues.First(i => i.Constraint == expected);
        await Assert.That(issue.Message).Contains("Too big: 50");
    }
}
