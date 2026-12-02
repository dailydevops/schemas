namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Globalization;
using System.Linq;
using System.Text;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>Long chains and diamonds of <c>use-attribute-sets</c> expand in time and stack bounded by the declarations (#1942, #1943).</summary>
public class AttributeSetChainTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static string Principal(string declarations, string test) =>
        Wrap(
            declarations
                + "<pattern id=\"p\"><rule context=\"a\"><assert test=\""
                + test
                + "\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"xslt2\" schematronEdition=\"2025\" {Xsl}"
        );

    private static string Name(int index) => "s" + index.ToString(CultureInfo.InvariantCulture);

    private static string Set(string name, string attributes, string? use = null) =>
        $"<xsl:attribute-set name=\"{name}\""
        + (use is null ? string.Empty : $" use-attribute-sets=\"{use}\"")
        + $">{attributes}</xsl:attribute-set>";

    private static string Attr(string name, string value) => $"<xsl:attribute name=\"{name}\">{value}</xsl:attribute>";

    private static string UseElement(string sets) =>
        $"<xsl:variable name=\"t\"><xsl:element name=\"e\" namespace=\"\" use-attribute-sets=\"{sets}\"/></xsl:variable>";

    // s0 uses s1, s1 uses s2, and so on; the last set declares an attribute.
    private static string Chain(int length, string lastAttributes)
    {
        var builder = new StringBuilder();
        for (var i = 0; i < length - 1; i++)
        {
            _ = builder.Append(Set(Name(i), string.Empty, Name(i + 1)));
        }

        return builder.Append(Set(Name(length - 1), lastAttributes)).ToString();
    }

    // Every set uses the next one twice; set i declares the attribute x with its own index and the last set also declares "deep".
    private static string Diamonds(int length, string? lastUse = null)
    {
        var builder = new StringBuilder();
        for (var i = 0; i < length - 1; i++)
        {
            var next = Name(i + 1);
            _ = builder.Append(Set(Name(i), Attr("x", Name(i)), next + " " + next));
        }

        return builder
            .Append(Set(Name(length - 1), Attr("x", Name(length - 1)) + Attr("deep", "1"), lastUse))
            .ToString();
    }

    [Test]
    public async Task Chain_FarBeyondTheStack_ReportsTheDepthLimitInsteadOfOverflowing()
    {
        var failure = BuildFailure(Principal(Chain(19_999, string.Empty), "true()"));

        await Assert.That(failure.Issues.Any(issue => issue.Code == CoreDiagnosticCodes.DepthLimitExceeded)).IsTrue();
    }

    [Test]
    public async Task Chain_WithinTheDepthLimit_Builds()
    {
        var validator = Build(Principal(Chain(200, Attr("deep", "1")) + UseElement(Name(0)), "$t/e/@deep = '1'"));

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Diamonds_ManyLevels_BuildWithTheLastApplicationWinning()
    {
        var validator = Build(Principal(Diamonds(40) + UseElement(Name(0)), "$t/e/@x = 's0' and $t/e/@deep = '1'"));

        await Assert.That(Validate(validator, "<a/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Diamonds_ClosedToACycle_AreXtse0720WithoutExpandingEveryPath()
    {
        var failure = BuildFailure(Principal(Diamonds(40, Name(0)), "true()"));

        await Assert.That(failure.Issues.Any(issue => issue.Constraint == "XTSE0720")).IsTrue();
    }

    [Test]
    public async Task Diamonds_EndingInAnUnknownSet_AreXtse0710WithoutExpandingEveryPath()
    {
        var failure = BuildFailure(Principal(Diamonds(40, "missing"), "true()"));

        await Assert.That(failure.Issues.Any(issue => issue.Constraint == "XTSE0710")).IsTrue();
    }
}
