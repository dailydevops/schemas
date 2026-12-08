namespace NetEvolve.Schemas.Xml.Tests.Unit.Reader.Core;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>XML 1.1 section 2.11: NEL and LINE SEPARATOR are line ends in a 1.1 document and ordinary characters in a 1.0 one.</summary>
public class Xml11LineEndTests
{
    private const string Prolog = "<?xml version=\"1.1\"?>";
    private const string Prolog10 = "<?xml version=\"1.0\"?>";

    public static IEnumerable<Func<string>> LineEnds() =>
        [() => "\r\n", () => "\r\u0085", () => "\u0085", () => "\u2028", () => "\r", () => "\n"];

    // The whole input and every cut give the events, code, and positions of the unsplit input.
    private static async Task AssertInvariant(string xml, string expectedEvents)
    {
        var whole = ReaderHarness.Run(xml, allowXml11: true);
        await Assert.That(whole.Code).IsNull();
        await Assert.That(whole.Events).Contains(expectedEvents);

        for (var split = 1; split < xml.Length; split++)
        {
            await AssertSame(whole, ReaderHarness.Run(xml, split: split, allowXml11: true));
        }

        for (var size = 1; size <= 3; size++)
        {
            await AssertSame(whole, ReaderHarness.Run(xml, chunkSize: size, allowXml11: true));
        }
    }

    private static async Task AssertSame(ReaderRun expected, ReaderRun actual)
    {
        await Assert.That(actual.Events).IsEqualTo(expected.Events);
        await Assert.That(actual.Positions).IsEqualTo(expected.Positions);
        await Assert.That(actual.Code).IsEqualTo(expected.Code);
        await Assert.That(actual.ErrorPosition).IsEqualTo(expected.ErrorPosition);
    }

    [Test]
    [MethodDataSource(nameof(LineEnds))]
    public async Task Text_LineEnd_IsReportedAsLineFeed(string lineEnd) =>
        await AssertInvariant($"{Prolog}<a>x{lineEnd}y</a>", "T'x\ny'");

    [Test]
    [MethodDataSource(nameof(LineEnds))]
    public async Task CData_LineEnd_IsReportedAsLineFeed(string lineEnd) =>
        await AssertInvariant($"{Prolog}<a><![CDATA[x{lineEnd}y]]></a>", "CD'x\ny'");

    [Test]
    [MethodDataSource(nameof(LineEnds))]
    public async Task Comment_LineEnd_IsReportedAsLineFeed(string lineEnd) =>
        await AssertInvariant($"{Prolog}<a><!--x{lineEnd}y--></a>", "C'x\ny'");

    [Test]
    [MethodDataSource(nameof(LineEnds))]
    public async Task ProcessingInstruction_LineEnd_IsReportedAsLineFeed(string lineEnd) =>
        await AssertInvariant($"{Prolog}<a><?p x{lineEnd}y?></a>", ",x\ny)");

    [Test]
    [MethodDataSource(nameof(LineEnds))]
    public async Task ProcessingInstruction_LineEndAfterTheTarget_SeparatesTheData(string lineEnd) =>
        await AssertInvariant($"{Prolog}<a><?p{lineEnd}d?></a>", ",d)");

    [Test]
    [MethodDataSource(nameof(LineEnds))]
    public async Task AttributeValue_LineEnd_BecomesOneSpace(string lineEnd) =>
        await AssertInvariant($"{Prolog}<a b=\"x{lineEnd}y\" c='{lineEnd}'/>", "@b=x y|@c= ");

    [Test]
    [MethodDataSource(nameof(LineEnds))]
    public async Task Markup_LineEndAsWhiteSpace_EqualsASpace(string lineEnd)
    {
        var spaced = ReaderHarness.Run($"{Prolog}<a b=\"1\" c = \"2\" ></a >", allowXml11: true);
        var xml = $"{Prolog}<a{lineEnd}b=\"1\"{lineEnd}c{lineEnd}={lineEnd}\"2\"{lineEnd}></a{lineEnd}>";

        await Assert.That(spaced.Code).IsNull();
        await AssertInvariant(xml, spaced.Events.Replace("SD(1.1)", string.Empty, StringComparison.Ordinal));
    }

    [Test]
    public async Task CharacterReferences_AreNotLineEnds() =>
        await AssertInvariant(
            $"{Prolog}<a b=\"&#x85;&#x2028;&#xD;\">&#x85;&#x2028;&#xD;</a>",
            "@b=\u0085\u2028\r|>|T'\u0085\u2028\r'"
        );

    [Test]
    [MethodDataSource(nameof(LineEnds))]
    public async Task ElementAfterALineEnd_IsInvariantUnderChunking(string lineEnd) =>
        await AssertInvariant($"{Prolog}<a>{lineEnd}<b/>{lineEnd}</a>", "<a");

    [Test]
    [MethodDataSource(nameof(LineEnds))]
    public async Task Error_AfterALineEnd_IsReportedOnTheNextLine(string lineEnd)
    {
        var xml = $"{Prolog}<a>x{lineEnd}]]></a>";
        var whole = ReaderHarness.Run(xml, allowXml11: true);

        await Assert.That(whole.Code).IsSameReferenceAs(XmlErrorCodes.XML0004);
        await Assert.That(whole.ErrorPosition!.Value.Line).IsEqualTo(2);
        await Assert.That(whole.ErrorPosition!.Value.Column).IsEqualTo(1);
        for (var split = 1; split < xml.Length; split++)
        {
            await AssertSame(whole, ReaderHarness.Run(xml, split: split, allowXml11: true));
        }
    }

    [Test]
    [MethodDataSource(nameof(LineEnds))]
    public async Task Error_AfterALineEndInsideAStartTag_IsReportedOnTheNextLine(string lineEnd)
    {
        var xml = $"{Prolog}<a{lineEnd} b=1/>";
        var whole = ReaderHarness.Run(xml, allowXml11: true);

        await Assert.That(whole.Code).IsNotNull();
        await Assert.That(whole.ErrorPosition!.Value.Line).IsEqualTo(2);
        for (var split = 1; split < xml.Length; split++)
        {
            await AssertSame(whole, ReaderHarness.Run(xml, split: split, allowXml11: true));
        }
    }

    [Test]
    [Arguments("a\r", "T'a\n'")]
    [Arguments("a\r\u0085b", "T'a\nb'")]
    public async Task TrailingCarriageReturnOfNonFinalInput_IsHeldBackUntilTheNextCharacterIsKnown(
        string text,
        string expected
    )
    {
        var xml = $"{Prolog}<a>{text}</a>";
        var cut = xml.IndexOf('\r', StringComparison.Ordinal) + 1;
        var run = ReaderHarness.Run(xml, split: cut, allowXml11: true);

        await Assert.That(run.Events).Contains(expected);
        await Assert.That(run.Positions).IsEqualTo(ReaderHarness.Run(xml, allowXml11: true).Positions);
    }

    [Test]
    public async Task Version10Document_KeepsNextLineAndLineSeparatorAsCharacters()
    {
        var xml = $"{Prolog10}<a b=\"p\u0085q\u2028r\">x\u0085y\u2028z<![CDATA[\u0085\u2028]]><!--\u0085--></a>";
        var run = ReaderHarness.Run(xml, allowXml11: true);

        await Assert.That(run.Code).IsNull();
        await Assert.That(run.Events).Contains("@b=p\u0085q\u2028r");
        await Assert.That(run.Events).Contains("T'x\u0085y\u2028z'");
        await Assert.That(run.Events).Contains("CD'\u0085\u2028'");
        await Assert.That(run.Events).Contains("C'\u0085'");
        await Assert.That(ReaderHarness.Run("<a>x\u0085y</a>", allowXml11: true).Events).Contains("T'x\u0085y'");

        var error = ReaderHarness.Run($"{Prolog10}<a>x\u0085]]></a>", allowXml11: true);
        await Assert.That(error.ErrorPosition!.Value.Line).IsEqualTo(1);
    }

    [Test]
    public async Task ReplacementText_KeepsItsCarriageReturnsUnpaired()
    {
        var stack = new FakeEntityInputStack(replacement: "x\ry\n");
        var run = ReaderHarness.Run($"{Prolog}<a>&e;</a>", stack: stack, allowXml11: true);

        await Assert.That(run.Code).IsNull();
        await Assert.That(run.Events).Contains("T'x\ry\n'");
    }
}
