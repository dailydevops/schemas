namespace NetEvolve.Schemas.Xml.Tests.Unit.Text.Unicode;

using System.Text;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.Xml.Text.Unicode;

public class UnicodeTablesTests
{
    private const int MaxReported = 10;

    private static async Task AssertNoMismatch(List<string> failures) =>
        await Assert.That(string.Join(", ", failures)).IsEqualTo(string.Empty);

    [Test]
    public async Task GetCategory_EveryCodePoint_MatchesPinnedUnicodeData(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ucd = await UcdData.GetAsync(cancellationToken);
        var failures = new List<string>();
        for (var cp = 0; cp < UcdData.CodePointCount && failures.Count < MaxReported; cp++)
        {
            if ((byte)UnicodeTables.GetCategory(cp) != ucd.Categories[cp])
            {
                failures.Add($"U+{cp:X4}");
            }
        }

        await AssertNoMismatch(failures);
    }

    [Test]
    public async Task GetScript_EveryCodePoint_MatchesPinnedScripts(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ucd = await UcdData.GetAsync(cancellationToken);
        var failures = new List<string>();
        for (var cp = 0; cp < UcdData.CodePointCount && failures.Count < MaxReported; cp++)
        {
            if (UnicodeTables.GetScript(cp) != ucd.ScriptOfCodePoint[cp])
            {
                failures.Add($"U+{cp:X4}");
            }
        }

        await AssertNoMismatch(failures);
    }

    [Test]
    public async Task GetScriptName_EveryScript_MatchesPinnedAliases(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ucd = await UcdData.GetAsync(cancellationToken);
        var failures = new List<string>();
        for (var i = 0; i < ucd.Scripts.Count; i++)
        {
            if (!string.Equals(UnicodeTables.GetScriptName(i), ucd.Scripts[i][1], StringComparison.Ordinal))
            {
                failures.Add(ucd.Scripts[i][1]);
            }
        }

        await AssertNoMismatch(failures);
    }

    [Test]
    public async Task FindScript_EveryLongShortAndOtherName_ResolvesToItsScript(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ucd = await UcdData.GetAsync(cancellationToken);
        var failures = new List<string>();
        for (var i = 0; i < ucd.Scripts.Count; i++)
        {
            foreach (var name in ucd.Scripts[i])
            {
                if (UnicodeTables.FindScript(name) != i)
                {
                    failures.Add(name);
                }
            }
        }

        await AssertNoMismatch(failures);
    }

    [Test]
    [Arguments("greek")]
    [Arguments("GREEK")]
    [Arguments("grek")]
    [Arguments("")]
    [Arguments("Greek ")]
    [Arguments("Old Italic")]
    [Arguments("BadScriptName")]
    public async Task FindScript_NameThatIsNotExact_IsNotFound(string name) =>
        await Assert.That(UnicodeTables.FindScript(name)).IsEqualTo(UnicodeTables.NoScript);

    [Test]
    [Arguments(0x3B1, "Greek")]
    [Arguments(0x1F00, "Greek")]
    [Arguments(0x10300, "Old_Italic")]
    [Arguments(0x61, "Latin")]
    [Arguments(0x31, "Common")]
    [Arguments(0x301, "Inherited")]
    [Arguments(0x378, "Unknown")]
    [Arguments(0x2C80, "Coptic")]
    public async Task GetScriptName_OfACodePoint_IsTheLongName(int codePoint, string expected) =>
        await Assert.That(UnicodeTables.GetScriptName(UnicodeTables.GetScript(codePoint))).IsEqualTo(expected);

    [Test]
    public async Task ScriptRanges_OfAScript_CoverExactlyItsCodePoints()
    {
        var ranges = UnicodeTables.ScriptRanges(UnicodeTables.FindScript("Greek"));

        await Assert.That(ranges.Length % 2).IsEqualTo(0);
        var count = 0;
        for (var i = 0; i < ranges.Length; i += 2)
        {
            for (var cp = ranges[i]; cp <= ranges[i + 1]; cp++)
            {
                count++;
                await Assert.That(UnicodeTables.GetScriptName(UnicodeTables.GetScript(cp))).IsEqualTo("Greek");
            }
        }

        var all = 0;
        for (var cp = 0; cp < UcdData.CodePointCount; cp++)
        {
            if (UnicodeTables.GetScript(cp) == UnicodeTables.FindScript("Greek"))
            {
                all++;
            }
        }

        await Assert.That(count).IsEqualTo(all);
        await Assert.That(UnicodeTables.ScriptRanges(UnicodeTables.FindScript("Hrkt"))).IsEmpty();
    }

    [Test]
    public async Task GetBlock_EveryCodePoint_MatchesPinnedBlocks(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ucd = await UcdData.GetAsync(cancellationToken);
        var failures = new List<string>();
        for (var cp = 0; cp < UcdData.CodePointCount && failures.Count < MaxReported; cp++)
        {
            if (UnicodeTables.GetBlock(cp) != ucd.BlockOfCodePoint[cp])
            {
                failures.Add($"U+{cp:X4}");
            }
        }

        await AssertNoMismatch(failures);
    }

    [Test]
    public async Task GetBlockName_EveryBlock_MatchesPinnedBlocks(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ucd = await UcdData.GetAsync(cancellationToken);
        var failures = new List<string>();
        for (var i = 0; i < ucd.Blocks.Count; i++)
        {
            if (!string.Equals(UnicodeTables.GetBlockName(i), ucd.Blocks[i].Name, StringComparison.Ordinal))
            {
                failures.Add(ucd.Blocks[i].Name);
            }
        }

        await AssertNoMismatch(failures);
        await Assert.That(UnicodeTables.GetBlockName(UnicodeTables.NoBlock)).IsEqualTo("No_Block");
        await Assert.That(UnicodeTables.GetBlockName(ucd.Blocks.Count)).IsEqualTo("No_Block");
    }

    [Test]
    public async Task SimpleCaseFold_EveryCodePoint_MatchesPinnedCaseFolding(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ucd = await UcdData.GetAsync(cancellationToken);
        var expected = new int[UcdData.CodePointCount];
        for (var cp = 0; cp < expected.Length; cp++)
        {
            expected[cp] = cp;
        }

        foreach (var (key, value) in ucd.Folds)
        {
            expected[key] = value;
        }

        var failures = new List<string>();
        for (var cp = 0; cp < expected.Length && failures.Count < MaxReported; cp++)
        {
            if (UnicodeTables.SimpleCaseFold(cp) != expected[cp])
            {
                failures.Add($"U+{cp:X4}");
            }
        }

        await AssertNoMismatch(failures);
    }

    [Test]
    public async Task FullCaseFold_EveryCodePoint_MatchesPinnedCaseFolding(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ucd = await UcdData.GetAsync(cancellationToken);
        var expected = new Dictionary<int, int[]>();
        foreach (var (key, value) in ucd.FullFolds)
        {
            expected[key] = value;
        }

        var failures = new List<string>();
        var buffer = new int[UnicodeTables.MaxFullFoldLength];
        for (var cp = 0; cp < UcdData.CodePointCount && failures.Count < MaxReported; cp++)
        {
            var length = UnicodeTables.FullCaseFold(cp, buffer);
            var matches = expected.TryGetValue(cp, out var folded)
                ? length == folded.Length && buffer.AsSpan(0, length).SequenceEqual(folded)
                : length == 0;
            if (!matches)
            {
                failures.Add($"U+{cp:X4}");
            }
        }

        await AssertNoMismatch(failures);
        await Assert.That(UnicodeTables.FullCaseFoldCount).IsEqualTo(ucd.FullFolds.Count);
    }

    [Test]
    [Arguments(0xDF, new[] { 0x73, 0x73 })]
    [Arguments(0x1E9E, new[] { 0x73, 0x73 })]
    [Arguments(0xFB00, new[] { 0x66, 0x66 })]
    [Arguments(0xFB03, new[] { 0x66, 0x66, 0x69 })]
    [Arguments(0xFB05, new[] { 0x73, 0x74 })]
    [Arguments(0xFB06, new[] { 0x73, 0x74 })]
    [Arguments(0x41, new int[0])]
    [Arguments(-1, new int[0])]
    [Arguments(0x110000, new int[0])]
    public async Task FullCaseFold_KnownCodePoints_ReturnsFolding(int codePoint, int[] expected)
    {
        var buffer = new int[UnicodeTables.MaxFullFoldLength];

        var length = UnicodeTables.FullCaseFold(codePoint, buffer);

        await Assert.That(buffer.AsSpan(0, length).ToArray()).IsEquivalentTo(expected);
    }

    [Test]
    public async Task Version_IsThePinnedManifestVersion(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ucd = await UcdData.GetAsync(cancellationToken);

        await Assert.That(ucd.Manifest.SourceUrl.AbsolutePath).Contains($"/{UnicodeTables.Version}/");
    }

    [Test]
    [Arguments(0x0378, "Cn")]
    [Arguments(0xFDD0, "Cn")]
    [Arguments(0xFFFE, "Cn")]
    [Arguments(0x10FFFF, "Cn")]
    [Arguments(0xD800, "Cs")]
    [Arguments(0xDB7F, "Cs")]
    [Arguments(0xDB80, "Cs")]
    [Arguments(0xDBFF, "Cs")]
    [Arguments(0xDC00, "Cs")]
    [Arguments(0xDFFF, "Cs")]
    [Arguments(0xE000, "Co")]
    [Arguments(0x100000, "Co")]
    [Arguments(-1, "Cn")]
    [Arguments(0x110000, "Cn")]
    [Arguments(int.MaxValue, "Cn")]
    [Arguments(int.MinValue, "Cn")]
    public async Task GetCategory_UnassignedSurrogateAndPrivateUse_ReturnsDocumentedCategory(
        int codePoint,
        string expected
    ) => await Assert.That(UnicodeTables.GetCategory(codePoint).ToString()).IsEqualTo(expected);

    [Test]
    [Arguments(0x41, "Lu")]
    [Arguments(0x61, "Ll")]
    [Arguments(0x01C5, "Lt")]
    [Arguments(0x02B0, "Lm")]
    [Arguments(0x3042, "Lo")]
    [Arguments(0x0300, "Mn")]
    [Arguments(0x0903, "Mc")]
    [Arguments(0x20DD, "Me")]
    [Arguments(0x31, "Nd")]
    [Arguments(0x2160, "Nl")]
    [Arguments(0xB2, "No")]
    [Arguments(0x5F, "Pc")]
    [Arguments(0x2D, "Pd")]
    [Arguments(0x28, "Ps")]
    [Arguments(0x29, "Pe")]
    [Arguments(0xAB, "Pi")]
    [Arguments(0xBB, "Pf")]
    [Arguments(0x21, "Po")]
    [Arguments(0x2B, "Sm")]
    [Arguments(0x20AC, "Sc")]
    [Arguments(0x5E, "Sk")]
    [Arguments(0x1F600, "So")]
    [Arguments(0x20, "Zs")]
    [Arguments(0x2028, "Zl")]
    [Arguments(0x2029, "Zp")]
    [Arguments(0x0A, "Cc")]
    [Arguments(0xAD, "Cf")]
    [Arguments(0x4E00, "Lo")]
    [Arguments(0x20000, "Lo")]
    public async Task GetCategory_KnownCodePoints_ReturnsCategory(int codePoint, string expected) =>
        await Assert.That(UnicodeTables.GetCategory(codePoint).ToString()).IsEqualTo(expected);

    [Test]
    [Arguments(0x41, "Basic Latin")]
    [Arguments(0xE9, "Latin-1 Supplement")]
    [Arguments(0x0378, "Greek and Coptic")]
    [Arguments(0x1F600, "Emoticons")]
    [Arguments(0x10FFFF, "Supplementary Private Use Area-B")]
    [Arguments(0xE0080, "No_Block")]
    [Arguments(-1, "No_Block")]
    [Arguments(0x110000, "No_Block")]
    public async Task GetBlock_KnownCodePoints_ReturnsBlockName(int codePoint, string expected) =>
        await Assert.That(UnicodeTables.GetBlockName(UnicodeTables.GetBlock(codePoint))).IsEqualTo(expected);

    [Test]
    [Arguments(0x41, 0x61)]
    [Arguments(0x5A, 0x7A)]
    [Arguments(0x61, 0x61)]
    [Arguments(0xC0, 0xE0)]
    [Arguments(0x1E9E, 0xDF)]
    [Arguments(0xDF, 0xDF)]
    [Arguments(0x0130, 0x0130)]
    [Arguments(0x03A3, 0x03C3)]
    [Arguments(0x03C2, 0x03C3)]
    [Arguments(0x10400, 0x10428)]
    [Arguments(0xAB70, 0x13A0)]
    [Arguments(0x10FFFF, 0x10FFFF)]
    [Arguments(-1, -1)]
    [Arguments(0x110000, 0x110000)]
    public async Task SimpleCaseFold_KnownCodePoints_ReturnsFolding(int codePoint, int expected) =>
        await Assert.That(UnicodeTables.SimpleCaseFold(codePoint)).IsEqualTo(expected);

    [Test]
    [Arguments("BasicLatin", 0x41, true)]
    [Arguments("BasicLatin", 0x80, false)]
    [Arguments("Latin-1Supplement", 0xE9, true)]
    [Arguments("GreekandCoptic", 0x3A9, true)]
    [Arguments("Greek", 0x3A9, true)]
    [Arguments("Greek", 0x370, true)]
    [Arguments("Greek", 0x3FF, true)]
    [Arguments("Greek", 0x400, false)]
    [Arguments("CombiningMarksforSymbols", 0x20D0, true)]
    [Arguments("CombiningMarksforSymbols", 0x20FF, true)]
    [Arguments("CombiningMarksforSymbols", 0x2100, false)]
    [Arguments("CombiningDiacriticalMarksforSymbols", 0x20D0, true)]
    [Arguments("PrivateUse", 0xE000, true)]
    [Arguments("PrivateUse", 0xF8FF, true)]
    [Arguments("PrivateUse", 0xF900, false)]
    [Arguments("PrivateUse", 0xF0000, true)]
    [Arguments("PrivateUse", 0xFFFFD, true)]
    [Arguments("PrivateUse", 0xFFFFE, false)]
    [Arguments("PrivateUse", 0x100000, true)]
    [Arguments("PrivateUse", 0x10FFFD, true)]
    [Arguments("PrivateUse", 0x10FFFE, false)]
    [Arguments("PrivateUse", 0x41, false)]
    [Arguments("PrivateUseArea", 0xE000, true)]
    public async Task FindBlock_NormalizedAndSupersededNames_ResolveToTheirRanges(
        string name,
        int codePoint,
        bool expected
    )
    {
        var handle = UnicodeTables.FindBlock(name.AsSpan());

        await Assert.That(handle).IsNotEqualTo(UnicodeTables.NoBlock);
        await Assert.That(UnicodeTables.IsInBlock(handle, codePoint)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("")]
    [Arguments("basiclatin")]
    [Arguments("Basic Latin")]
    [Arguments("IsBasicLatin")]
    [Arguments("NoBlock")]
    [Arguments("Zzz")]
    public async Task FindBlock_UnknownName_ReturnsNoBlock(string name)
    {
        var handle = UnicodeTables.FindBlock(name.AsSpan());

        await Assert.That(handle).IsEqualTo(UnicodeTables.NoBlock);
        await Assert.That(UnicodeTables.IsInBlock(handle, 0x41)).IsFalse();
    }

    [Test]
    public async Task FindBlock_EveryPinnedBlock_ResolvesByNormalizedNameToExactlyItsRange(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ucd = await UcdData.GetAsync(cancellationToken);
        var failures = new List<string>();
        foreach (var (first, last, name) in ucd.Blocks)
        {
            var handle = UnicodeTables.FindBlock(UcdData.Normalize(name).AsSpan());
            if (
                handle == UnicodeTables.NoBlock
                || !UnicodeTables.IsInBlock(handle, first)
                || !UnicodeTables.IsInBlock(handle, last)
                || UnicodeTables.IsInBlock(handle, first - 1)
                || UnicodeTables.IsInBlock(handle, last + 1)
            )
            {
                failures.Add(name);
            }
        }

        await AssertNoMismatch(failures);
    }

    [Test]
    [Arguments("Blocks-3.1.txt", "00CDECB26876E7576ABB724E39FAFB78BE24C2F34FE59B94DEB70E8262F7BBA5")]
    [Arguments("Blocks-4.0.0.txt", "9CC457320B30C411DADA320D98A8A83B5DB551225A598637473C851861E75496")]
    public async Task HistoricBlocksFixture_MatchesTheUnicodeOrgFile(
        string file,
        string sha256,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var bytes = await File.ReadAllBytesAsync(HistoricFixturePath(file), cancellationToken);

        await Assert.That(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))).IsEqualTo(sha256);
    }

    [Test]
    [Arguments("Blocks-3.1.txt")]
    [Arguments("Blocks-4.0.0.txt")]
    public async Task FindBlock_EveryHistoricBlockName_ResolvesDirectlyOrViaAlias(
        string file,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ucd = await UcdData.GetAsync(cancellationToken);
        var pinned = new HashSet<string>(ucd.Blocks.ConvertAll(b => UcdData.Normalize(b.Name)), StringComparer.Ordinal);
        var failures = new List<string>();
        foreach (var line in await File.ReadAllLinesAsync(HistoricFixturePath(file), cancellationToken))
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            var semicolon = line.IndexOf(';', StringComparison.Ordinal);
            var range = line[..semicolon].Split("..");
            var first = int.Parse(
                range[0],
                System.Globalization.NumberStyles.AllowHexSpecifier,
                System.Globalization.CultureInfo.InvariantCulture
            );
            var last = int.Parse(
                range[1],
                System.Globalization.NumberStyles.AllowHexSpecifier,
                System.Globalization.CultureInfo.InvariantCulture
            );
            var name = UcdData.Normalize(line[(semicolon + 1)..].Trim());
            var handle = UnicodeTables.FindBlock(name.AsSpan());
            // A name the pinned file lacks is an alias row and must denote exactly the historic range; a name
            // the pinned file has resolves to the pinned range.
            if (
                handle == UnicodeTables.NoBlock
                || (
                    !pinned.Contains(name)
                    && (
                        !UnicodeTables.IsInBlock(handle, first)
                        || !UnicodeTables.IsInBlock(handle, last)
                        || UnicodeTables.IsInBlock(handle, first - 1)
                        || UnicodeTables.IsInBlock(handle, last + 1)
                    )
                )
            )
            {
                failures.Add($"{file}: {name} {first:X}..{last:X}");
            }
        }

        await AssertNoMismatch(failures);
    }

    [Test]
    [Arguments("CyrillicSupplementary", 0x04FF, false)]
    [Arguments("CyrillicSupplementary", 0x0500, true)]
    [Arguments("CyrillicSupplementary", 0x052F, true)]
    [Arguments("CyrillicSupplementary", 0x0530, false)]
    public async Task FindBlock_CyrillicSupplementaryOfUnicode4_ResolvesToItsRange(
        string name,
        int codePoint,
        bool expected
    )
    {
        var handle = UnicodeTables.FindBlock(name.AsSpan());

        await Assert.That(handle).IsNotEqualTo(UnicodeTables.NoBlock);
        await Assert.That(UnicodeTables.IsInBlock(handle, codePoint)).IsEqualTo(expected);
    }

    private static string HistoricFixturePath(string file) =>
        Path.Combine(
            UcdData.RepositoryRoot(),
            "tests",
            "NetEvolve.Schemas.Xml.Tests.Unit",
            "Text",
            "Unicode",
            "Fixtures",
            file
        );

    [Test]
    public async Task Lookups_AllocateNothing()
    {
        var sink = 0;

        AllocationAssert.NoAllocation(() =>
        {
            for (var cp = 0; cp < 0x110000; cp += 97)
            {
                sink += (int)UnicodeTables.GetCategory(cp);
                sink += UnicodeTables.GetBlock(cp);
                sink += UnicodeTables.SimpleCaseFold(cp);
            }

            sink += UnicodeTables.GetBlockName(UnicodeTables.GetBlock(0x41)).Length;
            sink += UnicodeTables.IsInBlock(UnicodeTables.FindBlock("BasicLatin".AsSpan()), 0x41) ? 1 : 0;
            sink += UnicodeTables.IsInBlock(UnicodeTables.FindBlock("PrivateUse".AsSpan()), 0x100000) ? 1 : 0;
        });

        await Assert.That(sink).IsNotEqualTo(0);
    }

    [Test]
    public async Task LookupSources_UseNoLinqAndNoRuntimeUnicodeData(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var folder = Path.Combine(UcdData.RepositoryRoot(), "src", "NetEvolve.Schemas.Xml", "Text", "Unicode");
        string[] forbidden =
        [
            "System.Linq",
            "CharUnicodeInfo",
            "GetUnicodeCategory",
            "UnicodeCategory.",
            "char.Is",
            "char.To",
            "ToUpperInvariant",
            "ToLowerInvariant",
            "CompareInfo",
        ];
        var hits = new List<string>();
        foreach (var file in Directory.GetFiles(folder, "*.cs"))
        {
            var text = await File.ReadAllTextAsync(file, cancellationToken);
            foreach (var token in forbidden)
            {
                if (text.Contains(token, StringComparison.Ordinal))
                {
                    hits.Add($"{Path.GetFileName(file)}: {token}");
                }
            }
        }

        await Assert.That(string.Join(", ", hits)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task CommittedTables_AreReproducibleFromThePinnedFiles(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ucd = await UcdData.GetAsync(cancellationToken);
        var generated = UnicodeTableGenerator.Generate(ucd);
        var path = UnicodeTableGenerator.CommittedPath();
        if (Environment.GetEnvironmentVariable(UnicodeTableGenerator.RegenerateVariable) is { Length: > 0 })
        {
            await File.WriteAllTextAsync(
                path,
                generated,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                cancellationToken
            );
        }

        var committed = (await File.ReadAllTextAsync(path, cancellationToken)).Replace(
            "\r\n",
            "\n",
            StringComparison.Ordinal
        );

        await Assert.That(committed).IsEqualTo(generated);
    }
}
