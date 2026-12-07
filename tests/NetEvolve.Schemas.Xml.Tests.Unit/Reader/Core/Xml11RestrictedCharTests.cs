namespace NetEvolve.Schemas.Xml.Tests.Unit.Reader.Core;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;

/// <summary>XML 1.1 sections 2.2 and 4.1: restricted characters are errors literally and legal as character references.</summary>
public class Xml11RestrictedCharTests
{
    private const string Prolog = "<?xml version=\"1.1\"?>";
    private const string Prolog10 = "<?xml version=\"1.0\"?>";

    // Both ends of every restricted range: #x1-#x8, #xB-#xC, #xE-#x1F, #x7F-#x84, #x86-#x9F.
    private static readonly int[] Restricted = [0x1, 0x8, 0xB, 0xC, 0xE, 0x1F, 0x7F, 0x84, 0x86, 0x9F];

    // Characters next to the ranges that stay legal literally: tab, LF, #x20, NEL (a line end), and #xA0.
    private static readonly int[] Legal = [0x9, 0xA, 0x20, 0x85, 0xA0];

    private static readonly string[] LiteralTemplates =
    [
        "<a>x{0}y</a>",
        "<a b=\"x{0}y\"/>",
        "<a b='x{0}y'/>",
        "<a><!--x{0}y--></a>",
        "<a><![CDATA[x{0}y]]></a>",
        "<a><?p x{0}y?></a>",
        "<!DOCTYPE a [<!ENTITY e \"x{0}y\">]><a/>",
        "<!DOCTYPE a [<!-- x{0}y -->]><a/>",
    ];

    private static readonly string[] ReferenceTemplates =
    [
        "<a>x{0}y</a>",
        "<a b=\"x{0}y\"/>",
        "<!DOCTYPE a [<!ENTITY e \"x{0}y\">]><a>&e;</a>",
        "<!DOCTYPE a [<!ENTITY e \"x{0}y\">]><a b=\"&e;\"/>",
    ];

    private static readonly XmlReaderOptions Options11 = XmlReaderOptions
        .Default.WithDtdProcessing(true)
        .WithXml11Processing(true);

    private static string? Code(string xml, bool xml11 = true)
    {
        try
        {
            _ = XmlDocumentLoader.Load(xml.AsSpan(), xml11 ? Options11 : Options11.WithXml11Processing(false));
            return null;
        }
        catch (XmlParseException exception)
        {
            return exception.Diagnostic?.Code.Alias ?? "unknown";
        }
    }

    private static string Fill(string template, string value) =>
        string.Format(CultureInfo.InvariantCulture, template, value);

    // Every template and value whose outcome differs from the expectation, as a readable list.
    private static string[] Mismatches(
        string prolog,
        bool xml11,
        string[] templates,
        IEnumerable<string> values,
        string? expected
    ) =>
        [
            .. templates
                .SelectMany(_ => values, (t, v) => prolog + Fill(t, v))
                .Select(xml => (Xml: xml, Code: Code(xml, xml11)))
                .Where(r => r.Code != expected)
                .Select(r => $"{r.Code ?? "none"}: {r.Xml.Replace("", "<DEL>", StringComparison.Ordinal)}"),
        ];

    private static IEnumerable<string> Chars(IEnumerable<int> codes) => codes.Select(c => ((char)c).ToString());

    [Test]
    public async Task Literal_RestrictedChar_IsIllegalInXml11() =>
        await Assert
            .That(Mismatches(Prolog, true, LiteralTemplates, Chars(Restricted), XmlErrorCodes.XML0002.Alias))
            .IsEmpty();

    [Test]
    public async Task Literal_NeighborOfARestrictedRange_StaysLegalInXml11() =>
        await Assert.That(Mismatches(Prolog, true, LiteralTemplates, Chars(Legal), null)).IsEmpty();

    [Test]
    public async Task Literal_DelAndC1Controls_AreLegalInXml10() =>
        await Assert
            .That(Mismatches(Prolog10, false, LiteralTemplates, Chars([0x7F, 0x80, 0x84, 0x9F]), null))
            .IsEmpty();

    [Test]
    public async Task Reference_RestrictedChar_IsLegalInXml11() =>
        await Assert
            .That(
                Mismatches(
                    Prolog,
                    true,
                    ReferenceTemplates,
                    ["&#x1;", "&#x7F;", "&#x9F;", "&#xB;", "&#8;", "&#133;", "&#x1F;"],
                    null
                )
            )
            .IsEmpty();

    [Test]
    public async Task Reference_RestrictedChar_IsRejectedInXml10() =>
        await Assert
            .That(
                Mismatches(
                    Prolog10,
                    false,
                    ReferenceTemplates,
                    ["&#x1;", "&#xB;", "&#x1F;"],
                    XmlErrorCodes.XML0009.Alias
                )
            )
            .IsEmpty();

    [Test]
    public async Task Reference_NulAndNonChars_AreRejectedInBothVersions()
    {
        string[] values = ["&#0;", "&#x0;", "&#xD800;", "&#xFFFE;", "&#x110000;"];

        await Assert.That(Mismatches(Prolog, true, ReferenceTemplates, values, XmlErrorCodes.XML0009.Alias)).IsEmpty();
        await Assert
            .That(Mismatches(Prolog10, false, ReferenceTemplates, values, XmlErrorCodes.XML0009.Alias))
            .IsEmpty();
    }

    [Test]
    [Arguments("<a>x\u0001y</a>")]
    [Arguments("<a b=\"x\u009Fy\"/>")]
    [Arguments("<a><!--x\u007Fy--></a>")]
    [Arguments("<a>&#x1;&#x7F;<![CDATA[q\u0008]]></a>")]
    [Arguments("<a>&#x1;&#x7F;<![CDATA[q]]></a>")]
    public async Task Run_ChunkedAndUnchunked_GiveTheSameResult(string body)
    {
        var xml = Prolog + body;
        var whole = ReaderHarness.Run(xml, allowXml11: true);

        for (var split = 1; split < xml.Length; split++)
        {
            await AssertSame(whole, ReaderHarness.Run(xml, split: split, allowXml11: true));
        }

        for (var size = 1; size <= 3; size++)
        {
            await AssertSame(whole, ReaderHarness.Run(xml, chunkSize: size, allowXml11: true));
        }
    }

    [Test]
    public async Task Run_ReferenceToRestrictedChar_ReportsTheCharacter()
    {
        var run = ReaderHarness.Run(Prolog + "<a>&#x1;</a>", allowXml11: true);

        await Assert.That(run.Code).IsNull();
        await Assert.That(run.Events).Contains("\u0001");
    }

    private static async Task AssertSame(ReaderRun expected, ReaderRun actual)
    {
        await Assert.That(actual.Events).IsEqualTo(expected.Events);
        await Assert.That(actual.Code).IsEqualTo(expected.Code);
        await Assert.That(actual.ErrorPosition).IsEqualTo(expected.ErrorPosition);
    }
}
