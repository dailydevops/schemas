// Generates the embedded canonical decomposition table of the Unicode collation (#2584) from UnicodeData.txt.
//
//   dotnet run scripts/generate-nfd.cs -- <UnicodeData.txt> <output Nfd.bin>
//
// The input is pinned: https://www.unicode.org/Public/18.0.0/ucd/UnicodeData.txt (tests/conformance/suites/ucd.json). The format is
// described in src/NetEvolve.Schemas.XPath/Collations/Uca/README.md. The Hangul syllables are not stored (algorithmic). The program
// prints the SHA-256 of the two uncompressed sections; the unit tests pin that value.
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

if (args.Length != 2)
{
    Console.Error.WriteLine("usage: generate-nfd <UnicodeData.txt> <Nfd.bin>");
    return 2;
}

var mappings = new SortedDictionary<int, int[]>();
var classes = new SortedDictionary<int, int>();
foreach (var line in File.ReadLines(args[0], Encoding.UTF8))
{
    var fields = line.Split(';');
    if (fields.Length < 6)
    {
        continue;
    }

    // The ranges (Han, Hangul, private use) have neither a mapping nor a combining class.
    var codePoint = Hex(fields[0]);
    var combining = int.Parse(fields[3], CultureInfo.InvariantCulture);
    if (combining != 0)
    {
        classes[codePoint] = combining;
    }

    // A decomposition with a <tag> is a compatibility mapping.
    if (fields[5].Length > 0 && fields[5][0] != '<')
    {
        mappings[codePoint] = fields[5].Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Hex).ToArray();
    }
}

var full = new SortedDictionary<int, int[]>();
foreach (var (codePoint, _) in mappings)
{
    full[codePoint] = Expand(codePoint).ToArray();
}

var decompositions = new MemoryStream();
var previous = 0;
foreach (var (codePoint, target) in full)
{
    Varint(decompositions, codePoint - previous);
    previous = codePoint;
    decompositions.WriteByte((byte)target.Length);
    foreach (var item in target)
    {
        Varint(decompositions, item);
    }
}

var combiningClasses = new MemoryStream();
previous = 0;
foreach (var (codePoint, value) in classes)
{
    Varint(combiningClasses, codePoint - previous);
    previous = codePoint;
    combiningClasses.WriteByte((byte)value);
}

using var output = new MemoryStream();
using (var writer = new BinaryWriter(output, Encoding.ASCII, leaveOpen: true))
{
    writer.Write("NFD1"u8.ToArray());
    writer.Write((byte)1);
    writer.Write((byte)18);
    writer.Write((byte)0);
    writer.Write((byte)0);
    writer.Write(full.Count);
    writer.Write(classes.Count);
    foreach (var section in new[] { decompositions, combiningClasses })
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
Console.WriteLine($"decompositions {full.Count}, combining classes {classes.Count}, file {output.Length} bytes");
Console.WriteLine(
    "sha256 " + Convert.ToHexString(SHA256.HashData([.. decompositions.ToArray(), .. combiningClasses.ToArray()]))
);
return 0;

IEnumerable<int> Expand(int codePoint) =>
    mappings.TryGetValue(codePoint, out var target) ? target.SelectMany(Expand) : [codePoint];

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
