namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:text</c> with a <see langword="select"/> attribute or a sequence constructor, and the <see langword="cdata"/> attribute of <c>xsl:text</c> and
/// <c>xsl:value-of</c>, under <c>xslt4</c> (#2892, XSLT 4.0 draft section "The xsl:text and xsl:value-of instructions"). Under
/// <c>xslt3</c> nothing changes.
/// </summary>
public class TextInstructionTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static string Schema(string binding, string function, string assertion) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/>"
                + $"<xsl:function name=\"f:run\"><xsl:param name=\"n\"/>{function}</xsl:function>"
                + $"<pattern><rule context=\"a\"><assert test=\"{assertion}\">Got: <value-of select=\"string-join((for $i in f:run(.) return string($i)), '|')\"/></assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
        );

    // The items of the result are joined with a bar, so that the number of text nodes shows.
    private static async Task Check(string function, string expected, string xml = "<a/>", string binding = "xslt4")
    {
        var result = Validate(
            Build(
                Schema(binding, function, $"string-join((for $i in f:run(.) return string($i)), '|') = '{expected}'")
            ),
            xml
        );

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    [Test]
    public async Task Text_Select_ConstructsOneTextNodeWithTheDefaultSeparatorOfASpace() =>
        await Check("<xsl:text select=\"1 to 3\"/>", "1 2 3");

    [Test]
    public async Task Text_SelectAndSeparator_JoinsTheItemsWithTheSeparator() =>
        await Check("<xsl:text select=\"1 to 4\" separator=\"|\"/>", "1|2|3|4");

    [Test]
    public async Task Text_Select_UsesTheFocusAndAnAttributeValueTemplateSeparator() =>
        await Check(
            "<xsl:text select=\"$n/b/@k\" separator=\"{$n/@sep}\"/>",
            "x;y",
            "<a sep=\";\"><b k=\"x\"/><b k=\"y\"/></a>"
        );

    [Test]
    public async Task Text_EmptySelect_ConstructsAZeroLengthTextNode() =>
        await Check("<xsl:text select=\"()\"/>", string.Empty);

    [Test]
    public async Task Text_SequenceConstructor_JoinsTheItemsWithNoSeparatorByDefault() =>
        await Check("<xsl:text><xsl:sequence select=\"1 to 3\"/></xsl:text>", "123");

    [Test]
    public async Task Text_SequenceConstructorAndSeparator_JoinsTheItemsWithTheSeparator() =>
        await Check("<xsl:text separator=\"-\"><xsl:sequence select=\"1 to 3\"/></xsl:text>", "1-2-3");

    [Test]
    public async Task Text_SequenceConstructor_ConstructsASingleTextNode() =>
        await Check("<xsl:text>(<xsl:value-of select=\"1\"/>)</xsl:text>", "(1)");

    [Test]
    public async Task Text_WhiteSpaceBesideAnElement_IsPreserved() =>
        await Check("<xsl:text>  <xsl:sequence select=\"'x'\"/>  </xsl:text>", "  x  ");

    [Test]
    public async Task Text_PlainContent_IsTakenAsWrittenIncludingWhiteSpace() =>
        await Check("<xsl:text>  a  </xsl:text>", "  a  ");

    [Test]
    public async Task Text_Empty_ConstructsAZeroLengthTextNode() => await Check("<xsl:text/>", string.Empty);

    [Test]
    public async Task Text_Select_ResultIsATextNode() =>
        await Check(
            "<xsl:variable name=\"t\" as=\"text()\"><xsl:text select=\"'a'\"/></xsl:variable><xsl:sequence select=\"string($t)\"/>",
            "a"
        );

    [Test]
    [Arguments("<xsl:text select=\"'a'\">b</xsl:text>")]
    [Arguments("<xsl:text select=\"'a'\"> </xsl:text>")]
    [Arguments("<xsl:text select=\"'a'\"><xsl:sequence select=\"1\"/></xsl:text>")]
    public async Task Text_SelectAndContent_IsRejectedWithXtse0870(string function)
    {
        var failure = Capture(() => _ = Builder(Schema("xslt4", function, "true()")).Build());

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
        await Assert.That(failure.Issues.Any(i => i.Constraint == "XTSE0870")).IsTrue();
    }

    [Test]
    public async Task Text_SelectWithACommentChild_IsNotAContentConflict() =>
        await Check("<xsl:text select=\"1 to 2\"><!-- note --></xsl:text>", "1 2");

    [Test]
    public async Task Text_WhiteSpaceOnly_IsPreservedUnderBothBindings()
    {
        await Check("<xsl:text>  </xsl:text>", "  ");
        await Check("<xsl:text>  </xsl:text>", "  ", binding: "xslt3");
    }

    [Test]
    public async Task ValueOf_NeitherSelectNorContent_ConstructsAZeroLengthTextNodeUnderXslt4() =>
        await Check("<xsl:value-of/>", string.Empty);

    [Test]
    public async Task ValueOf_NeitherSelectNorContent_IsStillRejectedUnderXslt3()
    {
        var failure = Capture(() => _ = Builder(Schema("xslt3", "<xsl:value-of/>", "true()")).Build());

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task Cdata_TemplateWithAnInvalidEffectiveValue_ReportsAProblemWhenItRuns()
    {
        var result = Validate(
            Build(Schema("xslt4", "<xsl:text cdata=\"{'maybe'}\">a</xsl:text>", "count(f:run(.)) = 0")),
            "<a/>"
        );

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Any(i => i.Message.Contains("Got:", StringComparison.Ordinal))).IsFalse();
    }

    [Test]
    [Arguments("<xsl:text cdata=\"yes\">a</xsl:text>", "a")]
    [Arguments("<xsl:text cdata=\"no\">a</xsl:text>", "a")]
    [Arguments("<xsl:text cdata=\"true\" select=\"'a'\"/>", "a")]
    [Arguments("<xsl:text cdata=\"1\">a</xsl:text>", "a")]
    [Arguments("<xsl:text cdata=\"{true()}\">a</xsl:text>", "a")]
    [Arguments("<xsl:value-of select=\"'a'\" cdata=\"yes\"/>", "a")]
    [Arguments("<xsl:value-of cdata=\"false\">a</xsl:value-of>", "a")]
    public async Task Cdata_IsAcceptedAndDoesNotChangeTheResult(string function, string expected) =>
        await Check(function, expected);

    [Test]
    [Arguments("<xsl:text cdata=\"maybe\">a</xsl:text>")]
    [Arguments("<xsl:value-of select=\"'a'\" cdata=\"maybe\"/>")]
    public async Task Cdata_InvalidValue_IsRejected(string function)
    {
        var failure = Capture(() => _ = Builder(Schema("xslt4", function, "true()")).Build());

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
        await Assert.That(failure.Issues.Any(i => i.Message.Contains("cdata", StringComparison.Ordinal))).IsTrue();
    }

    [Test]
    public async Task Text_SelectUnderXslt3_IsIgnoredAsBefore() =>
        await Check("<xsl:text select=\"1 to 3\"/>", string.Empty, binding: "xslt3");

    [Test]
    public async Task Text_CdataUnderXslt3_IsIgnoredAsBefore() =>
        await Check("<xsl:text cdata=\"maybe\">a</xsl:text>", "a", binding: "xslt3");

    [Test]
    public async Task Text_ElementContentUnderXslt3_IsStillRejected()
    {
        var failure = Capture(() =>
            _ = Builder(Schema("xslt3", "<xsl:text><xsl:sequence select=\"1\"/></xsl:text>", "true()")).Build()
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }
}
