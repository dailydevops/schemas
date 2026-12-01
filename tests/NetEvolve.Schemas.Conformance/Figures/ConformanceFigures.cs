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

    /// <summary>Gets the README, the block id, and the renderer of every generated block.</summary>
    public static IReadOnlyList<FigureBlock> Blocks { get; } =
    [
        new("src/NetEvolve.Schemas.XPath/README.md", "xpath20", XPath20),
        new("src/NetEvolve.Schemas.XPath/README.md", "xpath3-tiers", XPath3Tiers),
        new("src/NetEvolve.Schemas.Xsd/README.md", "xsd10", (results, _) => XsdTable(results, "1.0")),
        new("src/NetEvolve.Schemas.Xsd/README.md", "xsd11", (results, _) => XsdTable(results, "1.1")),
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

                var current = counts.GetValueOrDefault(suite);
                counts[suite] = root.GetProperty("status").GetString() switch
                {
                    "passed" or "unexpected-pass" => current with { Passed = current.Passed + 1 },
                    "pending" or "regression" => current with { Failed = current.Failed + 1 },
                    _ => current with { Skipped = current.Skipped + 1 },
                };
            }
        }

        return new FigureResults(targetFramework, counts);
    }

    /// <summary>Renders every block into the READMEs of a repository without writing a file.</summary>
    /// <param name="root">The repository root.</param>
    /// <param name="results">The counts of the run.</param>
    /// <returns>The new text of every README by path and the blocks that differ from the committed text.</returns>
    public static (Dictionary<string, string> Texts, List<StaleBlock> Stale) Generate(
        string root,
        FigureResults results
    )
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(results);

        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        var stale = new List<StaleBlock>();
        foreach (var block in Blocks)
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
