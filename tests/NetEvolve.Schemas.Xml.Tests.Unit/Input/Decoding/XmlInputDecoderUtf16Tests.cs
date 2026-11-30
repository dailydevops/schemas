namespace NetEvolve.Schemas.Xml.Tests.Unit.Input.Decoding;

using System;
using System.Collections.Generic;
using System.Text;
using NetEvolve.Schemas.Xml.Buffers;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Input.Decoding;

// Differential tests: UTF-16 input, however the bytes are chunked, equals a plain one-code-unit-at-a-time reference.
internal sealed class XmlInputDecoderUtf16Tests
{
    private const string Text = "<a>plain run, Aé€😀 ünïcödé 日本語 𝄞 end 𝄞𝄞</a>";

    public static IEnumerable<Func<(string Name, byte[] Utf16Le)>> Inputs()
    {
        var good = Encoding.Unicode.GetBytes(Text);
        yield return () => ("bmp-and-pairs", good);
        yield return () => ("empty", []);
        yield return () => ("lone-high", Concat(good, 0x3D, 0xD8, 0x61, 0x00));
        yield return () => ("lone-low", Concat(good, 0x00, 0xDC, 0x61, 0x00));
        yield return () => ("reversed-pair", Concat(good, 0x00, 0xDC, 0x3D, 0xD8));
        yield return () => ("high-at-end", Concat(good, 0x3D, 0xD8));
        yield return () => ("odd-trailing-byte", Concat(good, 0x61));
        yield return () => ("pair-then-lone-low", Concat(good, 0x3D, 0xD8, 0x00, 0xDE, 0x00, 0xDE));
        yield return () => ("high-high-low", Concat(good, 0x3D, 0xD8, 0x3D, 0xD8, 0x00, 0xDE));
    }

    private static byte[] Concat(byte[] first, params byte[] second)
    {
        var all = new byte[first.Length + second.Length];
        first.CopyTo(all, 0);
        second.CopyTo(all, first.Length);
        return all;
    }

    private static byte[] Swap(byte[] bytes)
    {
        var swapped = (byte[])bytes.Clone();
        for (var i = 0; i + 1 < swapped.Length; i += 2)
        {
            (swapped[i], swapped[i + 1]) = (swapped[i + 1], swapped[i]);
        }

        return swapped;
    }

    private static (string Text, XmlDecodingError? Error) Reference(byte[] bytes, XmlInputEncoding encoding)
    {
        var sb = new StringBuilder();
        var pos = 2;
        while (pos < bytes.Length)
        {
            var status = XmlCodePointReader.Read(encoding, bytes.AsSpan(pos), out var consumed, out var cp);
            if (status != XmlCodePointReader.ReadStatus.Ok)
            {
                return (sb.ToString(), new XmlDecodingError(XmlErrorCodes.XML4003, pos));
            }

            _ = sb.Append(char.ConvertFromUtf32(cp));
            pos += consumed;
        }

        return (sb.ToString(), null);
    }

    private static (string Text, XmlDecodingError? Error) Run(byte[] bytes, XmlInputEncoding encoding, int chunk)
    {
        _ = XmlInputDecoder.TryCreate(new XmlEncodingDetection(encoding, 2), out var decoder, out _);
        using var output = new PooledBuffer<char>(2);
        var start = 0;
        while (start < bytes.Length)
        {
            var length = Math.Min(chunk, bytes.Length - start);
            var last = start + length == bytes.Length;
            if (!decoder!.TryDecode(bytes.AsSpan(start, length), last, output, out var error))
            {
                return (output.WrittenSpan.ToString(), error);
            }

            start += length;
        }

        return (output.WrittenSpan.ToString(), null);
    }

    [Test]
    [MethodDataSource(nameof(Inputs))]
    public async Task Decode_AnyChunkingAndByteOrder_EqualsTheCodePointReference(string name, byte[] body)
    {
        ArgumentNullException.ThrowIfNull(name);

        var little = Concat([0xFF, 0xFE], body);
        var big = Swap(little);
        foreach (
            var (bytes, encoding) in new[]
            {
                (little, XmlInputEncoding.Utf16LittleEndian),
                (big, XmlInputEncoding.Utf16BigEndian),
            }
        )
        {
            var expected = Reference(bytes, encoding);
            foreach (var chunk in new[] { 1, 2, 3, 5, 7, 64, bytes.Length + 1 })
            {
                var actual = Run(bytes, encoding, chunk);
                var because = $"{name} {encoding} chunk {chunk}";
                await Assert.That(actual.Text).IsEqualTo(expected.Text).Because(because);
                await Assert.That(actual.Error?.Code).IsEqualTo(expected.Error?.Code).Because(because);
                await Assert.That(actual.Error?.ByteOffset).IsEqualTo(expected.Error?.ByteOffset).Because(because);
            }
        }
    }
}
