namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

using System;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The options of <c>fn:unparsed-text</c>, <c>fn:unparsed-text-lines</c>, and <c>fn:unparsed-text-available</c> under XPath 4.0: the
/// second argument is an option map or, for compatibility, an encoding name. XPath 3.1 and lower keep the encoding string only.
/// </summary>
public class UnparsedTextOptionsTests
{
    private const string T = "http://example.com/dir/t.txt";

    private static string Run(string expression, DocumentsHarness.FakeResolver? resolver, XPathVersion version) =>
        DocumentsHarness.Run(expression, resolver, version: version);

    private static DocumentsHarness.FakeResolver Serving(string text) =>
        new DocumentsHarness.FakeResolver().Add(T, text);

    private static DocumentsHarness.FakeResolver ServingBytes(params byte[] bytes) =>
        new DocumentsHarness.FakeResolver().Add(T, bytes);

    [Test]
    [Arguments("unparsed-text")]
    [Arguments("unparsed-text-available")]
    [Arguments("unparsed-text-lines")]
    public async Task V40_RegistersTheOptionsForm(string local)
    {
        await Assert.That(DocumentsHarness.TryResolve(local, 2, out _, XPathVersion.V40)).IsTrue();
        await Assert.That(DocumentsHarness.TryResolve(local, 3, out _, XPathVersion.V40)).IsFalse();
        await Assert.That(DocumentsHarness.TryResolve(local, 1, out _, XPathVersion.V40)).IsTrue();
    }

    [Test]
    public async Task V40_AnEmptyOptionsArgument_UsesTheDefaults()
    {
        await Assert.That(Run($"unparsed-text('{T}', ())", Serving("hello"), XPathVersion.V40)).IsEqualTo("hello");
        await Assert.That(Run($"unparsed-text('{T}', {{}})", Serving("hello"), XPathVersion.V40)).IsEqualTo("hello");
    }

    [Test]
    public async Task V40_AnEncodingStringIsTheEncodingOption()
    {
        var latin1 = ServingBytes(0x68, 0xE9);

        await Assert.That(Run($"unparsed-text('{T}', 'iso-8859-1')", latin1, XPathVersion.V40)).IsEqualTo("h\u00E9");
        await Assert
            .That(Run($"unparsed-text('{T}', {{ 'encoding': 'iso-8859-1' }})", latin1, XPathVersion.V40))
            .IsEqualTo("h\u00E9");
        await Assert
            .That(Run($"unparsed-text('{T}', 'unknown')", Serving("x"), XPathVersion.V40))
            .IsEqualTo("error:FOUT1190");
        await Assert
            .That(Run($"unparsed-text('{T}', {{ 'encoding': 'unknown' }})", Serving("x"), XPathVersion.V40))
            .IsEqualTo("error:FOUT1190");
    }

    [Test]
    public async Task V40_NormalizeNewlines_ConvertsCarriageReturnAndCarriageReturnLineFeed()
    {
        var resolver = Serving("a\r\nb\rc\nd");

        await Assert
            .That(Run($"string-to-codepoints(unparsed-text('{T}')) => count()", resolver, XPathVersion.V40))
            .IsEqualTo("8");
        await Assert
            .That(
                Run(
                    $"string-to-codepoints(unparsed-text('{T}', {{ 'normalize-newlines': true() }})) => count()",
                    resolver,
                    XPathVersion.V40
                )
            )
            .IsEqualTo("7");
        await Assert
            .That(
                Run(
                    $"string-to-codepoints(unparsed-text('{T}', {{ 'normalize-newlines': false() }})) => count()",
                    resolver,
                    XPathVersion.V40
                )
            )
            .IsEqualTo("8");
    }

    [Test]
    public async Task V40_Fallback_ReplacesUndecodableAndNonXmlCharacters()
    {
        var invalid = ServingBytes(0x68, 0xFF, 0x69);
        var control = ServingBytes(0x68, 0x01, 0x69);

        await Assert.That(Run($"unparsed-text('{T}')", invalid, XPathVersion.V40)).IsEqualTo("error:FOUT1190");
        await Assert
            .That(Run($"unparsed-text('{T}', {{ 'fallback': false() }})", invalid, XPathVersion.V40))
            .IsEqualTo("error:FOUT1190");
        await Assert
            .That(Run($"unparsed-text('{T}', {{ 'fallback': true() }})", invalid, XPathVersion.V40))
            .IsEqualTo("h\uFFFDi");
        await Assert.That(Run($"unparsed-text('{T}')", control, XPathVersion.V40)).IsEqualTo("error:FOUT1200");
        await Assert
            .That(Run($"unparsed-text('{T}', {{ 'fallback': true() }})", control, XPathVersion.V40))
            .IsEqualTo("h\uFFFDi");
    }

    [Test]
    public async Task V40_AnOptionWithTheWrongType_RaisesXPTY0004_AndUnknownKeysAreIgnored()
    {
        var resolver = Serving("hello");

        await Assert
            .That(Run($"unparsed-text('{T}', {{ 'normalize-newlines': 'unknown' }})", resolver, XPathVersion.V40))
            .IsEqualTo("error:XPTY0004");
        await Assert
            .That(Run($"unparsed-text('{T}', {{ 'fallback': 'yes' }})", resolver, XPathVersion.V40))
            .IsEqualTo("error:XPTY0004");
        await Assert
            .That(Run($"unparsed-text('{T}', {{ 'encoding': 1 }})", resolver, XPathVersion.V40))
            .IsEqualTo("error:XPTY0004");
        await Assert.That(Run($"unparsed-text('{T}', 1)", resolver, XPathVersion.V40)).IsEqualTo("error:XPTY0004");
        await Assert
            .That(Run($"unparsed-text('{T}', {{ 'other': 1 }})", resolver, XPathVersion.V40))
            .IsEqualTo("hello");
    }

    [Test]
    public async Task V40_Lines_TakeTheEncodingAndFallbackOptions_AndAlwaysNormalizeNewlines()
    {
        await Assert
            .That(
                Run(
                    $"unparsed-text-lines('{T}', {{ 'encoding': 'utf-8' }}) => string-join('|')",
                    Serving("a\r\nb\rc"),
                    XPathVersion.V40
                )
            )
            .IsEqualTo("a|b|c");
        await Assert
            .That(Run($"unparsed-text-lines('{T}', {{ 'encoding': 'unknown' }})", Serving("a"), XPathVersion.V40))
            .IsEqualTo("error:FOUT1190");
        await Assert
            .That(
                Run(
                    $"unparsed-text-lines('{T}', {{ 'fallback': true() }}) => string-join('|')",
                    ServingBytes(0x68, 0xFF, 0x69, 0x0A, 0x6A),
                    XPathVersion.V40
                )
            )
            .IsEqualTo("h\uFFFDi|j");
        await Assert
            .That(Run($"unparsed-text-lines('{T}', {{ 'fallback': 'yes' }})", Serving("a"), XPathVersion.V40))
            .IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task V40_Available_FollowsTheOptions_AndRaisesForAnOptionOfTheWrongType()
    {
        var resolver = Serving("hello");
        var invalid = ServingBytes(0x68, 0xFF);

        await Assert.That(Run($"unparsed-text-available('{T}', {{}})", resolver, XPathVersion.V40)).IsEqualTo("true");
        await Assert.That(Run($"unparsed-text-available('{T}', ())", resolver, XPathVersion.V40)).IsEqualTo("true");
        await Assert
            .That(Run($"unparsed-text-available('{T}', {{ 'encoding': 'utf-8' }})", resolver, XPathVersion.V40))
            .IsEqualTo("true");
        await Assert
            .That(Run($"unparsed-text-available('{T}', {{ 'encoding': 'unknown' }})", resolver, XPathVersion.V40))
            .IsEqualTo("false");
        await Assert.That(Run($"unparsed-text-available('{T}', {{}})", invalid, XPathVersion.V40)).IsEqualTo("false");
        await Assert
            .That(Run($"unparsed-text-available('{T}', {{ 'fallback': true() }})", invalid, XPathVersion.V40))
            .IsEqualTo("true");
        await Assert
            .That(
                Run(
                    $"unparsed-text-available('{T}', {{ 'normalize-newlines': 'unknown' }})",
                    resolver,
                    XPathVersion.V40
                )
            )
            .IsEqualTo("error:XPTY0004");
        await Assert.That(Run("unparsed-text-available((), {})", resolver, XPathVersion.V40)).IsEqualTo("false");
    }

    [Test]
    public async Task V40_AResourceThatTheResolverDenies_StaysDeniedWithOptions()
    {
        var denying = new DocumentsHarness.FakeResolver().Deny(T);
        var options = "{ 'encoding': 'utf-8', 'fallback': true() }";

        await Assert
            .That(Run($"unparsed-text('{T}', {options})", denying, XPathVersion.V40))
            .IsEqualTo("error:FOUT1170");
        await Assert
            .That(Run($"unparsed-text-lines('{T}', {options})", denying, XPathVersion.V40))
            .IsEqualTo("error:FOUT1170");
        await Assert
            .That(Run($"unparsed-text-available('{T}', {options})", denying, XPathVersion.V40))
            .IsEqualTo("false");
        await Assert.That(Run($"unparsed-text('{T}', {options})", null, XPathVersion.V40)).IsEqualTo("error:FOUT1170");
    }

    [Test]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task V31AndLower_TakeTheEncodingStringOnly(XPathVersion version)
    {
        var resolver = ServingBytes(0x68, 0xE9);

        await Assert.That(Run($"unparsed-text('{T}', 'iso-8859-1')", resolver, version)).IsEqualTo("h\u00E9");
        await Assert
            .That(Run($"unparsed-text('{T}', {{ 'encoding': 'iso-8859-1' }})", resolver, version))
            .StartsWith("error:");
        await Assert
            .That(Run($"unparsed-text-available('{T}', {{ 'encoding': 'iso-8859-1' }})", resolver, version))
            .StartsWith("error:");
        await Assert
            .That(Run($"unparsed-text-lines('{T}', {{ 'encoding': 'iso-8859-1' }})", resolver, version))
            .StartsWith("error:");
    }

    [Test]
    public async Task V31_StillKeepsTheUndecodableBytesAnError()
    {
        await Assert
            .That(DocumentsHarness.Run($"unparsed-text('{T}')", ServingBytes(0x68, 0xFF), version: XPathVersion.V31))
            .IsEqualTo("error:FOUT1190");
        await Assert.That(Encoding.UTF8.GetString(new byte[] { 0x68 })).IsEqualTo("h");
    }

    [Test]
    public async Task V40_Fallback_ReplacesBytesOfTheOtherEncodings()
    {
        await Assert
            .That(
                Run($"unparsed-text('{T}', {{ 'encoding': 'us-ascii' }})", ServingBytes(0x68, 0xE9), XPathVersion.V40)
            )
            .IsEqualTo("error:FOUT1190");
        await Assert
            .That(
                Run(
                    $"unparsed-text('{T}', {{ 'encoding': 'us-ascii', 'fallback': true() }})",
                    ServingBytes(0x68, 0xE9, 0x69),
                    XPathVersion.V40
                )
            )
            .IsEqualTo("h\uFFFDi");
        await Assert
            .That(
                Run(
                    $"unparsed-text('{T}', {{ 'encoding': 'utf-16le', 'fallback': true() }})",
                    ServingBytes(0x68, 0x00, 0x69),
                    XPathVersion.V40
                )
            )
            .IsEqualTo("h\uFFFD");
        await Assert
            .That(
                Run(
                    $"unparsed-text('{T}', {{ 'encoding': 'utf-16be', 'fallback': true() }})",
                    ServingBytes(0x00, 0x68, 0x69),
                    XPathVersion.V40
                )
            )
            .IsEqualTo("h\uFFFD");
        await Assert
            .That(
                Run(
                    $"unparsed-text('{T}', {{ 'encoding': 'utf-16le' }})",
                    ServingBytes(0x68, 0x00, 0x69),
                    XPathVersion.V40
                )
            )
            .IsEqualTo("error:FOUT1190");
    }

    [Test]
    public async Task V40_Fallback_KeepsCharactersBeyondTheBasicPlane_AndReplacesNonCharacters()
    {
        // U+1F600, a control character, U+1F600 again.
        var bytes = ServingBytes(0xF0, 0x9F, 0x98, 0x80, 0x01, 0xF0, 0x9F, 0x98, 0x80);

        await Assert
            .That(
                Run(
                    $"unparsed-text('{T}', {{ 'fallback': true() }}) => string-to-codepoints() => string-join(' ')",
                    bytes,
                    XPathVersion.V40
                )
            )
            .IsEqualTo("128512 65533 128512");
        await Assert
            .That(
                Run(
                    $"unparsed-text('{T}', {{ 'fallback': true() }}) => string-length()",
                    ServingBytes(0xEF, 0xBF, 0xBF),
                    XPathVersion.V40
                )
            )
            .IsEqualTo("1");
    }

    [Test]
    public async Task V40_NormalizeNewlines_HandlesALoneCarriageReturnAtTheEnd()
    {
        await Assert
            .That(
                Run(
                    $"unparsed-text('{T}', {{ 'normalize-newlines': true() }}) => string-to-codepoints() => string-join(' ')",
                    Serving("a\r"),
                    XPathVersion.V40
                )
            )
            .IsEqualTo("97 10");
        await Assert
            .That(
                Run(
                    $"unparsed-text('{T}', {{ 'normalize-newlines': true() }}) => string-to-codepoints() => string-join(' ')",
                    Serving("a\r\r\nb"),
                    XPathVersion.V40
                )
            )
            .IsEqualTo("97 10 10 98");
    }

    [Test]
    public async Task V40_EmptySource_ChecksTheOptionsStill()
    {
        await Assert
            .That(Run("unparsed-text((), { 'fallback': 'x' })", null, XPathVersion.V40))
            .IsEqualTo("error:XPTY0004");
        await Assert
            .That(Run("unparsed-text-lines((), { 'fallback': 'x' })", null, XPathVersion.V40))
            .IsEqualTo("error:XPTY0004");
        await Assert.That(Run("unparsed-text((), ())", null, XPathVersion.V40)).IsEqualTo("");
        await Assert.That(Run("unparsed-text-lines((), 'utf-8')", null, XPathVersion.V40)).IsEqualTo("");
    }

    [Test]
    public async Task V40_UnparsedTextLines_RejectsTheNormalizeNewlinesOption()
    {
        var resolver = Serving("a\r\nb");

        await Assert
            .That(Run($"unparsed-text-lines('{T}', {{ 'normalize-newlines': true() }})", resolver, XPathVersion.V40))
            .IsEqualTo("error:XPTY0004");
        await Assert
            .That(Run($"unparsed-text-lines('{T}', {{ 'normalize-newlines': false() }})", resolver, XPathVersion.V40))
            .IsEqualTo("error:XPTY0004");
        await Assert
            .That(Run("unparsed-text-lines((), { 'normalize-newlines': true() })", null, XPathVersion.V40))
            .IsEqualTo("error:XPTY0004");
        await Assert
            .That(Run($"unparsed-text-lines('{T}', {{ 'encoding': 'utf-8' }}) => count()", resolver, XPathVersion.V40))
            .IsEqualTo("2");
    }

    // The byte order marks of the files of the QT4 suite: a UTF-16 little endian mark, a big endian mark, and two bytes that are none.
    private static readonly byte[] Utf16LeMarked = [0xFF, 0xFE, 0x84, 0xD8, 0x6C, 0xDC];
    private static readonly byte[] Utf16BeMarked = [0xFE, 0xFF, 0xD8, 0x84, 0xDC, 0x6C];
    private static readonly byte[] InvalidMark = [0xFF, 0xFF, 0x84, 0xD8, 0x6C, 0xDC];

    [Test]
    [Arguments("utf-16be", "Le")]
    [Arguments("utf-16le", "Be")]
    public async Task V40_AByteOrderMarkThatContradictsTheEncoding_IsFOUT1190(string encoding, string mark)
    {
        var resolver = ServingBytes(mark == "Le" ? Utf16LeMarked : Utf16BeMarked);

        await Assert
            .That(Run($"unparsed-text('{T}', '{encoding}')", resolver, XPathVersion.V40))
            .IsEqualTo("error:FOUT1190");
        await Assert
            .That(Run($"unparsed-text('{T}', {{ 'encoding': '{encoding}' }})", resolver, XPathVersion.V40))
            .IsEqualTo("error:FOUT1190");
        await Assert
            .That(Run($"unparsed-text-available('{T}', '{encoding}')", resolver, XPathVersion.V40))
            .IsEqualTo("false");
    }

    [Test]
    public async Task V40_AnInvalidByteOrderMarkWithoutAnEncoding_IsFOUT1200()
    {
        var resolver = ServingBytes(InvalidMark);

        // Octets that are no UTF-8 but start with no mark stay FOUT1190.
        await Assert
            .That(Run($"unparsed-text('{T}')", ServingBytes(0x68, 0xE9, 0x6C), XPathVersion.V40))
            .IsEqualTo("error:FOUT1190");
        await Assert
            .That(Run($"unparsed-text('{T}')", ServingBytes(0xFE, 0xFE, 0x41), XPathVersion.V40))
            .IsEqualTo("error:FOUT1200");

        await Assert.That(Run($"unparsed-text('{T}')", resolver, XPathVersion.V40)).IsEqualTo("error:FOUT1200");
        await Assert.That(Run($"unparsed-text-lines('{T}')", resolver, XPathVersion.V40)).IsEqualTo("error:FOUT1200");
    }

    [Test]
    [Arguments("utf-16")]
    [Arguments("utf-16be")]
    [Arguments("utf-16le")]
    public async Task V40_AnInvalidByteOrderMarkWithAnEncoding_IsFOUT1190(string encoding) =>
        await Assert
            .That(Run($"unparsed-text('{T}', '{encoding}')", ServingBytes(InvalidMark), XPathVersion.V40))
            .IsEqualTo("error:FOUT1190");

    [Test]
    public async Task V31_ByteOrderMarkErrors_KeepTheirCodes()
    {
        await Assert
            .That(Run($"unparsed-text('{T}', 'utf-16be')", ServingBytes(Utf16LeMarked), XPathVersion.V31))
            .IsEqualTo("error:FOUT1200");
        await Assert
            .That(Run($"unparsed-text('{T}')", ServingBytes(InvalidMark), XPathVersion.V31))
            .IsEqualTo("error:FOUT1190");
    }
}
