namespace NetEvolve.Schemas.XPath.Collations.Uca;

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

/// <summary>
/// The Default Unicode Collation Element Table (UTS #10, allkeys.txt) as the collation reads it: the primary weights of every code point
/// that has an entry, and the implicit-weight rules of every code point that has none. The table is an embedded, deflate-compressed
/// resource (about 70 KB for Unicode 18.0.0, <c>Collations/Uca/README.md</c> describes the format and the size budget), read on the first use of a
/// Unicode collation through <see cref="Shared"/>: a process that never names one pays nothing, not even a type load of the data.
/// </summary>
/// <remarks>
/// The header and the primary, secondary, tertiary, and contraction sections are read; the elements of the contractions follow those of the
/// single code points in the same arrays, so an element index means the same for both. Immutable and thread-safe once loaded.
/// </remarks>
internal sealed class DucetTable
{
    /// <summary>The manifest name of the embedded table.</summary>
    internal const string ResourceName = "NetEvolve.Schemas.XPath.Collations.Uca.Ducet.bin";

    private const int FormatVersion = 1;
    private const int BmpSize = 0x10000;
    private const int MaxSectionLength = 1 << 26;
    private const int MaxCodePoint = 0x10FFFF;
    private const int UnassignedBase = 0xFBC0;
    private const int CoreHanBase = 0xFB40;
    private const int ExtensionHanBase = 0xFB80;

    private static readonly Lazy<DucetTable> SharedTable = new(LoadResource);

    private readonly int[] _codePoints;
    private readonly int[] _starts;
    private readonly int[] _weights;
    private readonly int[] _secondary;
    private readonly byte[] _tertiary;
    private readonly int[] _bmp;
    private readonly int _firstSupplementary;
    private readonly int[] _rangeStarts;
    private readonly int[] _rangeEnds;
    private readonly int[] _rangeBases;
    private readonly int[] _rangeOrigins;
    private readonly int[][] _contractions;
    private readonly int[] _contractionStarts;
    private readonly Dictionary<int, int[]> _contractionsByFirst;
    private readonly ulong[] _starterBits;

    private DucetTable(
        string version,
        int contractionCount,
        int[] codePoints,
        int[] starts,
        int[] weights,
        int[] secondary,
        byte[] tertiary,
        int[] rangeStarts,
        int[] rangeEnds,
        int[] rangeBases,
        int[][] contractions,
        int[] contractionStarts
    )
    {
        Version = version;
        ContractionCount = contractionCount;
        _codePoints = codePoints;
        _starts = starts;
        _weights = weights;
        _secondary = secondary;
        _tertiary = tertiary;
        _rangeStarts = rangeStarts;
        _rangeEnds = rangeEnds;
        _rangeBases = rangeBases;
        _rangeOrigins = RangeOrigins(rangeStarts, rangeBases);
        _contractions = contractions;
        _contractionStarts = contractionStarts;
        (_contractionsByFirst, _starterBits, MaxContractionLength) = IndexContractions(contractions);

        _bmp = new int[BmpSize];
        _firstSupplementary = codePoints.Length;
        for (var i = 0; i < codePoints.Length; i++)
        {
            if (codePoints[i] >= BmpSize)
            {
                _firstSupplementary = i;
                break;
            }

            _bmp[codePoints[i]] = i + 1;
        }
    }

    /// <summary>Gets the table of the embedded resource, loaded on the first access.</summary>
    public static DucetTable Shared => SharedTable.Value;

    /// <summary>Gets the Unicode version of the table, for example <c>18.0.0</c>.</summary>
    public string Version { get; }

    /// <summary>Gets the number of code points that have an entry.</summary>
    public int EntryCount => _codePoints.Length;

    /// <summary>Gets the number of contractions in the data.</summary>
    public int ContractionCount { get; }

    /// <summary>Gets the number of code points of the longest contraction.</summary>
    public int MaxContractionLength { get; }

    /// <summary>Reads a table.</summary>
    /// <param name="stream">The stream of the compact format.</param>
    /// <returns>The table.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">The stream is truncated or is not a table of a known format version.</exception>
    public static DucetTable Load(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        try
        {
            return Read(stream);
        }
        catch (EndOfStreamException exception)
        {
            throw new InvalidDataException("The collation table is truncated.", exception);
        }
    }

    /// <summary>Finds the collation elements of a code point.</summary>
    /// <param name="codePoint">The code point.</param>
    /// <param name="start">The index of the first element, for <see cref="PrimaryAt"/> and <see cref="IsVariableAt"/>.</param>
    /// <param name="end">The index after the last element.</param>
    /// <returns><see langword="false"/> when the code point has no entry, so that its implicit weights apply.</returns>
    public bool TryGetElements(int codePoint, out int start, out int end)
    {
        int index;
        if ((uint)codePoint < BmpSize)
        {
            index = _bmp[codePoint] - 1;
        }
        else
        {
            index = Array.BinarySearch(
                _codePoints,
                _firstSupplementary,
                _codePoints.Length - _firstSupplementary,
                codePoint
            );
            index = index < 0 ? -1 : index;
        }

        if (index < 0)
        {
            start = 0;
            end = 0;
            return false;
        }

        start = _starts[index];
        end = _starts[index + 1];
        return true;
    }

    /// <summary>Gets the primary weight of an element; zero when the element is ignorable at the primary level.</summary>
    /// <param name="index">The index of the element.</param>
    /// <returns>The primary weight.</returns>
    public int PrimaryAt(int index) => _weights[index] >> 1;

    /// <summary>Gets the secondary weight of an element; zero when the element is ignorable at the secondary level.</summary>
    /// <param name="index">The index of the element.</param>
    /// <returns>The secondary weight.</returns>
    public int SecondaryAt(int index) => _secondary[index];

    /// <summary>Gets the tertiary weight of an element; zero when the element is ignorable at the tertiary level.</summary>
    /// <param name="index">The index of the element.</param>
    /// <returns>The tertiary weight.</returns>
    public int TertiaryAt(int index) => _tertiary[index];

    /// <summary>Tells whether an element is a variable element (space, punctuation, symbol).</summary>
    /// <param name="index">The index of the element.</param>
    /// <returns><see langword="true"/> for a variable element.</returns>
    public bool IsVariableAt(int index) => (_weights[index] & 1) != 0;

    /// <summary>
    /// Gets the primary weights that bound the variable elements of a <c>maxVariable</c> group. The table orders spaces, punctuation,
    /// symbols, currency symbols, and digits one after the other, so the first character of the following group is the bound.
    /// </summary>
    /// <param name="maxVariable">The highest variable group.</param>
    /// <returns>The lowest variable primary weight (that of U+0009) and the first one above the group.</returns>
    public (int First, int End) VariableRange(UcaMaxVariable maxVariable)
    {
        var next = maxVariable switch
        {
            UcaMaxVariable.Space => 0x203E, // the first punctuation
            UcaMaxVariable.Punct => 0x0060, // the first symbol
            UcaMaxVariable.Symbol => 0x02D0, // the first element above the variable flag of the table
            _ => 0x0030, // the first digit
        };
        return (FirstPrimary(0x0009), FirstPrimary(next));
    }

    /// <summary>Gets the primary weight of the first element of a code point that has an entry.</summary>
    /// <param name="codePoint">The code point.</param>
    /// <returns>The primary weight.</returns>
    public int FirstPrimary(int codePoint) => TryGetElements(codePoint, out var start, out _) ? PrimaryAt(start) : 0;

    /// <summary>The secondary weight of the first element of an implicit weight (UTS #10, 10.1.3); the second element has none.</summary>
    internal const int ImplicitSecondary = 0x20;

    /// <summary>The tertiary weight of the first element of an implicit weight (UTS #10, 10.1.3); the second element has none.</summary>
    internal const int ImplicitTertiary = 0x02;

    /// <summary>Computes the implicit primary weights of a code point without an entry (UTS #10, 10.1.3): a range of the data file gets one weight and the offset, any other code point gets the weights of the unassigned range.</summary>
    /// <param name="codePoint">The code point.</param>
    /// <param name="first">The first weight.</param>
    /// <param name="second">The second weight.</param>
    public void GetImplicit(int codePoint, out int first, out int second)
    {
        for (var i = 0; i < _rangeStarts.Length; i++)
        {
            if (codePoint >= _rangeStarts[i] && codePoint <= _rangeEnds[i])
            {
                first = _rangeBases[i];
                second = (codePoint - _rangeOrigins[i]) | 0x8000;
                return;
            }
        }

        var implicitBase =
            IsCoreHan(codePoint) ? CoreHanBase
            : IsUnifiedIdeograph(codePoint) ? ExtensionHanBase
            : UnassignedBase;
        first = implicitBase + (codePoint >> 15);
        second = (codePoint & 0x7FFF) | 0x8000;
    }

    // Unified_Ideograph of UCD 18.0.0 (PropList.txt, pinned by tests/conformance/suites/ucd.json). UTS #10, 10.1.3: the CJK Unified Ideographs
    // block and the twelve unified compatibility ideographs sort first (base FB40), every other unified ideograph next (base FB80).
    private static bool IsCoreHan(int codePoint) =>
        codePoint is >= 0x4E00 and <= 0x9FFF
        || codePoint is 0xFA0E or 0xFA0F or 0xFA11 or 0xFA13 or 0xFA14 or 0xFA1F or 0xFA21 or 0xFA23 or 0xFA24
        || codePoint is >= 0xFA27 and <= 0xFA29;

    private static bool IsUnifiedIdeograph(int codePoint) =>
        codePoint is >= 0x3400 and <= 0x4DBF
        || codePoint is >= 0x20000 and <= 0x2A6DF
        || codePoint is >= 0x2A700 and <= 0x2B81E
        || codePoint is >= 0x2B820 and <= 0x2CEAD
        || codePoint is >= 0x2CEB0 and <= 0x2EBE0
        || codePoint is >= 0x2EBF0 and <= 0x2EE5D
        || codePoint is >= 0x30000 and <= 0x3134A
        || codePoint is >= 0x31350 and <= 0x33479;

    private static DucetTable LoadResource()
    {
        using var stream = typeof(DucetTable).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("The embedded collation table is missing.");
        return Load(stream);
    }

    private static DucetTable Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, System.Text.Encoding.ASCII, leaveOpen: true);

        if (
            reader.ReadByte() != 'D'
            || reader.ReadByte() != 'U'
            || reader.ReadByte() != 'C'
            || reader.ReadByte() != 'T'
        )
        {
            throw new InvalidDataException("The collation table has no DUCT header.");
        }

        if (reader.ReadByte() != FormatVersion)
        {
            throw new InvalidDataException("The collation table has an unknown format version.");
        }

        var version = $"{reader.ReadByte()}.{reader.ReadByte()}.{reader.ReadByte()}";
        var entryCount = reader.ReadInt32();
        var contractionCount = reader.ReadInt32();
        var rangeCount = reader.ReadUInt16();
        if (entryCount < 0 || contractionCount < 0)
        {
            throw new InvalidDataException("The collation table has a negative count.");
        }

        var rangeStarts = new int[rangeCount];
        var rangeEnds = new int[rangeCount];
        var rangeBases = new int[rangeCount];
        for (var i = 0; i < rangeCount; i++)
        {
            rangeStarts[i] = reader.ReadInt32();
            rangeEnds[i] = reader.ReadInt32();
            rangeBases[i] = reader.ReadUInt16();
        }

        var primary = Inflate(reader);
        var codePoints = new int[entryCount];
        var starts = new int[entryCount + 1];
        var weights = new List<int>(entryCount + (entryCount / 8));
        var position = 0;
        var codePoint = 0;
        for (var i = 0; i < entryCount; i++)
        {
            codePoint += ReadVarint(primary, ref position);
            codePoints[i] = codePoint;
            starts[i] = weights.Count;
            var elements = NextByte(primary, ref position);
            for (var e = 0; e < elements; e++)
            {
                weights.Add(ReadVarint(primary, ref position));
            }
        }

        starts[entryCount] = weights.Count;

        var secondaryData = Inflate(reader);
        var secondary = new List<int>(weights.Count + contractionCount);
        position = 0;
        for (var i = 0; i < weights.Count; i++)
        {
            secondary.Add(ReadVarint(secondaryData, ref position));
        }

        var tertiaryData = Inflate(reader);
        if (tertiaryData.Length != weights.Count)
        {
            throw new InvalidDataException("The collation table has a tertiary section of the wrong length.");
        }

        var tertiary = new List<byte>(tertiaryData);

        var contractionData = Inflate(reader);
        var contractions = new int[contractionCount][];
        var contractionStarts = new int[contractionCount + 1];
        position = 0;
        for (var i = 0; i < contractionCount; i++)
        {
            var length = NextByte(contractionData, ref position);
            if (length < 2)
            {
                throw new InvalidDataException("The collation table has a contraction of less than two code points.");
            }

            var sequence = new int[length];
            for (var c = 0; c < length; c++)
            {
                sequence[c] = ReadVarint(contractionData, ref position);
                if (sequence[c] > MaxCodePoint)
                {
                    throw new InvalidDataException("The collation table has a contraction with an invalid code point.");
                }
            }

            contractions[i] = sequence;
            contractionStarts[i] = weights.Count;
            var elements = NextByte(contractionData, ref position);
            for (var e = 0; e < elements; e++)
            {
                weights.Add(ReadVarint(contractionData, ref position));
                secondary.Add(ReadVarint(contractionData, ref position));
                tertiary.Add(NextByte(contractionData, ref position));
            }
        }

        contractionStarts[contractionCount] = weights.Count;
        if (position != contractionData.Length)
        {
            throw new InvalidDataException("The collation table has data after its last contraction.");
        }

        return new DucetTable(
            version,
            contractionCount,
            codePoints,
            starts,
            weights.ToArray(),
            secondary.ToArray(),
            tertiary.ToArray(),
            rangeStarts,
            rangeEnds,
            rangeBases,
            contractions,
            contractionStarts
        );
    }

    // Ranges of the data file that share a base weight continue one another (UTS #10, 10.1.3: Tangut and its supplement count from U+17000,
    // the components from U+18800), so the offset of a code point is taken from the lowest start of the ranges with its base.
    private static int[] RangeOrigins(int[] starts, int[] bases)
    {
        var origins = new int[starts.Length];
        for (var i = 0; i < starts.Length; i++)
        {
            origins[i] = starts[i];
            for (var j = 0; j < starts.Length; j++)
            {
                if (bases[j] == bases[i] && starts[j] < origins[i])
                {
                    origins[i] = starts[j];
                }
            }
        }

        return origins;
    }

    // The contractions of a first code point, longest first, and a bit per code point that starts one (so a code point that starts none costs a bit test).
    private static (Dictionary<int, int[]> ByFirst, ulong[] Bits, int MaxLength) IndexContractions(int[][] contractions)
    {
        var groups = new Dictionary<int, List<int>>();
        var maxFirst = 0;
        var maxLength = 0;
        for (var i = 0; i < contractions.Length; i++)
        {
            var first = contractions[i][0];
            if (!groups.TryGetValue(first, out var list))
            {
                groups[first] = list = [];
            }

            list.Add(i);
            maxFirst = Math.Max(maxFirst, first);
            maxLength = Math.Max(maxLength, contractions[i].Length);
        }

        var bits = new ulong[(maxFirst >> 6) + 1];
        var byFirst = new Dictionary<int, int[]>(groups.Count);
        foreach (var group in groups)
        {
            bits[group.Key >> 6] |= 1UL << (group.Key & 63);
            var ids = group.Value;
            ids.Sort(
                (a, b) =>
                    contractions[b].Length != contractions[a].Length
                        ? contractions[b].Length.CompareTo(contractions[a].Length)
                        : a.CompareTo(b)
            );
            byFirst[group.Key] = ids.ToArray();
        }

        return (byFirst, bits, maxLength);
    }

    /// <summary>Tells whether a code point is the first of a contraction.</summary>
    /// <param name="codePoint">The code point.</param>
    /// <returns><see langword="true"/> when at least one contraction starts with it.</returns>
    public bool StartsContraction(int codePoint)
    {
        var word = codePoint >> 6;
        return (uint)word < (uint)_starterBits.Length && (_starterBits[word] & (1UL << (codePoint & 63))) != 0;
    }

    /// <summary>
    /// Finds the longest contraction that the text has at a position (UTS #10, S2.1.1), its code points next to each other.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="position">The index of the first code point, which starts a contraction (<see cref="StartsContraction"/>).</param>
    /// <param name="firstCodePoint">The code point at <paramref name="position"/>.</param>
    /// <param name="length">The number of UTF-16 units the contraction covers.</param>
    /// <param name="start">The index of the first element.</param>
    /// <param name="end">The index after the last element.</param>
    /// <returns><see langword="false"/> when no contraction starts here.</returns>
    public bool TryMatchContiguous(
        ReadOnlySpan<char> text,
        int position,
        int firstCodePoint,
        out int length,
        out int start,
        out int end
    )
    {
        if (_contractionsByFirst.TryGetValue(firstCodePoint, out var candidates))
        {
            foreach (var id in candidates)
            {
                var sequence = _contractions[id];
                var at = position;
                var matched = true;
                for (var i = 0; i < sequence.Length && matched; i++)
                {
                    matched = at < text.Length && ReadCodePoint(text, ref at) == sequence[i];
                }

                if (matched)
                {
                    length = at - position;
                    start = _contractionStarts[id];
                    end = _contractionStarts[id + 1];
                    return true;
                }
            }
        }

        length = 0;
        start = 0;
        end = 0;
        return false;
    }

    /// <summary>Finds the contraction of exactly the given code points.</summary>
    /// <param name="sequence">The code points.</param>
    /// <param name="start">The index of the first element.</param>
    /// <param name="end">The index after the last element.</param>
    /// <returns><see langword="false"/> when the sequence is no contraction.</returns>
    public bool TryGetContraction(ReadOnlySpan<int> sequence, out int start, out int end)
    {
        if (sequence.Length >= 2 && _contractionsByFirst.TryGetValue(sequence[0], out var candidates))
        {
            foreach (var id in candidates)
            {
                if (sequence.SequenceEqual(_contractions[id]))
                {
                    start = _contractionStarts[id];
                    end = _contractionStarts[id + 1];
                    return true;
                }
            }
        }

        start = 0;
        end = 0;
        return false;
    }

    /// <summary>Tells whether a contraction is longer than the given code points and starts with them, so that a further mark may extend it.</summary>
    /// <param name="prefix">The code points.</param>
    /// <returns><see langword="true"/> when a longer contraction starts with <paramref name="prefix"/>.</returns>
    public bool HasLongerContraction(ReadOnlySpan<int> prefix)
    {
        if (_contractionsByFirst.TryGetValue(prefix[0], out var candidates))
        {
            foreach (var id in candidates)
            {
                var sequence = _contractions[id];
                if (sequence.Length > prefix.Length && prefix.SequenceEqual(sequence.AsSpan(0, prefix.Length)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static int ReadCodePoint(ReadOnlySpan<char> text, ref int index)
    {
        int codePoint = text[index++];
        if (char.IsHighSurrogate((char)codePoint) && index < text.Length && char.IsLowSurrogate(text[index]))
        {
            codePoint = char.ConvertToUtf32((char)codePoint, text[index++]);
        }

        return codePoint;
    }

    private static byte[] Inflate(BinaryReader reader)
    {
        var rawLength = reader.ReadInt32();
        var packedLength = reader.ReadInt32();
        if (rawLength is < 0 or > MaxSectionLength || packedLength is < 0 or > MaxSectionLength)
        {
            throw new InvalidDataException("The collation table has an invalid section length.");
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
                throw new InvalidDataException("The collation table section is shorter than its header says.");
            }

            read += step;
        }

        return raw;
    }

    private static byte NextByte(byte[] data, ref int position)
    {
        if (position >= data.Length)
        {
            throw new InvalidDataException("The collation table section ends inside an entry.");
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
                throw new InvalidDataException("The collation table holds an oversized number.");
            }
        }
    }
}
