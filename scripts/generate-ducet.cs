// Generates the embedded DUCET table of the Unicode collation (#55) from allkeys.txt.
//
//   dotnet run scripts/generate-ducet.cs -- <allkeys.txt> <output Ducet.bin>
//
// The input is pinned: https://www.unicode.org/Public/UCA/18.0.0/allkeys.txt. The format is described in
// src/NetEvolve.Schemas.XPath/Collations/Uca/README.md. The program prints the SHA-256 of the four uncompressed sections; the unit tests
// pin that value, so a change of the data or of the format is visible in review.
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Ce = (bool Variable, int Primary, int Secondary, int Tertiary);

if (args.Length != 2)
{
    Console.Error.WriteLine("usage: generate-ducet <allkeys.txt> <Ducet.bin>");
    return 2;
}

var entries = new SortedDictionary<int, List<Ce>>();
var contractions = new List<(int[] CodePoints, List<Ce> Elements)>();
var ranges = new List<(int Start, int End, int Base)>();
var version = new[] { 0, 0, 0 };
var element = new Regex(
    @"\[([.*])([0-9A-F]{4,5})\.([0-9A-F]{4})\.([0-9A-F]{4})(?:\.[0-9A-F]{4,5})?\]",
    RegexOptions.CultureInvariant
);

foreach (var raw in File.ReadLines(args[0], Encoding.UTF8))
{
    if (raw.Length == 0 || raw[0] == '#')
    {
        continue;
    }

    if (raw.StartsWith("@version", StringComparison.Ordinal))
    {
        var parts = raw[8..].Trim().Split('.');
        version =
        [
            int.Parse(parts[0], CultureInfo.InvariantCulture),
            int.Parse(parts[1], CultureInfo.InvariantCulture),
            int.Parse(parts[2], CultureInfo.InvariantCulture),
        ];
        continue;
    }

    if (raw.StartsWith("@implicitweights", StringComparison.Ordinal))
    {
        var body = raw[16..].Split('#')[0].Trim();
        var halves = body.Split(';');
        var span = halves[0].Trim().Split("..");
        ranges.Add((Hex(span[0]), Hex(span[1]), Hex(halves[1])));
        continue;
    }

    if (raw[0] == '@')
    {
        continue;
    }

    var line = raw.Split('#')[0];
    var sides = line.Split(';');
    var codePoints = sides[0].Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Hex).ToArray();
    var elements = element
        .Matches(sides[1])
        .Select(m => new Ce(
            m.Groups[1].Value == "*",
            Hex(m.Groups[2].Value),
            Hex(m.Groups[3].Value),
            Hex(m.Groups[4].Value)
        ))
        .ToList();

    if (codePoints.Length == 1)
    {
        entries.Add(codePoints[0], elements);
    }
    else
    {
        contractions.Add((codePoints, elements));
    }
}

contractions.Sort((a, b) => a.CodePoints.AsSpan().SequenceCompareTo(b.CodePoints));

var primary = new MemoryStream();
var secondary = new MemoryStream();
var tertiary = new MemoryStream();
var contraction = new MemoryStream();
var previous = 0;
foreach (var (codePoint, elements) in entries)
{
    Varint(primary, codePoint - previous);
    previous = codePoint;
    primary.WriteByte((byte)elements.Count);
    foreach (var ce in elements)
    {
        Varint(primary, (ce.Primary << 1) | (ce.Variable ? 1 : 0));
        Varint(secondary, ce.Secondary);
        tertiary.WriteByte((byte)ce.Tertiary);
    }
}

foreach (var (codePoints, elements) in contractions)
{
    contraction.WriteByte((byte)codePoints.Length);
    foreach (var codePoint in codePoints)
    {
        Varint(contraction, codePoint);
    }

    contraction.WriteByte((byte)elements.Count);
    foreach (var ce in elements)
    {
        Varint(contraction, (ce.Primary << 1) | (ce.Variable ? 1 : 0));
        Varint(contraction, ce.Secondary);
        contraction.WriteByte((byte)ce.Tertiary);
    }
}

using var output = new MemoryStream();
using (var writer = new BinaryWriter(output, Encoding.ASCII, leaveOpen: true))
{
    writer.Write("DUCT"u8);
    writer.Write((byte)1);
    writer.Write((byte)version[0]);
    writer.Write((byte)version[1]);
    writer.Write((byte)version[2]);
    writer.Write(entries.Count);
    writer.Write(contractions.Count);
    writer.Write((ushort)ranges.Count);
    foreach (var (start, end, baseWeight) in ranges)
    {
        writer.Write(start);
        writer.Write(end);
        writer.Write((ushort)baseWeight);
    }

    foreach (var section in new[] { primary, secondary, tertiary, contraction })
    {
        var rawBytes = section.ToArray();
        using var packed = new MemoryStream();
        using (var deflate = new DeflateStream(packed, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            deflate.Write(rawBytes);
        }

        writer.Write(rawBytes.Length);
        writer.Write((int)packed.Length);
        writer.Write(packed.ToArray());
        Console.WriteLine($"section: raw {rawBytes.Length}, packed {packed.Length}");
    }
}

File.WriteAllBytes(args[1], output.ToArray());
var all = primary
    .ToArray()
    .Concat(secondary.ToArray())
    .Concat(tertiary.ToArray())
    .Concat(contraction.ToArray())
    .ToArray();
Console.WriteLine(
    $"version {version[0]}.{version[1]}.{version[2]}, entries {entries.Count}, contractions {contractions.Count}, file {output.Length} bytes"
);
Console.WriteLine("sha256 " + Convert.ToHexString(SHA256.HashData(all)));
return 0;

static int Hex(string value) => int.Parse(value.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

static void Varint(Stream stream, int value)
{
    var rest = (uint)value;
    while (rest >= 0x80)
    {
        stream.WriteByte((byte)(rest | 0x80));
        rest >>= 7;
    }

    stream.WriteByte((byte)rest);
}
