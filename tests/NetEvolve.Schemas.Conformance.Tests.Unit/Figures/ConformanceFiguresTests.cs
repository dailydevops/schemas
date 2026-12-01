namespace NetEvolve.Schemas.Conformance.Tests.Unit.Figures;

using NetEvolve.Schemas.Conformance.Figures;

public class ConformanceFiguresTests
{
    [Test]
    public async Task ReplaceBlock_ReplacesOnlyTheContentBetweenTheMarkers()
    {
        var text = "a\n<!-- conformance:x:begin -->\nold\n<!-- conformance:x:end -->\nb\n";

        var result = ConformanceFigures.ReplaceBlock(text, "x", "new");

        await Assert.That(result).IsEqualTo("a\n<!-- conformance:x:begin -->\nnew\n<!-- conformance:x:end -->\nb\n");
        await Assert.That(ConformanceFigures.ReplaceBlock(result, "x", "new")).IsEqualTo(result);
    }

    [Test]
    [Arguments("no markers")]
    [Arguments("<!-- conformance:x:end -->\nx\n<!-- conformance:x:begin -->")]
    public async Task FindBlock_MissingOrMisorderedMarkers_ReturnsNull(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        await Assert.That(ConformanceFigures.FindBlock(text, "x")).IsNull();
        await Assert.That(() => ConformanceFigures.ReplaceBlock(text, "x", "y")).Throws<InvalidOperationException>();
    }

    [Test]
    [Arguments(14508, 14548, "99.7%")]
    [Arguments(99999, 100000, "99.9%")]
    [Arguments(5, 5, "100.0%")]
    public async Task Rate_TruncatesToOneDecimal(int passed, int applicable, string expected) =>
        await Assert.That(ConformanceFigures.Rate(passed, applicable)).IsEqualTo(expected);

    [Test]
    public async Task ReadReport_CountsStatusesOfTheLegPerSuite(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(directory);
        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(directory, "a.jsonl"),
                """
                {"suite":"S","targetFramework":"net10.0","testSet":"t","caseId":"1","status":"passed"}
                {"suite":"S","targetFramework":"net10.0","testSet":"t","caseId":"2","status":"unexpected-pass"}
                {"suite":"S","targetFramework":"net10.0","testSet":"t","caseId":"3","status":"pending"}
                {"suite":"S","targetFramework":"net10.0","testSet":"t","caseId":"4","status":"skipped"}
                {"suite":"S","targetFramework":"net9.0","testSet":"t","caseId":"5","status":"passed"}

                """,
                cancellationToken
            );

            var results = ConformanceFigures.ReadReport(directory, "net10.0");

            await Assert.That(results.Get("S")).IsEqualTo(new SuiteCounts(2, 1, 1));
            await Assert.That(() => results.Get("other")).Throws<InvalidOperationException>();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public async Task Rate_NoDecidedCases_ReturnsNotAvailable() =>
        await Assert.That(ConformanceFigures.Rate(0, 0)).IsEqualTo("n/a");

    [Test]
    [Arguments(
        """{"suite":"S","targetFramework":"net10.0","testSet":"t","caseId":"1","status":"passed"}"""
            + "\n"
            + """{"suite":"S","targetFramework":"net10.0","testSet":"t","caseId":"1","status":"passed"}"""
    )]
    [Arguments("""{"targetFramework":"net10.0","testSet":"t","caseId":"1","status":"passed"}""")]
    public async Task ReadReport_DuplicateCaseOrMissingSuite_ThrowsInvalidOperationException(
        string content,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(content);
        var directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(directory);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "a.jsonl"), content, cancellationToken);

            await Assert
                .That(() => ConformanceFigures.ReadReport(directory, "net10.0"))
                .Throws<InvalidOperationException>();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public async Task Generate_RendersTheCountsIntoTheBlocks()
    {
        var root = Root();
        var counts = new Dictionary<string, SuiteCounts>(StringComparer.Ordinal)
        {
            ["NetEvolve.Schemas.XPath"] = new(10, 2, 3),
            ["NetEvolve.Schemas.XPath XPath 3.0 tier"] = new(1, 2, 1),
            ["NetEvolve.Schemas.XPath XPath 3.1 tier"] = new(3, 1, 0),
        };
        foreach (var version in new[] { "1.0", "1.1" })
        {
            counts[$"NetEvolve.Schemas.Xsd XSTS {version} schema tests"] = new(8, 2, 0);
            counts[$"NetEvolve.Schemas.Xsd XSTS {version} instance tests"] = new(18, 2, 0);
        }

        var (texts, _) = ConformanceFigures.Generate(root, new FigureResults("net10.0", counts));
        var xsd = texts["src/NetEvolve.Schemas.Xsd/README.md"];

        await Assert.That(ConformanceFigures.FindBlock(xsd, "xsd10")!).Contains("| Both | 30 | 26 | 4 | 86.6% |");
        await Assert
            .That(ConformanceFigures.FindBlock(texts["src/NetEvolve.Schemas.XPath/README.md"], "xpath20")!)
            .Contains("**10 of 12 decided cases pass, a rate of 83.3%**");
        var tiers = ConformanceFigures.FindBlock(texts["src/NetEvolve.Schemas.XPath/README.md"], "xpath3-tiers")!;
        await Assert.That(tiers).Contains("| XPath 3.0 | 4 | 1 | 2 | 1 | 33.3% |");
        await Assert.That(tiers).Contains("| XPath 3.1 | 4 | 3 | 1 | 0 | 75.0% |");
    }

    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Schemas.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Schemas.slnx was not found.");
    }
}
