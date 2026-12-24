namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The <c>compiled-regex</c> attribute of <c>xsl:analyze-string</c> and the <see langword="select"/> attribute of
/// <c>xsl:matching-substring</c> and <c>xsl:non-matching-substring</c> under <c>xslt4</c> (#2894): the regex comes from the record of
/// <c>fn:regex</c>, and each substring child may take a <see langword="select"/> instead of content. Under <c>xslt3</c> nothing changes.
/// </summary>
public class CompiledRegexTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static string Schema(string binding, string function, string assertion) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/>"
                + $"<xsl:function name=\"f:run\"><xsl:param name=\"n\"/>{function}</xsl:function>"
                + $"<pattern><rule context=\"a\"><assert test=\"{assertion}\">Got: <value-of select=\"string-join((for $i in f:run(.) return string($i)), '')\"/></assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
        );

    private static async Task Check(string function, string xml, string expected, string binding = "xslt4")
    {
        var result = Validate(
            Build(Schema(binding, function, $"string-join((for $i in f:run(.) return string($i)), '') = '{expected}'")),
            xml
        );

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    [Test]
    public async Task CompiledRegex_DividesTheInputLikeRegexAndFlags() =>
        await Check(
            "<xsl:analyze-string select=\"'a1b22c'\" compiled-regex=\"regex('[0-9]+')\">"
                + "<xsl:matching-substring><xsl:sequence select=\"'[' || . || ']'\"/></xsl:matching-substring>"
                + "<xsl:non-matching-substring><xsl:sequence select=\"upper-case(.)\"/></xsl:non-matching-substring>"
                + "</xsl:analyze-string>",
            "<a/>",
            "A[1]B[22]C"
        );

    [Test]
    public async Task CompiledRegex_CarriesTheFlagsOfTheRecord() =>
        await Check(
            "<xsl:analyze-string select=\"'xAxa'\" compiled-regex=\"regex('a', 'i')\">"
                + "<xsl:matching-substring><xsl:sequence select=\"'#'\"/></xsl:matching-substring>"
                + "<xsl:non-matching-substring><xsl:sequence select=\".\"/></xsl:non-matching-substring>"
                + "</xsl:analyze-string>",
            "<a/>",
            "x#x#"
        );

    [Test]
    public async Task CompiledRegex_BindsTheGroupsOfTheMatch() =>
        await Check(
            "<xsl:analyze-string select=\"'k=v'\" compiled-regex=\"regex('(\\w)=(\\w)')\">"
                + "<xsl:matching-substring><xsl:sequence select=\"regex-group(2) || regex-group(1)\"/></xsl:matching-substring>"
                + "</xsl:analyze-string>",
            "<a/>",
            "vk"
        );

    [Test]
    public async Task CompiledRegex_IsEvaluatedWithTheFocusOfTheInstruction() =>
        await Check(
            "<xsl:for-each select=\"$n\"><xsl:analyze-string select=\"'ab'\" compiled-regex=\"regex(@p)\">"
                + "<xsl:matching-substring><xsl:sequence select=\"'(' || . || ')'\"/></xsl:matching-substring>"
                + "<xsl:non-matching-substring><xsl:sequence select=\".\"/></xsl:non-matching-substring>"
                + "</xsl:analyze-string></xsl:for-each>",
            "<a p=\"b\"/>",
            "a(b)"
        );

    [Test]
    [Arguments("regex=\"a\"")]
    [Arguments("flags=\"i\"")]
    public async Task CompiledRegex_WithRegexOrFlags_IsRejectedAtCompileTime(string other)
    {
        var failure = BuildFailure(
            Schema(
                "xslt4",
                $"<xsl:analyze-string select=\"'a'\" compiled-regex=\"regex('a')\" {other}><xsl:matching-substring/></xsl:analyze-string>",
                "true()"
            )
        );

        await Assert
            .That(failure.Issues.Any(i => i.Message.Contains("compiled-regex", System.StringComparison.Ordinal)))
            .IsTrue();
    }

    [Test]
    public async Task CompiledRegex_WithoutRegex_IsNotMissingTheRegexAttribute()
    {
        var result = Validate(
            Build(
                Schema(
                    "xslt4",
                    "<xsl:analyze-string select=\"'a'\" compiled-regex=\"regex('a')\"><xsl:matching-substring><xsl:sequence select=\".\"/></xsl:matching-substring></xsl:analyze-string>",
                    "count(f:run(.)) = 1"
                )
            ),
            "<a/>"
        );

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    [Arguments("1")]
    [Arguments("map{'pattern': 1}")]
    [Arguments("map{'other': 'a'}")]
    [Arguments("()")]
    public async Task CompiledRegex_NotARegexRecord_ReportsAProblemWhenItRuns(string value)
    {
        var result = Validate(
            Build(
                Schema(
                    "xslt4",
                    $"<xsl:analyze-string select=\"'a'\" compiled-regex=\"{value}\"><xsl:matching-substring><xsl:sequence select=\".\"/></xsl:matching-substring></xsl:analyze-string>",
                    "count(f:run(.)) = 0"
                )
            ),
            "<a/>"
        );

        await Assert.That(result.IsValid).IsFalse();
        await Assert
            .That(result.Issues.Any(i => i.Message.Contains("Got:", System.StringComparison.Ordinal)))
            .IsFalse();
    }

    [Test]
    public async Task CompiledRegex_ThatMatchesTheEmptyString_StillFailsWithXtde1150()
    {
        var result = Validate(
            Build(
                Schema(
                    "xslt4",
                    "<xsl:analyze-string select=\"'a'\" compiled-regex=\"regex('x*')\"><xsl:matching-substring/></xsl:analyze-string>",
                    "count(f:run(.)) = 0"
                )
            ),
            "<a/>"
        );

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task MatchingSubstring_Select_ReplacesTheContent() =>
        await Check(
            "<xsl:analyze-string select=\"'a1b2'\" regex=\"[0-9]\">"
                + "<xsl:matching-substring select=\"number(.) * 10\"/>"
                + "<xsl:non-matching-substring select=\"upper-case(.)\"/>"
                + "</xsl:analyze-string>",
            "<a/>",
            "A10B20"
        );

    [Test]
    public async Task MatchingSubstring_Select_SeesTheGroupsAndThePosition() =>
        await Check(
            "<xsl:analyze-string select=\"'k=v;'\" regex=\"(\\w)=(\\w)\">"
                + "<xsl:matching-substring select=\"regex-group(2), position(), last()\"/>"
                + "</xsl:analyze-string>",
            "<a/>",
            "v12"
        );

    [Test]
    [Arguments("matching-substring")]
    [Arguments("non-matching-substring")]
    public async Task Substring_SelectWithContent_IsRejectedAtCompileTime(string name)
    {
        var failure = BuildFailure(
            Schema(
                "xslt4",
                $"<xsl:analyze-string select=\"'a'\" regex=\"a\"><xsl:{name} select=\"1\">x</xsl:{name}></xsl:analyze-string>",
                "true()"
            )
        );

        await Assert
            .That(failure.Issues.Any(i => i.Message.Contains("select", System.StringComparison.Ordinal)))
            .IsTrue();
    }

    [Test]
    public async Task Xslt3_CompiledRegexAndSelect_AreStillIgnored()
    {
        var result = Validate(
            Build(
                Schema(
                    "xslt3",
                    "<xsl:analyze-string select=\"'a'\" regex=\"a\" compiled-regex=\"()\"><xsl:matching-substring select=\"1\">m</xsl:matching-substring></xsl:analyze-string>",
                    "string-join((for $i in f:run(.) return string($i)), '') = 'm'"
                )
            ),
            "<a/>"
        );

        await Assert.That(result.IsValid).IsTrue();
    }
}
