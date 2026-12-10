namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Exclusions;

using System.Text;
using System.Text.RegularExpressions;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Selections;

/// <summary>
/// The committed exclusion files of the XPath 3.0 and 3.1 selections, one directory per level under <c>Qt3/Exclusions/Xp3</c>: one
/// tab-separated line per excluded case, <c>case id, reason, DEF IDs</c>. The files are the record of what is excluded and why; a test
/// keeps them equal to the cases the selector of <see cref="Qt3Xp3Selector"/> removes.
/// </summary>
/// <remarks>
/// Limitation: no case of the pinned suite needs a language other than English for fn:format-integer, fn:format-date,
/// fn:format-dateTime, or fn:format-time that the library lacks, and none needs a non-Gregorian calendar the library lacks, so no entry
/// names DEF-70, DEF-71, or DEF-72 today; the guard accepts these IDs so an entry can name them once a case does.
/// </remarks>
internal static partial class Qt3Xp3ExclusionFiles
{
    /// <summary>The deferred features an entry may name.</summary>
    public static readonly string[] AllowedDefIds =
    [
        "DEF-40",
        "DEF-41",
        "DEF-42",
        "DEF-43",
        "DEF-44",
        "DEF-45",
        "DEF-46",
        "DEF-47",
        "DEF-48",
        "DEF-49",
        "DEF-68",
        "DEF-69",
        "DEF-70",
        "DEF-71",
        "DEF-72",
        "DEF-73",
        "DEF-74",
        "DEF-76",
    ];

    private const string Spec = "spec ";

    private static readonly string[] Rules = [.. RuleEntries()];

    public static string DirectoryOf(Qt3SpecLevel level) =>
        Path.Combine(
            Qt3Suite.RepositoryRoot,
            "tests",
            "NetEvolve.Schemas.XPath.Tests.Integration",
            "Qt3",
            "Exclusions",
            "Xp3",
            level == Qt3SpecLevel.XPath30 ? "xp30" : "xp31"
        );

    /// <summary>Finds the deferred features of a reason.</summary>
    /// <param name="reason">The reason of an exclusion.</param>
    /// <returns>The DEF IDs, sorted, <c>,</c>-separated.</returns>
    public static string DefIdsOf(string reason) =>
        string.Join(
            ",",
            DefPattern()
                .Matches(reason)
                .Select(static m => m.Value)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
        );

    /// <summary>Gets the file a case goes to: a case of another language or version first, then the lowest DEF ID, then its rule.</summary>
    /// <param name="reason">The reason of an exclusion.</param>
    /// <returns>The file name.</returns>
    public static string FileOf(string reason)
    {
        if (reason.StartsWith(Spec, StringComparison.Ordinal))
        {
            return reason.Contains("XQuery or XSLT only", StringComparison.Ordinal)
                ? "spec-xquery-or-xslt-only.txt"
                : "spec-other-xpath-version.txt";
        }

        var defs = DefIdsOf(reason);
        if (defs.Length > 0)
        {
            return $"def-{defs.Split(',')[0]["DEF-".Length..]}.txt";
        }

        return reason switch
        {
            _ when reason.StartsWith("xml-version", StringComparison.Ordinal) => "xml-1.1.txt",
            _ when reason.StartsWith("xsd-version", StringComparison.Ordinal) => "xsd-1.1.txt",
            _ when reason.StartsWith("unicode-normalization-form", StringComparison.Ordinal) =>
                "unicode-normalization-form.txt",
            _ when reason.StartsWith("feature fn-transform-XSLT30", StringComparison.Ordinal) =>
                "fn-transform-xslt30.txt",
            _ when reason.StartsWith("feature remote_http", StringComparison.Ordinal) => "remote-http.txt",
            _ => "host-collation.txt",
        };
    }

    /// <summary>Builds the file contents from the excluded cases.</summary>
    /// <param name="excluded">The excluded cases.</param>
    /// <returns>The text per file name, with <c>\n</c> line endings.</returns>
    public static SortedDictionary<string, string> Format(IEnumerable<Qt3Exclusion> excluded)
    {
        var files = new SortedDictionary<string, StringBuilder>(StringComparer.Ordinal);
        foreach (var exclusion in excluded)
        {
            var file = FileOf(exclusion.Reason);
            if (!files.TryGetValue(file, out var text))
            {
                files.Add(file, text = new StringBuilder());
            }
            _ = text.Append(exclusion.CaseId)
                .Append('\t')
                .Append(exclusion.Reason)
                .Append('\t')
                .Append(DefIdsOf(exclusion.Reason))
                .Append('\n');
        }
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in files)
        {
            result.Add(pair.Key, pair.Value.ToString());
        }
        return result;
    }

    /// <summary>Loads every entry of every <c>.txt</c> file of the level.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The entries, file by file in name order.</returns>
    public static List<Qt3Xp3ExclusionEntry> Load(Qt3SpecLevel level)
    {
        var entries = new List<Qt3Xp3ExclusionEntry>();
        var directory = DirectoryOf(level);
        if (!Directory.Exists(directory))
        {
            return entries;
        }
        var files = Directory.GetFiles(directory, "*.txt");
        Array.Sort(files, StringComparer.Ordinal);
        foreach (var file in files)
        {
            foreach (var line in File.ReadAllLines(file))
            {
                var columns = line.Split('\t');
                if (columns.Length != 3)
                {
                    throw new FormatException($"{Path.GetFileName(file)}: expected three columns: {line}");
                }
                entries.Add(new Qt3Xp3ExclusionEntry(columns[0], columns[1], columns[2]));
            }
        }
        return entries;
    }

    /// <summary>
    /// Finds the entries that break the rules: a reason, a known DEF ID, the DEF ID of every deferred feature the reason names, and
    /// for every part of the reason either a deferred feature or one of the rules without one.
    /// </summary>
    /// <param name="entries">The entries.</param>
    /// <returns>One message per violation; empty when the entries are valid.</returns>
    public static List<string> Validate(IEnumerable<Qt3Xp3ExclusionEntry> entries)
    {
        var problems = new List<string>();
        foreach (var entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry.Reason))
            {
                problems.Add($"{entry.CaseId}: no reason");
                continue;
            }

            var defs = entry.DefIds.Split([','], StringSplitOptions.RemoveEmptyEntries);
            foreach (var def in defs)
            {
                if (Array.IndexOf(AllowedDefIds, def) < 0)
                {
                    problems.Add($"{entry.CaseId}: unknown deferred feature {def}");
                }
            }
            // The reason of a rule can hold "; " itself, so the rules are cut out before the parts are split.
            var rest = entry.Reason;
            foreach (var rule in Rules)
            {
                rest = rest.Replace(rule, "", StringComparison.Ordinal);
            }
            foreach (var part in rest.Split(["; "], StringSplitOptions.RemoveEmptyEntries))
            {
                var named = DefPattern().Match(part);
                if (named.Success)
                {
                    if (Array.IndexOf(defs, named.Value) < 0)
                    {
                        problems.Add($"{entry.CaseId}: {part} needs {named.Value}");
                    }
                }
                else if (!part.StartsWith(Spec, StringComparison.Ordinal) && part.Trim().Length > 0)
                {
                    problems.Add($"{entry.CaseId}: no deferred feature and no rule for: {part}");
                }
            }
        }
        return problems;
    }

    /// <summary>Finds the cases that are both excluded and in a baseline.</summary>
    /// <param name="excluded">The excluded case ids.</param>
    /// <param name="baseline">The baseline case ids.</param>
    /// <returns>The overlap, sorted.</returns>
    public static List<string> Overlap(IEnumerable<string> excluded, IEnumerable<string> baseline) =>
        [.. excluded.Intersect(baseline, StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    [GeneratedRegex(@"DEF-\d+", RegexOptions.CultureInvariant)]
    private static partial Regex DefPattern();

    private static bool IsRule(string part) =>
        Array.Exists(Rules, rule => part.StartsWith(rule, StringComparison.Ordinal));

    // The reasons of the entries without a deferred feature, as the selector writes them: "<key>: <reason>".
    private static IEnumerable<string> RuleEntries()
    {
        foreach (var entry in Qt3Xp3Exclusions.All)
        {
            if (entry.DefId is null && entry.Kind == Qt3ExclusionKind.Dependency)
            {
                yield return $"{entry.Key}: {entry.Reason}";
            }
        }
    }
}
