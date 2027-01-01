namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations.Uca;

using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary>
/// The embedded DUCET table (UTS #10, allkeys.txt 18.0.0): the compact format, its size budget, the lazy load, and the lookup of the
/// collation elements of a code point.
/// </summary>
public class DucetTableTests
{
    // SHA-256 of the four uncompressed sections as the generator (scripts/generate-ducet.cs) prints it: a change of the data or the format shows here.
    private const string SectionsSha256 = "67F93594A4633D45053E15F0C78F02DAA7A3B27D186AD0BBE539854848284608";

    private const int FileBudget = 100_000;
    private const int PrimarySectionBudget = 70_000;

    [Test]
    public async Task Shared_IsTheUnicode18Table()
    {
        var table = DucetTable.Shared;

        await Assert.That(table.Version).IsEqualTo("18.0.0");
        await Assert.That(table.EntryCount).IsEqualTo(39493);
        await Assert.That(table.ContractionCount).IsEqualTo(974);
        await Assert.That(DucetTable.Shared).IsSameReferenceAs(table);
    }

    [Test]
    public async Task Resource_FitsTheSizeBudgetAndHoldsTheSections()
    {
        var (length, magic, version, primaryPacked, hash, consumed) = InspectResource();

        await Assert.That(length).IsLessThanOrEqualTo(FileBudget);
        await Assert.That(magic).IsEqualTo("DUCT");
        await Assert.That(version).IsEqualTo((byte)1);
        await Assert.That(primaryPacked).IsLessThanOrEqualTo(PrimarySectionBudget);
        await Assert.That(consumed).IsEqualTo(length);
        await Assert.That(hash).IsEqualTo(SectionsSha256);
    }

    [Test]
    [Arguments(0x0061, 0x0041)]
    [Arguments(0x03B1, 0x0391)]
    [Arguments(0x0430, 0x0410)]
    public async Task TryGetElements_CaseVariantsShareThePrimaryWeight(int lower, int upper)
    {
        var table = DucetTable.Shared;

        await Assert.That(table.TryGetElements(lower, out var lowerStart, out var lowerEnd)).IsTrue();
        await Assert.That(table.TryGetElements(upper, out var upperStart, out var upperEnd)).IsTrue();
        await Assert.That(lowerEnd - lowerStart).IsEqualTo(1);
        await Assert.That(upperEnd - upperStart).IsEqualTo(1);
        await Assert.That(table.PrimaryAt(lowerStart)).IsEqualTo(table.PrimaryAt(upperStart));
        await Assert.That(table.PrimaryAt(lowerStart)).IsNotEqualTo(0);
    }

    [Test]
    public async Task SecondaryAndTertiaryAt_CaseIsATertiaryDifferenceAndAccentsASecondaryOne()
    {
        var table = DucetTable.Shared;
        _ = table.TryGetElements('a', out var lower, out _);
        _ = table.TryGetElements('A', out var upper, out _);
        _ = table.TryGetElements('é', out var accented, out _);
        _ = table.TryGetElements(0x0301, out var acute, out _);

        await Assert.That(table.SecondaryAt(lower)).IsEqualTo(table.SecondaryAt(upper));
        await Assert.That(table.TertiaryAt(lower)).IsLessThan(table.TertiaryAt(upper));
        await Assert.That(table.SecondaryAt(lower)).IsNotEqualTo(0);
        await Assert.That(table.SecondaryAt(accented + 1)).IsEqualTo(table.SecondaryAt(acute));
        await Assert.That(table.SecondaryAt(acute)).IsGreaterThan(table.SecondaryAt(lower));
    }

    [Test]
    public async Task TryGetElements_ScriptsFollowTheDucetOrder()
    {
        var table = DucetTable.Shared;
        _ = table.TryGetElements('a', out var latin, out _);
        _ = table.TryGetElements('α', out var greek, out _);
        _ = table.TryGetElements('а', out var cyrillic, out _);

        await Assert.That(table.PrimaryAt(latin)).IsLessThan(table.PrimaryAt(greek));
        await Assert.That(table.PrimaryAt(greek)).IsLessThan(table.PrimaryAt(cyrillic));
    }

    [Test]
    public async Task TryGetElements_PrecomposedLetterIsTheBaseLetterAndAnIgnorableMark()
    {
        var table = DucetTable.Shared;

        await Assert.That(table.TryGetElements('é', out var start, out var end)).IsTrue();
        _ = table.TryGetElements('e', out var baseStart, out _);

        await Assert.That(end - start).IsEqualTo(2);
        await Assert.That(table.PrimaryAt(start)).IsEqualTo(table.PrimaryAt(baseStart));
        await Assert.That(table.PrimaryAt(start + 1)).IsEqualTo(0);
    }

    [Test]
    public async Task TryGetElements_SpaceIsVariableAndTheAcuteAccentIsIgnorableAtThePrimaryLevel()
    {
        var table = DucetTable.Shared;

        _ = table.TryGetElements(' ', out var space, out _);
        _ = table.TryGetElements(0x0301, out var acute, out _);
        _ = table.TryGetElements('a', out var letter, out _);

        await Assert.That(table.IsVariableAt(space)).IsTrue();
        await Assert.That(table.IsVariableAt(letter)).IsFalse();
        await Assert.That(table.PrimaryAt(acute)).IsEqualTo(0);
        await Assert.That(table.PrimaryAt(space)).IsGreaterThan(0);
    }

    [Test]
    [Arguments(0x0378)]
    [Arguments(0x10FFFF)]
    [Arguments(0x4E00)]
    [Arguments(0xD800)]
    public async Task TryGetElements_CodePointWithoutEntry_IsFalse(int codePoint) =>
        await Assert.That(DucetTable.Shared.TryGetElements(codePoint, out _, out _)).IsFalse();

    [Test]
    [Arguments(0x4E00, 0xFB40, 0x8000 | 0x4E00)]
    [Arguments(0x9FFF, 0xFB41, 0x8000 | 0x1FFF)]
    [Arguments(0xFA0E, 0xFB41, 0x8000 | 0x7A0E)]
    [Arguments(0x3400, 0xFB80, 0x8000 | 0x3400)]
    [Arguments(0x4DBF, 0xFB80, 0x8000 | 0x4DBF)]
    [Arguments(0x20000, 0xFB80 + 4, 0x8000 | 0x0000)]
    [Arguments(0x2EBF0, 0xFB80 + 5, 0x8000 | 0x6BF0)]
    [Arguments(0x31350, 0xFB80 + 6, 0x8000 | 0x1350)]
    [Arguments(0x33479, 0xFB80 + 6, 0x8000 | 0x3479)]
    [Arguments(0x3347A, 0xFBC0 + 6, 0x8000 | 0x347A)]
    [Arguments(0x4DC0, 0xFBC0, 0x8000 | 0x4DC0)]
    [Arguments(0xFA10, 0xFBC1, 0x8000 | 0x7A10)]
    [Arguments(0x10FFFF, 0xFBC0 + 0x21, 0x8000 | 0x7FFF)]
    [Arguments(0x17000, 0xFB00, 0x8000)]
    [Arguments(0x187FF, 0xFB00, 0x8000 | 0x17FF)]
    [Arguments(0x18800, 0xFB01, 0x8000)]
    [Arguments(0x3D000, 0xFB05, 0x8000)]
    public async Task GetImplicit_FollowsTheImplicitWeightRules(int codePoint, int first, int second)
    {
        DucetTable.Shared.GetImplicit(codePoint, out var a, out var b);

        await Assert.That(a).IsEqualTo(first);
        await Assert.That(b).IsEqualTo(second);
    }

    [Test]
    public async Task Load_WrongMagic_IsInvalidData()
    {
        var bytes = ReadResource();
        bytes[0] = (byte)'X';

        await Assert.That(() => DucetTable.Load(new MemoryStream(bytes))).Throws<InvalidDataException>();
    }

    [Test]
    public async Task Load_UnknownFormatVersion_IsInvalidData()
    {
        var bytes = ReadResource();
        bytes[4] = 99;

        await Assert.That(() => DucetTable.Load(new MemoryStream(bytes))).Throws<InvalidDataException>();
    }

    [Test]
    public async Task Load_TruncatedData_IsInvalidData()
    {
        var bytes = ReadResource();

        await Assert
            .That(() => DucetTable.Load(new MemoryStream(bytes, 0, bytes.Length / 2)))
            .Throws<InvalidDataException>();
        await Assert.That(() => DucetTable.Load(new MemoryStream(bytes, 0, 3))).Throws<InvalidDataException>();
    }

    [Test]
    [Arguments(-1)]
    [Arguments(int.MaxValue)]
    public async Task Load_InvalidSectionLength_IsInvalidData(int rawLength)
    {
        var bytes = ReadResource();
        BitConverter.GetBytes(rawLength).CopyTo(bytes, PrimarySectionOffset(bytes));

        await Assert.That(() => DucetTable.Load(new MemoryStream(bytes))).Throws<InvalidDataException>();
    }

    [Test]
    public async Task Load_SectionShorterThanItsHeaderSays_IsInvalidData()
    {
        var bytes = ReadResource();
        var offset = PrimarySectionOffset(bytes);
        BitConverter.GetBytes(BitConverter.ToInt32(bytes, offset) + 100).CopyTo(bytes, offset);

        await Assert.That(() => DucetTable.Load(new MemoryStream(bytes))).Throws<InvalidDataException>();
    }

    [Test]
    public async Task Load_SectionThatEndsInsideAnEntry_IsInvalidData()
    {
        var bytes = ReadResource();
        BitConverter.GetBytes(1000).CopyTo(bytes, PrimarySectionOffset(bytes));

        await Assert.That(() => DucetTable.Load(new MemoryStream(bytes))).Throws<InvalidDataException>();
    }

    [Test]
    [Arguments(1)]
    [Arguments(-1)]
    public async Task Load_ContractionCountThatDiffersFromTheSection_IsInvalidData(int difference)
    {
        var bytes = ReadResource();
        const int CountOffset = 12;
        BitConverter.GetBytes(BitConverter.ToInt32(bytes, CountOffset) + difference).CopyTo(bytes, CountOffset);

        await Assert.That(() => DucetTable.Load(new MemoryStream(bytes))).Throws<InvalidDataException>();
    }

    [Test]
    public async Task Contractions_AreReadWithTheirElements()
    {
        var table = DucetTable.Shared;

        await Assert.That(table.MaxContractionLength).IsEqualTo(3);
        await Assert.That(table.StartsContraction(0x0438)).IsTrue();
        await Assert.That(table.StartsContraction(0x1611E)).IsTrue();
        await Assert.That(table.StartsContraction('a')).IsFalse();
        await Assert.That(table.StartsContraction(0x10FFFF)).IsFalse();
        await Assert.That(table.TryGetContraction([0x0438, 0x0306], out var start, out var end)).IsTrue();
        await Assert.That(end - start).IsEqualTo(1);
        await Assert.That(table.PrimaryAt(start)).IsEqualTo(table.FirstPrimary(0x0439));
        await Assert.That(table.TryGetContraction([0x0438, 0x0301], out _, out _)).IsFalse();
        await Assert.That(table.TryGetContraction([0x0438], out _, out _)).IsFalse();
        await Assert.That(table.HasLongerContraction([0x1611E, 0x1611E])).IsTrue();
        await Assert.That(table.HasLongerContraction([0x0438, 0x0306])).IsFalse();
    }

    [Test]
    public async Task Load_NullStream_IsArgumentNullException() =>
        await Assert.That(() => DucetTable.Load(null!)).Throws<ArgumentNullException>();

    private static (
        long Length,
        string Magic,
        byte Version,
        int PrimaryPacked,
        string Hash,
        long Consumed
    ) InspectResource()
    {
        using var stream = OpenResource();
        using var reader = new BinaryReader(stream);
        var magic = System.Text.Encoding.ASCII.GetString(reader.ReadBytes(4));
        var version = reader.ReadByte();
        stream.Seek(3 + 4 + 4, SeekOrigin.Current);
        var ranges = reader.ReadUInt16();
        stream.Seek(ranges * 10L, SeekOrigin.Current);

        using var all = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var primaryPacked = 0;
        for (var section = 0; section < 4; section++)
        {
            var rawLength = reader.ReadInt32();
            var packedLength = reader.ReadInt32();
            var packed = reader.ReadBytes(packedLength);
            primaryPacked = section == 0 ? packedLength : primaryPacked;

            using var inflated = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress);
            var raw = new byte[rawLength];
            var read = 0;
            while (read < rawLength)
            {
                var step = inflated.Read(raw, read, rawLength - read);
                read += step == 0 ? throw new InvalidDataException("short section") : step;
            }

            all.AppendData(raw);
        }

        return (
            stream.Length,
            magic,
            version,
            primaryPacked,
            Convert.ToHexString(all.GetHashAndReset()),
            stream.Position
        );
    }

    // The header is the magic, the format version, the Unicode version, two counts, and the number of implicit ranges with their ranges.
    private static int PrimarySectionOffset(byte[] bytes) =>
        4 + 1 + 3 + 4 + 4 + 2 + (BitConverter.ToUInt16(bytes, 16) * 10);

    private static Stream OpenResource() =>
        typeof(DucetTable).Assembly.GetManifestResourceStream(DucetTable.ResourceName)
        ?? throw new InvalidOperationException("The DUCET resource is missing.");

    private static byte[] ReadResource()
    {
        using var stream = OpenResource();
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
