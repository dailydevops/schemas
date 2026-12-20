namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations.Uca;

using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary>The guards of the table reader against corrupt data, reached through the private readers with synthetic bytes.</summary>
public class CanonicalDecompositionCorruptTableTests
{
    private const int MaxSectionLength = 1 << 20;

    private static object? Invoke(string name, params object?[] arguments)
    {
        var method = typeof(CanonicalDecomposition).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!;
        try
        {
            return method.Invoke(null, arguments);
        }
        catch (TargetInvocationException exception) when (exception.InnerException is not null)
        {
            throw exception.InnerException;
        }
    }

    private static byte[] Section(int rawLength, int packedLength, byte[] packed)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            writer.Write(rawLength);
            writer.Write(packedLength);
            writer.Write(packed);
        }

        return stream.ToArray();
    }

    private static byte[] Deflate(byte[] raw)
    {
        using var output = new MemoryStream();
        using (var deflate = new DeflateStream(output, CompressionMode.Compress, leaveOpen: true))
        {
            deflate.Write(raw, 0, raw.Length);
        }

        return output.ToArray();
    }

    private static object? Inflate(byte[] section)
    {
        using var reader = new BinaryReader(new MemoryStream(section));
        return Invoke("Inflate", reader);
    }

    [Test]
    [Arguments(-1, 0)]
    [Arguments(MaxSectionLength + 1, 0)]
    [Arguments(0, -1)]
    [Arguments(0, MaxSectionLength + 1)]
    public async Task Inflate_InvalidSectionLength_ThrowsInvalidDataException(int rawLength, int packedLength) =>
        await Assert.That(() => Inflate(Section(rawLength, packedLength, []))).Throws<InvalidDataException>();

    [Test]
    public async Task Inflate_TruncatedPackedData_ThrowsEndOfStreamException() =>
        await Assert.That(() => Inflate(Section(3, 10, [1, 2]))).Throws<EndOfStreamException>();

    [Test]
    public async Task Inflate_SectionShorterThanHeader_ThrowsInvalidDataException()
    {
        var packed = Deflate([1, 2, 3]);

        await Assert.That(() => Inflate(Section(5, packed.Length, packed))).Throws<InvalidDataException>();
    }

    [Test]
    public async Task Inflate_ValidSection_ReturnsTheRawBytes()
    {
        byte[] raw = [1, 2, 3];
        var packed = Deflate(raw);

        await Assert.That((byte[])Inflate(Section(raw.Length, packed.Length, packed))!).IsEquivalentTo(raw);
    }

    [Test]
    [Arguments(new byte[0], 0)]
    [Arguments(new byte[] { 7 }, 1)]
    public async Task NextByte_PastTheEnd_ThrowsInvalidDataException(byte[] data, int position) =>
        await Assert.That(() => Invoke("NextByte", data, position)).Throws<InvalidDataException>();

    [Test]
    public async Task ReadVarint_OversizedNumber_ThrowsInvalidDataException() =>
        await Assert
            .That(() => Invoke("ReadVarint", new byte[] { 0x80, 0x80, 0x80, 0x80, 0x80, 0x01 }, 0))
            .Throws<InvalidDataException>();

    [Test]
    public async Task ReadVarint_TruncatedNumber_ThrowsInvalidDataException() =>
        await Assert.That(() => Invoke("ReadVarint", new byte[] { 0x80 }, 0)).Throws<InvalidDataException>();

    [Test]
    public async Task ReadVarint_MultiByteNumber_ReturnsTheValue() =>
        await Assert.That(Invoke("ReadVarint", new byte[] { 0xAC, 0x02 }, 0)).IsEqualTo(300);
}
