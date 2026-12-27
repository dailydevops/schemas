namespace NetEvolve.Schemas.Conformance.Tests.Unit.Figures;

using System.Text.RegularExpressions;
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
            ["NetEvolve.Schemas.XPath XPath 4.0 QT4 selection"] = new(5, 2, 0),
            ["NetEvolve.Schemas.XQuery XQuery 1.0"] = new(9, 3, 4),
        };
        foreach (var version in new[] { "1.0", "1.1" })
        {
            counts[$"NetEvolve.Schemas.Xsd XSTS {version} schema tests"] = new(8, 2, 0);
            counts[$"NetEvolve.Schemas.Xsd XSTS {version} instance tests"] = new(18, 2, 0);
        }

        foreach (
            var suite in new[]
            {
                "NetEvolve.Schemas.Xml",
                "NetEvolve.Schemas.Xml (editions one to four)",
                "NetEvolve.Schemas.Xml (DTD validation)",
                "NetEvolve.Schemas.Schematron",
                "NetEvolve.Schemas.Schematron (stage 4 goldens)",
                "NetEvolve.Schemas.Schematron (XLIFF 2.1 goldens)",
                "NetEvolve.Schemas.Schematron (EN 16931 goldens)",
                "NetEvolve.Schemas.Schematron (EN 16931 goldens), edifact",
                "NetEvolve.Schemas.Schematron (EN 16931 goldens), ubl-testfiles",
            }
        )
        {
            counts[suite] = new(1, 0, 0);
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
        await Assert
            .That(ConformanceFigures.FindBlock(texts["src/NetEvolve.Schemas.XQuery/README.md"], "xquery10")!)
            .Contains("**9 of 12 cases pass, a rate of 75.0%**");
    }

    [Test]
    public async Task ReadReport_CountsTheTestSetsOfASuite(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(directory);
        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(directory, "a.jsonl"),
                """
                {"suite":"S","targetFramework":"net10.0","testSet":"b","caseId":"1","status":"passed"}
                {"suite":"S","targetFramework":"net10.0","testSet":"a","caseId":"1","status":"passed"}
                {"suite":"S","targetFramework":"net10.0","testSet":"a","caseId":"2","status":"pending"}
                {"suite":"T","targetFramework":"net10.0","testSet":"a","caseId":"1","status":"skipped"}

                """,
                cancellationToken
            );

            var results = ConformanceFigures.ReadReport(directory, "net10.0");

            await Assert
                .That(results.CountsOfTestSets("S").Select(s => (s.TestSet, s.Counts)))
                .IsEquivalentTo([("a", new SuiteCounts(1, 1, 0)), ("b", new SuiteCounts(1, 0, 0))]);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public async Task Generate_RendersTheXmlSchematronAndRootBlocks()
    {
        var counts = new Dictionary<string, SuiteCounts>(StringComparer.Ordinal)
        {
            ["NetEvolve.Schemas.XPath"] = new(10, 2, 3),
            ["NetEvolve.Schemas.XPath XPath 3.0 tier"] = new(1, 2, 1),
            ["NetEvolve.Schemas.XPath XPath 3.1 tier"] = new(3, 1, 0),
            ["NetEvolve.Schemas.XPath XPath 4.0 QT4 selection"] = new(5, 2, 0),
            ["NetEvolve.Schemas.XQuery XQuery 1.0"] = new(9, 3, 4),
            ["NetEvolve.Schemas.Xml"] = new(9, 1, 5),
            ["NetEvolve.Schemas.Xml (editions one to four)"] = new(4, 0, 0),
            ["NetEvolve.Schemas.Xml (DTD validation)"] = new(7, 1, 2),
            ["NetEvolve.Schemas.Schematron"] = new(6, 2, 1),
            ["NetEvolve.Schemas.Schematron (stage 4 goldens)"] = new(5, 1, 0),
            ["NetEvolve.Schemas.Schematron (XLIFF 2.1 goldens)"] = new(7, 3, 0),
            ["NetEvolve.Schemas.Schematron (EN 16931 goldens)"] = new(8, 0, 0),
            ["NetEvolve.Schemas.Schematron (EN 16931 goldens), edifact"] = new(3, 0, 0),
            ["NetEvolve.Schemas.Schematron (EN 16931 goldens), ubl-testfiles"] = new(2, 0, 0),
        };
        foreach (var version in new[] { "1.0", "1.1" })
        {
            counts[$"NetEvolve.Schemas.Xsd XSTS {version} schema tests"] = new(8, 2, 0);
            counts[$"NetEvolve.Schemas.Xsd XSTS {version} instance tests"] = new(18, 2, 0);
        }

        var testSets = new Dictionary<(string Suite, string TestSet), SuiteCounts>
        {
            [("NetEvolve.Schemas.Schematron", "xslt-2.b")] = new(1, 1, 0),
            [("NetEvolve.Schemas.Schematron", "xslt-1.a")] = new(5, 1, 0),
            [("NetEvolve.Schemas.Schematron", "xslt-1.excluded-only")] = new(0, 0, 1),
        };

        var (texts, _) = ConformanceFigures.Generate(Root(), new FigureResults("net10.0", counts, testSets));
        var xml = texts["src/NetEvolve.Schemas.Xml/README.md"];
        var schematron = texts["src/NetEvolve.Schemas.Schematron/README.md"];
        var root = ConformanceFigures.FindBlock(texts["README.md"], "root")!;

        await Assert
            .That(ConformanceFigures.FindBlock(xml, "xml-suite")!)
            .Contains("The suite has 15 cases. 10 of them apply")
            .And.Contains("5 cases are excluded");
        await Assert
            .That(ConformanceFigures.FindBlock(xml, "xml-reader")!)
            .Contains("**Rate: 90.0%** (9 of 10 applicable cases)")
            .And.Contains("1 case fails");
        await Assert
            .That(ConformanceFigures.FindBlock(xml, "xml-editions")!)
            .Contains("**Rate: 100.0%** (4 of 4 applicable cases)");
        await Assert
            .That(ConformanceFigures.FindBlock(xml, "xml-validation")!)
            .Contains("**Validation rate: 87.5%** (7 of 8 applicable cases)")
            .And.Contains("2 cases are not run");
        await Assert
            .That(ConformanceFigures.FindBlock(schematron, "schematron-suite")!)
            .Contains("**6 of 8 applicable cases pass, a rate of 75.0%**")
            .And.Contains("2 known failures")
            .And.Contains("the excluded cases listed below do not count");
        await Assert
            .That(ConformanceFigures.FindBlock(schematron, "schematron-sets")!)
            .IsEqualTo(
                "| Test set | Applicable | Passed | Rate |\n| --- | --- | --- | --- |\n| `xslt-1.a` | 6 | 5 | 83.3% |\n| `xslt-2.b` | 2 | 1 | 50.0% |"
            );
        await Assert
            .That(ConformanceFigures.FindBlock(schematron, "schematron-stage4")!)
            .Contains("**5 of 6 cases pass, a rate of 83.3%**");
        await Assert
            .That(ConformanceFigures.FindBlock(schematron, "schematron-xliff")!)
            .Contains("**7 of 10 applicable cases pass, a rate of 70.0%** on `net10.0`")
            .And.Contains("the 3 known failures below");
        await Assert
            .That(ConformanceFigures.FindBlock(schematron, "schematron-en16931")!)
            .Contains("**8 of 8 cases pass, a rate of 100.0%**");
        await Assert
            .That(ConformanceFigures.FindBlock(schematron, "schematron-en16931-extended")!)
            .Contains("**3 of 3 EDIFACT examples and 2 of 2 UBL test files pass, a rate of 100.0%**");
        await Assert.That(root).Contains("| 10 | 9 | 90.0% |").And.Contains("| 10 | 8 | 80.0% |");
    }

    [Test]
    public async Task Generate_WithBlockIds_RendersOnlyThoseBlocks()
    {
        var counts = new Dictionary<string, SuiteCounts>(StringComparer.Ordinal)
        {
            ["NetEvolve.Schemas.XPath"] = new(10, 2, 3),
        };

        var (texts, stale) = ConformanceFigures.Generate(
            Root(),
            new FigureResults("net10.0", counts),
            new HashSet<string>(["xpath20"], StringComparer.Ordinal)
        );

        await Assert.That(stale.Select(b => b.Id)).IsEquivalentTo(["xpath20"]);
        await Assert.That(texts.Keys).IsEquivalentTo(["src/NetEvolve.Schemas.XPath/README.md"]);
    }

    [Test]
    public async Task Readmes_StateNoConformanceFigureOutsideAGeneratedBlock(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var root = Root();
        var blocks = new Regex(
            @"<!-- conformance:([a-z0-9-]+):begin -->.*?<!-- conformance:\1:end -->",
            RegexOptions.Singleline
        );
        var figure = new Regex(@"\d+(\.\d+)?%|[\d,]+ of [\d,]+ (applicable )?cases|[\d,]+ known failures");

        foreach (var readme in ConformanceFigures.Blocks.Select(b => b.Readme).Distinct())
        {
            var text = await File.ReadAllTextAsync(Path.Combine(root, readme), cancellationToken);
            var outside = blocks.Replace(text, "");

            await Assert.That(figure.Match(outside).Value).IsEmpty().Because(readme);
        }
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
