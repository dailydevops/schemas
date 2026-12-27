namespace NetEvolve.Schemas.Conformance.Figures;

using System.Globalization;
using System.Text;
using System.Text.Json;

/// <summary>
/// Generates the conformance figures of the package READMEs from the JSON Lines report of a conformance run
/// (see <see cref="Reporting.ConformanceReportFile"/>) and the committed baselines, and rewrites them between the
/// markers <c>&lt;!-- conformance:ID:begin --&gt;</c> and <c>&lt;!-- conformance:ID:end --&gt;</c>.
/// </summary>
public static class ConformanceFigures
{
    private const string XpathSuite = "NetEvolve.Schemas.XPath";
    private const string XsdSuite = "NetEvolve.Schemas.Xsd XSTS ";
    private const string XmlSuite = "NetEvolve.Schemas.Xml";
    private const string SchematronSuite = "NetEvolve.Schemas.Schematron";
    private const string En16931Suite = "NetEvolve.Schemas.Schematron (EN 16931 goldens)";

    /// <summary>Gets the README, the block id, and the renderer of every generated block.</summary>
    public static IReadOnlyList<FigureBlock> Blocks { get; } =
    [
        new("src/NetEvolve.Schemas.XPath/README.md", "xpath20", XPath20),
        new("src/NetEvolve.Schemas.XPath/README.md", "xpath3-tiers", XPath3Tiers),
        new("src/NetEvolve.Schemas.XPath/README.md", "xpath40-qt4", XPath40Qt4),
        new("src/NetEvolve.Schemas.XQuery/README.md", "xquery10", XQuery10),
        new("src/NetEvolve.Schemas.Xsd/README.md", "xsd10", (results, _) => XsdTable(results, "1.0")),
        new("src/NetEvolve.Schemas.Xsd/README.md", "xsd11", (results, _) => XsdTable(results, "1.1")),
        new("src/NetEvolve.Schemas.Xml/README.md", "xml-suite", (results, _) => XmlSuiteText(results)),
        new("src/NetEvolve.Schemas.Xml/README.md", "xml-reader", (results, _) => XmlReader(results)),
        new("src/NetEvolve.Schemas.Xml/README.md", "xml-editions", (results, _) => XmlEditions(results)),
        new("src/NetEvolve.Schemas.Xml/README.md", "xml-validation", (results, _) => XmlValidation(results)),
        new("src/NetEvolve.Schemas.Schematron/README.md", "schematron-suite", SchematronSuiteText),
        new("src/NetEvolve.Schemas.Schematron/README.md", "schematron-sets", (results, _) => SchematronSets(results)),
        new("src/NetEvolve.Schemas.Schematron/README.md", "schematron-stage4", (results, _) =>
            Statement(results.Get($"{SchematronSuite} (stage 4 goldens)"))
        ),
        new("src/NetEvolve.Schemas.Schematron/README.md", "schematron-xliff", (results, _) =>
        {
            var counts = results.Get($"{SchematronSuite} (XLIFF 2.1 goldens)");
            return $"**{Number(counts.Passed)} of {Number(counts.Applicable)} applicable cases pass, a rate of {Rate(counts.Passed, counts.Applicable)}** on `{results.TargetFramework}`. "
                + $"The other cases are the {Plural(counts.Failed, "known failure", "known failures")} below.";
        }),
        new("src/NetEvolve.Schemas.Schematron/README.md", "schematron-en16931", (results, _) =>
            $"{Statement(results.Get(En16931Suite))} on `{results.TargetFramework}`."
        ),
        new("src/NetEvolve.Schemas.Schematron/README.md", "schematron-en16931-extended", (results, _) =>
            En16931Extended(results)
        ),
        new("README.md", "root", RootTable),
    ];

    /// <summary>Gets the marker that opens a block.</summary>
    /// <param name="id">The block id.</param>
    /// <returns>The marker comment.</returns>
    public static string Begin(string id) => $"<!-- conformance:{id}:begin -->";

    /// <summary>Gets the marker that closes a block.</summary>
    /// <param name="id">The block id.</param>
    /// <returns>The marker comment.</returns>
    public static string End(string id) => $"<!-- conformance:{id}:end -->";

    /// <summary>Finds the content of a block.</summary>
    /// <param name="text">The README text.</param>
    /// <param name="id">The block id.</param>
    /// <returns>
    /// The text between the markers without the line breaks next to them; <see langword="null"/> when a marker is
    /// missing or the end marker comes first.
    /// </returns>
    public static string? FindBlock(string text, string id)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(id);

        var begin = text.IndexOf(Begin(id), StringComparison.Ordinal);
        var end = text.IndexOf(End(id), StringComparison.Ordinal);
        return begin < 0 || end < begin ? null : text[(begin + Begin(id).Length)..end].Trim('\n');
    }

    /// <summary>Replaces the content of a block.</summary>
    /// <param name="text">The README text.</param>
    /// <param name="id">The block id.</param>
    /// <param name="content">The new content.</param>
    /// <returns>The README text with the new content between the markers of the block.</returns>
    /// <exception cref="InvalidOperationException">The block is missing or malformed.</exception>
    public static string ReplaceBlock(string text, string id, string content)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(content);

        if (FindBlock(text, id) is null)
        {
            throw new InvalidOperationException($"The block '{id}' is missing or malformed.");
        }

        var start = text.IndexOf(Begin(id), StringComparison.Ordinal) + Begin(id).Length;
        var end = text.IndexOf(End(id), StringComparison.Ordinal);
        return $"{text[..start]}\n{content}\n{text[end..]}";
    }

    /// <summary>Reads the report files of a folder and counts the cases per suite.</summary>
    /// <param name="directory">The folder of the <c>.jsonl</c> files.</param>
    /// <param name="targetFramework">The target framework leg to count; other legs are ignored.</param>
    /// <returns>The counts by suite label.</returns>
    public static FigureResults ReadReport(string directory, string targetFramework)
    {
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(targetFramework);

        var counts = new Dictionary<string, SuiteCounts>(StringComparer.Ordinal);
        var testSets = new Dictionary<(string Suite, string TestSet), SuiteCounts>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(directory, "*.jsonl"))
        {
            foreach (var line in File.ReadLines(file))
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                using var json = JsonDocument.Parse(line);
                var root = json.RootElement;
                if (
                    !string.Equals(
                        root.GetProperty("targetFramework").GetString(),
                        targetFramework,
                        StringComparison.Ordinal
                    )
                )
                {
                    continue;
                }

                if (!root.TryGetProperty("suite", out var suiteElement) || suiteElement.GetString() is not { } suite)
                {
                    throw new InvalidOperationException($"A report line in {file} has no suite.");
                }

                if (
                    !seen.Add(
                        $"{suite}|{root.GetProperty("testSet").GetString()}|{root.GetProperty("caseId").GetString()}"
                    )
                )
                {
                    throw new InvalidOperationException(
                        $"The report repeats a case in {file}; empty the report folder before a run."
                    );
                }

                var status = root.GetProperty("status").GetString();
                counts[suite] = Add(counts.GetValueOrDefault(suite), status);
                var key = (suite, root.GetProperty("testSet").GetString() ?? string.Empty);
                testSets[key] = Add(testSets.GetValueOrDefault(key), status);
            }
        }

        return new FigureResults(targetFramework, counts, testSets);
    }

    /// <summary>Renders every block into the READMEs of a repository without writing a file.</summary>
    /// <param name="root">The repository root.</param>
    /// <param name="results">The counts of the run.</param>
    /// <param name="blockIds">The ids of the blocks to render, or <see langword="null"/> for every block.</param>
    /// <returns>The new text of every README by path and the blocks that differ from the committed text.</returns>
    public static (Dictionary<string, string> Texts, List<StaleBlock> Stale) Generate(
        string root,
        FigureResults results,
        IReadOnlySet<string>? blockIds = null
    )
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(results);

        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        var stale = new List<StaleBlock>();
        foreach (var block in Blocks.Where(b => blockIds is null || blockIds.Contains(b.Id)))
        {
            if (!texts.TryGetValue(block.Readme, out var text))
            {
                text = File.ReadAllText(Path.Combine(root, block.Readme));
            }

            var committed = FindBlock(text, block.Id)
                ?? throw new InvalidOperationException(
                    $"The block '{block.Id}' is missing or malformed in {block.Readme}."
                );
            var content = block.Render(results, root);
            if (!string.Equals(committed, content, StringComparison.Ordinal))
            {
                stale.Add(new StaleBlock(block.Readme, block.Id, committed, content));
                text = ReplaceBlock(text, block.Id, content);
            }

            texts[block.Readme] = text;
        }

        return (texts, stale);
    }

    private static SuiteCounts Add(SuiteCounts current, string? status) =>
        status switch
        {
            "passed" or "unexpected-pass" => current with { Passed = current.Passed + 1 },
            "pending" or "regression" => current with { Failed = current.Failed + 1 },
            _ => current with { Skipped = current.Skipped + 1 },
        };

    // The rate as the job summary prints it: truncated, never rounded up, to one decimal.
    internal static string Rate(int passed, int applicable)
    {
        if (applicable == 0)
        {
            return "n/a";
        }

        var tenths = (long)passed * 1000 / applicable;
        return FormattableString.Invariant($"{tenths / 10}.{tenths % 10}%");
    }

    private static string Number(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

    private static string Plural(int value, string one, string many) => $"{Number(value)} {(value == 1 ? one : many)}";

    // The entries of the baseline files of a folder and the number of files.
    private static (int Entries, int Files) Baseline(string root, string directory)
    {
        var files = Directory.GetFiles(Path.Combine(root, "tests", "conformance", "baselines", directory), "*.txt");
        return (files.Sum(f => File.ReadLines(f).Count(l => l.Trim().Length > 0)), files.Length);
    }

    private static string Statement(SuiteCounts counts) =>
        $"**{Number(counts.Passed)} of {Number(counts.Applicable)} cases pass, a rate of {Rate(counts.Passed, counts.Applicable)}**";

    private static string XmlSuiteText(FigureResults results)
    {
        var counts = results.Get(XmlSuite);
        return $"The suite has {Number(counts.Applicable + counts.Skipped)} cases. {Number(counts.Applicable)} of them apply to XML 1.0 (Fifth Edition), "
            + $"XML 1.1, and Namespaces in XML 1.0, and {Number(counts.Skipped)} cases are excluded:";
    }

    private static string XmlReader(FigureResults results)
    {
        var counts = results.Get(XmlSuite);
        return $"**Rate: {Rate(counts.Passed, counts.Applicable)}** ({Number(counts.Passed)} of {Number(counts.Applicable)} applicable cases), "
            + $"{Plural(counts.Failed, "case fails", "cases fail")}.";
    }

    private static string XmlEditions(FigureResults results)
    {
        var counts = results.Get($"{XmlSuite} (editions one to four)");
        return $"**Rate: {Rate(counts.Passed, counts.Applicable)}** ({Number(counts.Passed)} of {Number(counts.Applicable)} applicable cases).";
    }

    private static string XmlValidation(FigureResults results)
    {
        var counts = results.Get($"{XmlSuite} (DTD validation)");
        return $"**Validation rate: {Rate(counts.Passed, counts.Applicable)}** ({Number(counts.Passed)} of {Number(counts.Applicable)} applicable cases). "
            + $"The selection has {Number(counts.Applicable + counts.Skipped)} valid and invalid cases; "
            + $"{Number(counts.Skipped)} cases are not run and {Plural(counts.Failed, "case fails", "cases fail")}.";
    }

    private static string SchematronSuiteText(FigureResults results, string root)
    {
        var counts = results.Get(SchematronSuite);
        var (entries, files) = Baseline(root, "schematron-conformance");
        return $"**{Number(counts.Passed)} of {Number(counts.Applicable)} applicable cases pass, a rate of {Rate(counts.Passed, counts.Applicable)}** "
            + $"on `{results.TargetFramework}`, the leg that runs the suites. The other cases are the {Number(counts.Failed)} known failures below, "
            + "and the excluded cases listed below do not count. Every known failure is a case of the committed baseline in "
            + $"`tests/conformance/baselines/schematron-conformance/` ({Number(entries)} baseline entries in {Number(files)} files, one file per test set), "
            + "linked to an issue; a regression and an unexpected pass fail the run.";
    }

    // A test set without applicable cases holds only excluded cases and has no row.
    private static string SchematronSets(FigureResults results)
    {
        var builder = new StringBuilder("| Test set | Applicable | Passed | Rate |\n| --- | --- | --- | --- |");
        foreach (
            var (testSet, counts) in results
                .CountsOfTestSets(SchematronSuite)
                .Where(s => s.Counts.Applicable > 0)
                .OrderBy(s => s.TestSet, StringComparer.Ordinal)
        )
        {
            builder.Append(
                CultureInfo.InvariantCulture,
                $"\n| `{testSet}` | {counts.Applicable} | {counts.Passed} | {Rate(counts.Passed, counts.Applicable)} |"
            );
        }

        return builder.ToString();
    }

    private static string En16931Extended(FigureResults results)
    {
        var edifact = results.Get($"{En16931Suite}, edifact");
        var ubl = results.Get($"{En16931Suite}, ubl-testfiles");
        return $"**{Number(edifact.Passed)} of {Number(edifact.Applicable)} EDIFACT examples and {Number(ubl.Passed)} of {Number(ubl.Applicable)} UBL test files pass, "
            + $"a rate of {Rate(edifact.Passed + ubl.Passed, edifact.Applicable + ubl.Applicable)}** on `{results.TargetFramework}`.";
    }

    private static string RootTable(FigureResults results, string root)
    {
        var builder = new StringBuilder(
            "| Suite | Package | Applicable | Passed | Rate | Measured with |\n| --- | --- | ---: | ---: | ---: | --- |"
        );

        void Row(string suite, string package, SuiteCounts counts, string measuredWith) =>
            builder.Append(
                CultureInfo.InvariantCulture,
                $"\n| {suite} | `NetEvolve.Schemas.{package}` | {Number(counts.Applicable)} | {Number(counts.Passed)} | {Rate(counts.Passed, counts.Applicable)} | {measuredWith} |"
            );

        static string Project(string package, string filter) =>
            $"`NetEvolve.Schemas.{package}.Tests.Integration`, filter `{filter}`";

        var xml = results.Get(XmlSuite);
        var validation = results.Get($"{XmlSuite} (DTD validation)");
        var xpath = results.Get(XpathSuite);
        var schematron = results.Get(SchematronSuite);
        var xsd10Schema = results.Get($"{XsdSuite}1.0 schema tests");
        var xsd10Instance = results.Get($"{XsdSuite}1.0 instance tests");
        var xsd11Schema = results.Get($"{XsdSuite}1.1 schema tests");
        var xsd11Instance = results.Get($"{XsdSuite}1.1 instance tests");
        var xsd11 = new SuiteCounts(
            xsd11Schema.Passed + xsd11Instance.Passed,
            xsd11Schema.Failed + xsd11Instance.Failed,
            xsd11Schema.Skipped + xsd11Instance.Skipped
        );

        Row(
            "W3C XML Conformance Test Suite (xmlconf), non-validating reader",
            "Xml",
            xml,
            $"[Xml package readme](src/NetEvolve.Schemas.Xml/README.md#conformance); {Number(Baseline(root, "xmlconf").Entries)} baselined cases in `tests/conformance/baselines/xmlconf`"
        );
        Row(
            "xmlconf, DTD validation",
            "Xml",
            validation,
            $"{Project("Xml", "/*/*/*Xml*Conf*SuiteTests/*")}; {Number(validation.Failed)} baselined, {Number(validation.Skipped)} skipped"
        );
        Row(
            "W3C QT3 test suite, XPath 2.0 selection",
            "XPath",
            xpath,
            $"{Project("XPath", "/*/*Conformance*/*/*")}; {Number(Baseline(root, "qt3").Entries)} baselined cases in `tests/conformance/baselines/qt3`, {Number(xpath.Skipped)} skipped"
        );
        Row(
            "W3C XML Schema Test Suite (XSTS) 1.0, schema tests",
            "Xsd",
            xsd10Schema,
            $"{Project("Xsd", "/*/*Conformance*/*/*")}; {Number(xsd10Schema.Failed)} baselined cases"
        );
        Row(
            "XSTS 1.0, instance tests",
            "Xsd",
            xsd10Instance,
            $"same run; {Number(xsd10Instance.Failed)} baselined cases"
        );
        Row("XSTS 1.1, schema and instance tests", "Xsd", xsd11, $"same run; {Number(xsd11.Failed)} baselined cases");
        Row(
            "Schematron conformance suite 2.0, bindings `xslt-1` and `xslt-2`",
            "Schematron",
            schematron,
            $"{Project("Schematron", "/*/*Conformance*/*/*")}; {Number(Baseline(root, "schematron-conformance").Entries)} baselined cases in `tests/conformance/baselines/schematron-conformance`, excluded cases are listed in the [Schematron package readme](src/NetEvolve.Schemas.Schematron/README.md#excluded-cases)"
        );
        Row(
            "EN 16931 (CEN) validation artefacts 1.3.17, golden tests",
            "Schematron",
            results.Get(En16931Suite),
            $"{Project("Schematron", "/*/*/En16931GoldenTests/*")}; no baselined cases"
        );
        Row(
            "EN 16931 (CEN) 1.3.17, EDIFACT binding, ISO 20625 XML examples",
            "Schematron",
            results.Get($"{En16931Suite}, edifact"),
            $"{Project("Schematron", "/*/*/En16931ExtendedGoldenTests/*")}; no baselined cases"
        );
        Row(
            "EN 16931 (CEN) 1.3.17, UBL rule set, complete invoices of `test/testfiles`",
            "Schematron",
            results.Get($"{En16931Suite}, ubl-testfiles"),
            "same run; no baselined cases"
        );

        return builder.ToString();
    }

    private static string XPath20(FigureResults results, string root)
    {
        var counts = results.Get(XpathSuite);
        var directory = Path.Combine(root, "tests", "conformance", "baselines", "qt3");
        var files = Directory.GetFiles(directory, "*.txt");
        var entries = files.Sum(f => File.ReadLines(f).Count(l => l.Trim().Length > 0));

        return $"**{Number(counts.Passed)} of {Number(counts.Applicable)} decided cases pass, a rate of {Rate(counts.Passed, counts.Applicable)}** "
            + $"on `{results.TargetFramework}`, the leg that runs the suites by default. The other {Number(counts.Failed)} are known failures, "
            + $"and {Number(counts.Skipped)} skipped cases do not count. The {Number(entries)} baseline entries are the files of "
            + $"`tests/conformance/baselines/qt3`, one file per test set ({Number(files.Length)} test sets), "
            + "and the run fails on a regression and on a listed case that passes.";
    }

    private static string XQuery10(FigureResults results, string root)
    {
        var counts = results.Get("NetEvolve.Schemas.XQuery XQuery 1.0");
        var (entries, files) = Baseline(root, "qt3-xq10");
        return $"{Statement(counts)} on `{results.TargetFramework}`. The other {Number(counts.Failed)} are known failures, "
            + $"and {Number(counts.Skipped)} skipped cases do not count. The {Number(entries)} baseline entries are the files of "
            + $"`tests/conformance/baselines/qt3-xq10`, one file per test set that has a known failure ({Number(files)} test sets), "
            + "and the run fails on a regression and on a listed case that passes.";
    }

    private static string XPath3Tiers(FigureResults results, string root)
    {
        var builder = new StringBuilder(
            "| Tier | New cases | Pass | Fail | Skipped | Rate | Baseline |\n| --- | ---: | ---: | ---: | ---: | ---: | --- |"
        );
        foreach (var (label, directory) in new[] { ("XPath 3.0", "qt3-xp30"), ("XPath 3.1", "qt3-xp31") })
        {
            var counts = results.Get($"{XpathSuite} {label} tier");
            var files = Directory.GetFiles(Path.Combine(root, "tests", "conformance", "baselines", directory), "*.txt");
            var entries = files.Sum(f => File.ReadLines(f).Count(l => l.Trim().Length > 0));
            builder.Append(
                CultureInfo.InvariantCulture,
                $"\n| {label} | {Number(counts.Passed + counts.Failed + counts.Skipped)} | {Number(counts.Passed)} | {Number(counts.Failed)} | {Number(counts.Skipped)} | {Rate(counts.Passed, counts.Applicable)} | {Number(entries)} baseline entries in `tests/conformance/baselines/{directory}` |"
            );
        }

        return builder.ToString();
    }

    private static string XPath40Qt4(FigureResults results, string root)
    {
        var counts = results.Get("NetEvolve.Schemas.XPath XPath 4.0 QT4 selection");
        var files = Directory.GetFiles(Path.Combine(root, "tests", "conformance", "baselines", "qt4"), "*.txt");
        var entries = files.Sum(f => File.ReadLines(f).Count(l => l.Trim().Length > 0));
        return $"**{Number(counts.Passed)} of {Number(counts.Applicable)} decided cases pass, a rate of {Rate(counts.Passed, counts.Applicable)}** "
            + $"on `{results.TargetFramework}`. The other {Number(counts.Failed)} are known failures, "
            + $"and {Number(counts.Skipped)} skipped cases do not count. The {Number(entries)} baseline entries are the files of "
            + $"`tests/conformance/baselines/qt4`, one file per test set that has a known failure ({Number(files.Length)} of the selected test sets), "
            + "and the run fails on a regression and on a listed case that passes.";
    }

    private static string XsdTable(FigureResults results, string version)
    {
        var schema = results.Get($"{XsdSuite}{version} schema tests");
        var instance = results.Get($"{XsdSuite}{version} instance tests");
        var builder = new StringBuilder(
            "| Part | Applicable | Passed | Known failures | Rate |\n| --- | --- | --- | --- | --- |\n"
        );
        Row(builder, "Schema tests", schema).Append('\n');
        Row(builder, "Instance tests", instance).Append('\n');
        return Row(
                builder,
                "Both",
                new SuiteCounts(schema.Passed + instance.Passed, schema.Failed + instance.Failed, 0)
            )
            .ToString();
    }

    private static StringBuilder Row(StringBuilder builder, string label, SuiteCounts counts) =>
        builder.Append(
            CultureInfo.InvariantCulture,
            $"| {label} | {counts.Applicable} | {counts.Passed} | {counts.Failed} | {Rate(counts.Passed, counts.Applicable)} |"
        );
}
