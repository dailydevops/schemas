namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations.Uca;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Conformance.Fetch;
using NetEvolve.Schemas.Conformance.Manifest;
using NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary>
/// The Unicode collation conformance data (<c>CollationTest_NON_IGNORABLE.txt</c> and <c>CollationTest_SHIFTED.txt</c> of UCA 18.0.0, pinned by
/// <c>tests/conformance/suites/uca.json</c>, fetched by checksum): every line must sort at or after the line before it (the files leave the
/// order of lines with equal keys open, so the identical level is not compared; the DUCET variable range is <c>maxVariable=symbol</c>). The lines hold
/// contractions, discontiguous contractions, and the marks that block them, so this is the check of the matching algorithm.
/// </summary>
public class UcaConformanceTests
{
    private const string Base = "http://www.w3.org/2013/collation/UCA";

    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static string? _root;

    [Test]
    public async Task NonIgnorable_EveryLineSortsAtOrAfterThePreviousLine(CancellationToken cancellationToken) =>
        await AssertSorted(
            "CollationTest_NON_IGNORABLE.txt",
            "?strength=tertiary;normalization=yes",
            cancellationToken
        );

    [Test]
    public async Task Shifted_EveryLineSortsAtOrAfterThePreviousLine(CancellationToken cancellationToken) =>
        await AssertSorted(
            "CollationTest_SHIFTED.txt",
            "?strength=quaternary;normalization=yes;alternate=shifted;maxVariable=symbol",
            cancellationToken
        );

    private static async Task AssertSorted(string file, string parameters, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var root = await GetRootAsync(cancellationToken);
        _ = UcaCollationFactory.TryCreate(Base + parameters, out var collation);
        var failures = new List<string>();
        var previous = string.Empty;
        var previousLine = string.Empty;
        var count = 0;
        foreach (var raw in await File.ReadAllLinesAsync(Path.Combine(root, "CollationTest", file), cancellationToken))
        {
            if (raw.Length == 0 || raw[0] == '#')
            {
                continue;
            }

            var line = raw.Substring(0, raw.IndexOf(';', StringComparison.Ordinal));
            var text = Decode(line);
            if (count++ > 0 && collation!.Compare(previous, text) > 0)
            {
                failures.Add($"{previousLine} > {line}");
            }

            previous = text;
            previousLine = line;
        }

        await Assert.That(count).IsGreaterThan(100_000);
        await Assert.That(failures).IsEmpty();
    }

    private static string Decode(string line)
    {
        var builder = new StringBuilder();
        foreach (var item in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var codePoint = int.Parse(item, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            _ = codePoint is >= 0xD800 and <= 0xDFFF
                ? builder.Append((char)codePoint)
                : builder.Append(char.ConvertFromUtf32(codePoint));
        }

        return builder.ToString();
    }

    private static async Task<string> GetRootAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_root is not null)
            {
                return _root;
            }

            var path = Path.Combine(RepositoryRoot(), "tests", "conformance", "suites", "uca.json");
            var manifest = SuiteManifestLoader.Parse(
                await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false),
                path
            );
            using var http = new HttpClient();
            var fetcher = new SuiteFetcher(new HttpSuiteTransport(http), ConformanceCache.ResolveRoot());
            return _root = await fetcher.FetchAsync(manifest, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _ = Gate.Release();
        }
    }

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Schemas.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException("Repository root not found.");
    }
}
