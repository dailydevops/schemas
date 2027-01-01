namespace NetEvolve.Schemas.XPath.Collations.Uca;

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

/// <summary>
/// The canonical decomposition (NFD, UAX #15) of a string, from the embedded table <c>Nfd.bin</c> (UnicodeData.txt 18.0.0: the full
/// canonical decompositions and the combining classes) and the algorithm for the Hangul syllables. <c>string.Normalize</c> is not
/// used because it differs between ICU and NLS, so the result is the same on every target framework. The identical strength of
/// <see cref="UcaCollation"/> compares this form (UTS #10, 8.1).
/// </summary>
internal static class CanonicalDecomposition
{
    internal const string ResourceName = "NetEvolve.Schemas.XPath.Collations.Uca.Nfd.bin";

    private const int MaxSectionLength = 1 << 20;

    // The first code point with a decomposition (U+00C0) or a combining class (U+0300): below it a string is its own NFD.
    private const int FirstChange = 0xC0;

    private const int SBase = 0xAC00;
    private const int LBase = 0x1100;
    private const int VBase = 0x1161;
    private const int TBase = 0x11A7;
    private const int LCount = 19;
    private const int VCount = 21;
    private const int TCount = 28;
    private const int NCount = VCount * TCount;
    private const int SCount = LCount * NCount;

    private static readonly Lazy<Tables> Shared = new(Load);

    /// <summary>Returns the canonical decomposition of a string.</summary>
    /// <param name="value">The string.</param>
    /// <returns>
    /// The string with every code point replaced by its full canonical decomposition and the combining marks in canonical order;
    /// <paramref name="value"/> itself when that changes nothing that is detectable without the table (no code point from U+00C0 on).
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    internal static string Decompose(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (!HasCodePointFrom(value, FirstChange))
        {
            return value;
        }

        var tables = Shared.Value;
        var codePoints = new List<int>(value.Length + 4);
        var index = 0;
        while (index < value.Length)
        {
            var codePoint = ReadCodePoint(value, ref index);
            Append(tables, codePoints, codePoint);
        }

        Reorder(tables, codePoints);
        var builder = new StringBuilder(codePoints.Count + 4);
        foreach (var codePoint in codePoints)
        {
            AppendCodePoint(builder, codePoint);
        }

        return builder.ToString();
    }

    /// <summary>Tells whether a code point has the combining class zero, so that canonical reordering does not move across it.</summary>
    /// <param name="codePoint">The code point.</param>
    /// <returns><see langword="true"/> for a starter.</returns>
    internal static bool IsStarter(int codePoint) => codePoint < FirstChange || Shared.Value.Class(codePoint) == 0;

    /// <summary>Gets the canonical combining class of a code point.</summary>
    /// <param name="codePoint">The code point.</param>
    /// <returns>The class, zero for a starter.</returns>
    internal static int CombiningClass(int codePoint) => codePoint < FirstChange ? 0 : Shared.Value.Class(codePoint);

    /// <summary>Reads the code point at an index, a lone surrogate as itself, and moves the index behind it.</summary>
    /// <param name="value">The string.</param>
    /// <param name="index">The index of the first UTF-16 unit; moved past the code point.</param>
    /// <returns>The code point.</returns>
    internal static int ReadCodePoint(string value, ref int index)
    {
        var first = value[index++];
        if (char.IsHighSurrogate(first) && index < value.Length && char.IsLowSurrogate(value[index]))
        {
            return char.ConvertToUtf32(first, value[index++]);
        }

        return first;
    }

    private static bool HasCodePointFrom(string value, int limit)
    {
        foreach (var unit in value)
        {
            if (unit >= limit)
            {
                return true;
            }
        }

        return false;
    }

    private static void Append(Tables tables, List<int> target, int codePoint)
    {
        var syllable = codePoint - SBase;
        if ((uint)syllable < SCount)
        {
            target.Add(LBase + (syllable / NCount));
            target.Add(VBase + (syllable % NCount / TCount));
            var trailing = syllable % TCount;
            if (trailing != 0)
            {
                target.Add(TBase + trailing);
            }

            return;
        }

        if (tables.Decompositions.TryGetValue(codePoint, out var mapping))
        {
            target.AddRange(mapping);
            return;
        }

        target.Add(codePoint);
    }

    // The canonical ordering algorithm: a stable sort of every run of code points with a combining class other than zero.
    private static void Reorder(Tables tables, List<int> codePoints)
    {
        var start = 0;
        while (start < codePoints.Count)
        {
            if (tables.Class(codePoints[start]) == 0)
            {
                start++;
                continue;
            }

            var end = start + 1;
            while (end < codePoints.Count && tables.Class(codePoints[end]) != 0)
            {
                end++;
            }

            for (var i = start + 1; i < end; i++)
            {
                var current = codePoints[i];
                var currentClass = tables.Class(current);
                var j = i - 1;
                while (j >= start && tables.Class(codePoints[j]) > currentClass)
                {
                    codePoints[j + 1] = codePoints[j];
                    j--;
                }

                codePoints[j + 1] = current;
            }

            start = end;
        }
    }

    private static void AppendCodePoint(StringBuilder builder, int codePoint)
    {
        if (codePoint < 0x10000)
        {
            _ = builder.Append((char)codePoint);
            return;
        }

        var offset = codePoint - 0x10000;
        _ = builder.Append((char)(0xD800 + (offset >> 10))).Append((char)(0xDC00 + (offset & 0x3FF)));
    }

    private static Tables Load()
    {
        using var stream = typeof(CanonicalDecomposition).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("The embedded canonical decomposition table is missing.");
        using var reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen: true);
        if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "NFD1" || reader.ReadByte() != 1)
        {
            throw new InvalidDataException("The canonical decomposition table has an unknown format.");
        }

        _ = reader.ReadBytes(3); // The Unicode version.
        var decompositionCount = reader.ReadInt32();
        var classCount = reader.ReadInt32();
        var decompositionData = Inflate(reader);
        var classData = Inflate(reader);

        var decompositions = new Dictionary<int, int[]>(decompositionCount);
        var position = 0;
        var codePoint = 0;
        for (var i = 0; i < decompositionCount; i++)
        {
            codePoint += ReadVarint(decompositionData, ref position);
            var length = NextByte(decompositionData, ref position);
            var target = new int[length];
            for (var j = 0; j < length; j++)
            {
                target[j] = ReadVarint(decompositionData, ref position);
            }

            decompositions[codePoint] = target;
        }

        var classes = new Dictionary<int, byte>(classCount);
        position = 0;
        codePoint = 0;
        for (var i = 0; i < classCount; i++)
        {
            codePoint += ReadVarint(classData, ref position);
            classes[codePoint] = NextByte(classData, ref position);
        }

        return new Tables(decompositions, classes);
    }

    private static byte[] Inflate(BinaryReader reader)
    {
        var rawLength = reader.ReadInt32();
        var packedLength = reader.ReadInt32();
        if (rawLength is < 0 or > MaxSectionLength || packedLength is < 0 or > MaxSectionLength)
        {
            throw new InvalidDataException("The canonical decomposition table has an invalid section length.");
        }

        var packed = reader.ReadBytes(packedLength);
        if (packed.Length != packedLength)
        {
            throw new EndOfStreamException();
        }

        using var deflate = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress);
        var raw = new byte[rawLength];
        var read = 0;
        while (read < rawLength)
        {
            var step = deflate.Read(raw, read, rawLength - read);
            if (step == 0)
            {
                throw new InvalidDataException(
                    "The canonical decomposition table section is shorter than its header says."
                );
            }

            read += step;
        }

        return raw;
    }

    private static byte NextByte(byte[] data, ref int position)
    {
        if (position >= data.Length)
        {
            throw new InvalidDataException("The canonical decomposition table section ends inside an entry.");
        }

        return data[position++];
    }

    private static int ReadVarint(byte[] data, ref int position)
    {
        var value = 0;
        var shift = 0;
        while (true)
        {
            var current = NextByte(data, ref position);
            value |= (current & 0x7F) << shift;
            if ((current & 0x80) == 0)
            {
                return value;
            }

            shift += 7;
            if (shift > 28)
            {
                throw new InvalidDataException("The canonical decomposition table holds an oversized number.");
            }
        }
    }

    private sealed class Tables(Dictionary<int, int[]> decompositions, Dictionary<int, byte> classes)
    {
        public Dictionary<int, int[]> Decompositions { get; } = decompositions;

        public byte Class(int codePoint) => classes.TryGetValue(codePoint, out var value) ? value : (byte)0;
    }
}
