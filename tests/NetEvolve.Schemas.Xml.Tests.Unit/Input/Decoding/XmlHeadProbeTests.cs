namespace NetEvolve.Schemas.Xml.Tests.Unit.Input.Decoding;

using System.Text;
using NetEvolve.Schemas.Xml.Buffers;
using NetEvolve.Schemas.Xml.Input.Decoding;
using NetEvolve.Schemas.Xml.Reader.Declaration;

internal sealed class XmlHeadProbeTests
{
    private const int Limit = 1024;

    [Test]
    [Arguments("<?xml version=\"1.0\"", false, false)]
    [Arguments("<?xm", false, false)]
    [Arguments("<?xml version=\"1.0\"", true, true)]
    [Arguments("<?xml version=\"1.0\"?>", false, true)]
    [Arguments("<root/>", false, true)]
    public async Task TryProbe_IncompleteDeclaration_AsksForMoreBytesUnlessEnded(string text, bool ended, bool decided)
    {
        ArgumentNullException.ThrowIfNull(text);
        using var characters = new PooledBuffer<char>(64);

        var result = XmlHeadProbe.TryProbe(
            Encoding.UTF8.GetBytes(text),
            ended,
            XmlDeclarationKind.Xml,
            characters,
            Limit,
            null,
            out _,
            out _,
            out var error
        );

        await Assert.That(result).IsEqualTo(decided);
        await Assert.That(error.Code).IsNull();
        await Assert
            .That(characters.Length)
            .IsEqualTo(decided ? Encoding.UTF8.GetCharCount(Encoding.UTF8.GetBytes(text)) : 0);
    }

    [Test]
    public async Task TryProbe_TextDeclaration_ParsesEncoding()
    {
        using var characters = new PooledBuffer<char>(64);

        var result = XmlHeadProbe.TryProbe(
            "<?xml encoding=\"UTF-8\"?>x"u8,
            false,
            XmlDeclarationKind.Text,
            characters,
            Limit,
            null,
            out var detection,
            out var declared,
            out _
        );

        var valid = declared.IsValid;
        var encoding = declared.Encoding.ToString();

        await Assert.That(result).IsTrue();
        await Assert.That(detection.Encoding).IsEqualTo(XmlInputEncoding.Utf8);
        await Assert.That(valid).IsTrue();
        await Assert.That(encoding).IsEqualTo("UTF-8");
    }

    [Test]
    public async Task TryProbe_Ucs4Order2143_IsDecodable()
    {
        using var characters = new PooledBuffer<char>(64);

        _ = XmlHeadProbe.TryProbe(
            new byte[] { 0x00, 0x00, 0x3C, 0x00 },
            false,
            XmlDeclarationKind.Xml,
            characters,
            Limit,
            null,
            out var detection,
            out _,
            out var error
        );

        await Assert.That(detection.Encoding).IsEqualTo(XmlInputEncoding.Ucs4Order2143);
        await Assert.That(error.Code).IsNull();
    }
}
