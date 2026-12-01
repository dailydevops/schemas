namespace NetEvolve.Schemas.Xml.Tests.Unit.Text.Unicode;

using System.Text;
using NetEvolve.Schemas.Xml.Text.Unicode;

public class UnicodeTables31Tests
{
    private const int MaxReported = 10;

    [Test]
    public async Task UnicodeDataFixture_MatchesTheUnicodeOrgFile(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var bytes = await File.ReadAllBytesAsync(Fixture("UnicodeData-3.1.0.txt"), cancellationToken);

        await Assert
            .That(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)))
            .IsEqualTo("8E57884DA0DA3A66782B8A6332A601FCCBCAE9ED0060E12501ACA02FA56FFECD");
    }

    [Test]
    public async Task Version_IsUnicode31() => await Assert.That(UnicodeTables31.Version).IsEqualTo("3.1.0");

    [Test]
    public async Task CategoryRuns_EveryCodePoint_MatchUnicodeData31(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var expected = UcdData.ParseCategories(
            await File.ReadAllLinesAsync(Fixture("UnicodeData-3.1.0.txt"), cancellationToken)
        );
        var actual = new byte[UcdData.CodePointCount];
        var next = 0;
        for (var i = 0; i < UnicodeTables31.CategoryRunCount; i++)
        {
            var category = UnicodeTables31.GetCategoryRun(i, out var first, out var last);
            if (first != next)
            {
                throw new InvalidOperationException($"Run {i} starts at U+{first:X4}, expected U+{next:X4}.");
            }

            Array.Fill(actual, (byte)category, first, last - first + 1);
            next = last + 1;
        }

        var failures = new List<string>();
        for (var cp = 0; cp < UcdData.CodePointCount && failures.Count < MaxReported; cp++)
        {
            if (actual[cp] != expected[cp])
            {
                failures.Add($"U+{cp:X4}");
            }
        }

        await Assert.That(next).IsEqualTo(UcdData.CodePointCount);
        await Assert.That(string.Join(", ", failures)).IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments(0x0220, "Cn")]
    [Arguments(0x0041, "Lu")]
    [Arguments(0x20000, "Lo")]
    public async Task CategoryRuns_KnownCodePoints_ReturnCategory(int codePoint, string expected)
    {
        for (var i = 0; i < UnicodeTables31.CategoryRunCount; i++)
        {
            var category = UnicodeTables31.GetCategoryRun(i, out var first, out var last);
            if (codePoint >= first && codePoint <= last)
            {
                await Assert.That(category.ToString()).IsEqualTo(expected);
                return;
            }
        }

        throw new InvalidOperationException("No run covers the code point.");
    }

    [Test]
    public async Task FindBlock_EveryBlockName_ResolvesToExactlyItsRanges(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (blocks, _) = UcdData.ParseBlocks(
            await File.ReadAllLinesAsync(Fixture("Blocks-3.1.txt"), cancellationToken)
        );
        var expectedByName = new Dictionary<string, List<(int First, int Last)>>(StringComparer.Ordinal);
        foreach (var (first, last, name) in blocks)
        {
            var key = UcdData.Normalize(name);
            if (!expectedByName.TryGetValue(key, out var ranges))
            {
                expectedByName[key] = ranges = [];
            }

            ranges.Add((first, last));
        }

        var failures = new List<string>();
        foreach (var (name, ranges) in expectedByName)
        {
            var actual = new List<(int, int)>();
            for (var row = UnicodeTables31.FindBlock(name.AsSpan()); UnicodeTables31.IsBlockRow(row); )
            {
                row = UnicodeTables31.GetBlockRange(row, out var first, out var last);
                actual.Add((first, last));
            }

            if (!ranges.ConvertAll(r => (r.First, r.Last)).SequenceEqual(actual))
            {
                failures.Add(name);
            }
        }

        await Assert.That(string.Join(", ", failures)).IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments("Tagalog")]
    [Arguments("GreekandCoptic")]
    [Arguments("CyrillicSupplementary")]
    [Arguments("")]
    public async Task FindBlock_NamesAfterUnicode31_AreUnknown(string name) =>
        await Assert.That(UnicodeTables31.FindBlock(name.AsSpan())).IsEqualTo(UnicodeTables.NoBlock);

    [Test]
    public async Task CommittedTables_AreReproducibleFromThePinnedFixtures(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var categories = UcdData.ParseCategories(
            await File.ReadAllLinesAsync(Fixture("UnicodeData-3.1.0.txt"), cancellationToken)
        );
        var (blocks, _) = UcdData.ParseBlocks(
            await File.ReadAllLinesAsync(Fixture("Blocks-3.1.txt"), cancellationToken)
        );
        var generated = UnicodeTableGenerator.GenerateLegacy(categories, blocks);
        var path = UnicodeTableGenerator.LegacyCommittedPath();
        if (Environment.GetEnvironmentVariable(UnicodeTableGenerator.RegenerateVariable) is { Length: > 0 })
        {
            await File.WriteAllTextAsync(path, generated, new UTF8Encoding(false), cancellationToken);
        }

        var committed = (await File.ReadAllTextAsync(path, cancellationToken)).Replace(
            "\r\n",
            "\n",
            StringComparison.Ordinal
        );

        await Assert.That(committed).IsEqualTo(generated);
    }

    private static string Fixture(string file) =>
        Path.Combine(
            UcdData.RepositoryRoot(),
            "tests",
            "NetEvolve.Schemas.Xml.Tests.Unit",
            "Text",
            "Unicode",
            "Fixtures",
            file
        );
}
