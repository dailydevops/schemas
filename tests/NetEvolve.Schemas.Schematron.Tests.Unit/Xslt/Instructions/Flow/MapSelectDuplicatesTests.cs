namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System;
using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The <see langword="select"/> and <see langword="duplicates"/> attributes of <c>xsl:map</c> under the <c>xslt4</c> binding (XSLT 4.0
/// draft, sections "The xsl:map instruction" and "Handling of duplicate keys", #2895, design #51). Under <c>xslt3</c> nothing changes.
/// </summary>
public class MapSelectDuplicatesTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Namespaces =
        "xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\" xmlns:map=\"http://www.w3.org/2005/xpath-functions/map\"";
    private const string TwoEntries =
        "<xsl:map-entry key=\"'a'\" select=\"1\"/><xsl:map-entry key=\"'a'\" select=\"2\"/>";

    private static string Schema(string binding, string map, string test) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"map\" uri=\"http://www.w3.org/2005/xpath-functions/map\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>"
                + "<xsl:function name=\"f:m\">"
                + map
                + "</xsl:function>"
                + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} {Namespaces}"
        );

    private static bool IsValid(string binding, string map, string test) =>
        Validate(Build(Schema(binding, map, test)), "<doc/>").IsValid;

    [Test]
    public async Task Xslt4_MapWithSelect_ReturnsTheMergedMaps()
    {
        await Assert
            .That(IsValid("xslt4", "<xsl:map select=\"(map {'a': 1}, map {'b': 2})\"/>", "f:m()?a = 1 and f:m()?b = 2"))
            .IsTrue();
        await Assert
            .That(IsValid("xslt4", "<xsl:map select=\"(map {'a': 1}, map {'b': 2})\"/>", "map:size(f:m()) = 2"))
            .IsTrue();
    }

    [Test]
    public async Task Xslt4_MapWithSelectAndWhitespaceOrFallbackOnly_IsAccepted() =>
        await Assert
            .That(IsValid("xslt4", "<xsl:map select=\"map {'a': 1}\">  <xsl:fallback/>  </xsl:map>", "f:m()?a = 1"))
            .IsTrue();

    [Test]
    public async Task Xslt4_MapWithSelectAndSequenceConstructor_IsRejected()
    {
        var failure = BuildFailure(
            Schema(
                "xslt4",
                "<xsl:map select=\"map {'a': 1}\"><xsl:map-entry key=\"'b'\" select=\"2\"/></xsl:map>",
                "true()"
            )
        );

        await Assert.That(failure.Issues.Any(i => i.Constraint == "XTSE3185")).IsTrue();
        await Assert.That(failure.Issues.Any(i => i.Message.Contains("select", StringComparison.Ordinal))).IsTrue();
    }

    [Test]
    public async Task Xslt4_MapWithInvalidSelectExpression_IsRejected()
    {
        var failure = BuildFailure(Schema("xslt4", "<xsl:map select=\"1 +\"/>", "true()"));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task Xslt4_MapWithSelectOfNonMaps_FailsWithXtte3375()
    {
        var result = Validate(Build(Schema("xslt4", "<xsl:map select=\"1\"/>", "map:size(f:m()) = 0")), "<doc/>");

        await Assert.That(result.Issues.Any(i => i.Constraint == "XTTE3375")).IsTrue();
    }

    [Test]
    [Arguments("'use-first'", "f:m()?a = 1")]
    [Arguments("'use-last'", "f:m()?a = 2")]
    [Arguments("'use-any'", "f:m()?a = (1, 2)")]
    [Arguments("'combine'", "count(f:m()?a) = 2 and f:m()?a[1] = 1 and f:m()?a[2] = 2")]
    [Arguments("fn($a, $b) { $a + $b }", "f:m()?a = 3")]
    [Arguments("op('+')", "f:m()?a = 3")]
    public async Task Xslt4_MapWithDuplicates_AppliesTheStrategy(string duplicates, string test) =>
        await Assert
            .That(IsValid("xslt4", $"<xsl:map duplicates=\"{duplicates}\">{TwoEntries}</xsl:map>", test))
            .IsTrue();

    [Test]
    public async Task Xslt4_MapWithDuplicatesAndSelect_AppliesTheStrategy() =>
        await Assert
            .That(
                IsValid(
                    "xslt4",
                    "<xsl:map select=\"(map {'a': 1}, map {'a': 2})\" duplicates=\"'use-last'\"/>",
                    "f:m()?a = 2"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_MapWithDuplicatesReject_FailsOnADuplicateKey()
    {
        var result = Validate(
            Build(Schema("xslt4", $"<xsl:map duplicates=\"'reject'\">{TwoEntries}</xsl:map>", "map:size(f:m()) = 1")),
            "<doc/>"
        );

        await Assert.That(result.Issues.Any(i => i.Constraint == "FOJS0003")).IsTrue();
    }

    [Test]
    public async Task Xslt4_MapWithoutDuplicates_StillRaisesXtde3365()
    {
        var result = Validate(
            Build(Schema("xslt4", $"<xsl:map>{TwoEntries}</xsl:map>", "map:size(f:m()) = 1")),
            "<doc/>"
        );

        await Assert.That(result.Issues.Any(i => i.Constraint == "XTDE3365")).IsTrue();
    }

    [Test]
    public async Task Xslt4_MapWithUnknownDuplicatesKeyword_FailsAtRunTime()
    {
        var result = Validate(
            Build(Schema("xslt4", $"<xsl:map duplicates=\"'last'\">{TwoEntries}</xsl:map>", "map:size(f:m()) = 1")),
            "<doc/>"
        );

        await Assert.That(result.Issues.Any(i => i.Constraint == "FOJS0005")).IsTrue();
    }

    [Test]
    public async Task Xslt4_MapWithOnDuplicates_KeepsTheXslt3Name() =>
        await Assert
            .That(
                IsValid(
                    "xslt4",
                    $"<xsl:map on-duplicates=\"fn($a, $b) {{ $a + $b }}\">{TwoEntries}</xsl:map>",
                    "f:m()?a = 3"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_MapWithDuplicatesAndOnDuplicates_IsRejected()
    {
        var failure = BuildFailure(
            Schema(
                "xslt4",
                $"<xsl:map duplicates=\"'use-first'\" on-duplicates=\"fn($a, $b) {{ $a }}\">{TwoEntries}</xsl:map>",
                "true()"
            )
        );

        await Assert.That(failure.Issues.Any(i => i.Constraint == "XTSE0010")).IsTrue();
        await Assert.That(failure.Issues.Any(i => i.Message.Contains("duplicates", StringComparison.Ordinal))).IsTrue();
    }

    [Test]
    public async Task Xslt3_MapWithSelectAndDuplicates_IsUnchanged_AndTheAttributesHaveNoEffect() =>
        await Assert
            .That(
                IsValid(
                    "xslt3",
                    "<xsl:map select=\"1\" duplicates=\"'use-last'\"><xsl:map-entry key=\"'b'\" select=\"2\"/></xsl:map>",
                    "exists(f:m())"
                )
            )
            .IsTrue();
}
