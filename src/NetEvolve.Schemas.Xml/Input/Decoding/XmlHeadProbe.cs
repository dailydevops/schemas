namespace NetEvolve.Schemas.Xml.Input.Decoding;

using System;
using System.Text;
using NetEvolve.Schemas.Xml.Buffers;
using NetEvolve.Schemas.Xml.Reader.Declaration;

/// <summary>
/// The probe of the head bytes of an entity shared by the stream reader and the external entity frame: it detects the
/// encoding (XML 1.0 Appendix F), decodes the bytes so far with a probe decoder, parses the declaration, and tells whether
/// the declaration is still incomplete and more bytes are needed.
/// </summary>
/// <remarks>The callers differ in the declaration kind, the handling of an invalid declaration, and the confirmation of the encoding.</remarks>
internal static class XmlHeadProbe
{
    private const string DeclarationStart = "<?xml";
    private const string DeclarationEnd = "?>";

    /// <summary>Probes the head bytes.</summary>
    /// <param name="head">The bytes read so far, from the first one.</param>
    /// <param name="ended">Whether the stream ended.</param>
    /// <param name="kind">The grammar of the declaration.</param>
    /// <param name="characters">The buffer for the probe characters; it holds them when the call returns <see langword="true"/> and is cleared when more bytes are needed.</param>
    /// <param name="maxDeclarationLength">The limit of characters a declaration may take before it is no longer waited for.</param>
    /// <param name="resolver">The resolver for the encoding names the decoder does not know, or <see langword="null"/>.</param>
    /// <param name="detection">The detected encoding.</param>
    /// <param name="declared">The parsed declaration.</param>
    /// <param name="error">The error when the probe decoder cannot be created.</param>
    /// <returns>
    /// <see langword="true"/> when the probe is decided (look at <paramref name="error"/>, then <paramref name="declared"/>);
    /// <see langword="false"/> when the declaration is incomplete and the caller reads more bytes.
    /// </returns>
    internal static bool TryProbe(
        ReadOnlySpan<byte> head,
        bool ended,
        XmlDeclarationKind kind,
        PooledBuffer<char> characters,
        int maxDeclarationLength,
        Func<string, Encoding?>? resolver,
        out XmlEncodingDetection detection,
        out XmlDeclarationParseResult declared,
        out XmlDecodingError error
    )
    {
        _ = XmlEncodingDetector.TryDetect(head, ended, out detection);
        declared = default;
        if (!XmlInputDecoder.TryCreate(detection, out var probe, out error, resolver: resolver))
        {
            return true;
        }

        var decoded = probe!.TryDecode(head, ended, characters, out _);
        declared = XmlDeclarationParser.Parse(characters.WrittenSpan, kind);
        // A cut inside a pseudo-attribute name is an error of the grammar like any other, so a declaration without its end marker is incomplete.
        var incomplete = declared.IsPresent
            ? !declared.IsValid && characters.WrittenSpan.IndexOf(DeclarationEnd.AsSpan()) < 0
            : DeclarationStart.AsSpan().StartsWith(characters.WrittenSpan);
        if (!ended && decoded && incomplete && characters.Length < maxDeclarationLength)
        {
            characters.Clear();
            return false;
        }

        return true;
    }
}
