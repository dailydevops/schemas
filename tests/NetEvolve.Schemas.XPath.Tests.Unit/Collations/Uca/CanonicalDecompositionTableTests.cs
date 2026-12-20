namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations.Uca;

using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary>The embedded canonical decomposition table (UnicodeData.txt 18.0.0): the format and the size budget.</summary>
public class CanonicalDecompositionTableTests
{
    // SHA-256 of the two uncompressed sections as the generator (scripts/generate-nfd.cs) prints it.
    private const string SectionsSha256 = "77FB7FE5DEFC8B9225216224068BB96A1DD75EACB7F125BD4FF33E324573AFD0";

    private const int FileBudget = 10_000;

    [Test]
    public async Task Resource_HoldsTheUnicode18SectionsWithinTheBudget(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var stream = typeof(DucetTable).Assembly.GetManifestResourceStream(CanonicalDecomposition.ResourceName)!;
        await Assert.That(stream).IsNotNull();
        await Assert.That(stream.Length).IsLessThanOrEqualTo(FileBudget);

        using var reader = new BinaryReader(stream);
        await Assert.That(Encoding.ASCII.GetString(reader.ReadBytes(4))).IsEqualTo("NFD1");
        await Assert.That(reader.ReadByte()).IsEqualTo((byte)1);
        await Assert
            .That(new[] { reader.ReadByte(), reader.ReadByte(), reader.ReadByte() })
            .IsEquivalentTo(new byte[] { 18, 0, 0 });
        await Assert.That(reader.ReadInt32()).IsEqualTo(2081);
        await Assert.That(reader.ReadInt32()).IsEqualTo(1002);

        var raw = new MemoryStream();
        for (var section = 0; section < 2; section++)
        {
            var rawLength = reader.ReadInt32();
            var packed = reader.ReadBytes(reader.ReadInt32());
            using var deflate = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress);
            await deflate.CopyToAsync(raw, cancellationToken);
            await Assert.That(raw.Length).IsGreaterThanOrEqualTo(rawLength);
        }

        await Assert.That(Convert.ToHexString(SHA256.HashData(raw.ToArray()))).IsEqualTo(SectionsSha256);
        await Assert.That(stream.Position).IsEqualTo(stream.Length);
    }
}
