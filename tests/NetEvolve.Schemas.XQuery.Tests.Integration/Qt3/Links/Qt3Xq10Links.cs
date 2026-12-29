namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Links;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

/// <summary>
/// Links every baseline entry to an open issue, as the XPath tiers do (<c>known-failure-links.tsv</c>: case id, <c>#issue</c>, reason, tab
/// separated; <c>known-open-issues.lst</c>: the open issue numbers). A case that a language slice of #46 will make pass links the issue of that
/// slice: by its test set first, then by the construct its query uses. A case that fails for a defect of the XPath engine links the open issue
/// that the XPath baseline (<c>tests/conformance/baselines/qt3</c>) names for the same case.
/// </summary>
internal static class Qt3Xq10Links
{
    private const string Header =
        "# Open issues that the baseline links; refreshed by hand when a linked issue closes.\n";

    private static readonly Regex Comments = new(
        @"\(:(?:(?!\(:).)*?:\)",
        RegexOptions.CultureInvariant | RegexOptions.Singleline
    );

    private static readonly (string Pattern, int Issue)[] SetRules =
    [
        (@"^prod-(ForClause|LetClause|WhereClause|FLWORExpr|PositionalVar)", 2793),
        (@"^prod-TypeswitchExpr", 2795),
        (@"^prod-(OrderedExpr|UnorderedExpr|Pragma|ExtensionExpr|ValidateExpr|SchemaImport)", 2796),
        (@"^prod-Comp\w*Constructor", 2798),
        (@"^prod-(DirElemConstructor|DirElemContent|DirAttributeList|DirectConstructor|DirElemContent)", 2799),
        (@"^prod-VarDecl", 2801),
        (@"^prod-FunctionDecl", 2802),
        (@"^prod-(ModuleImport|ModuleDecl|LibraryModule)", 2803),
    ];

    private static readonly (Regex Pattern, int Issue)[] QueryRules =
    [
        (new Regex(@"\bdeclare\s+function\b", RegexOptions.CultureInvariant), 2802),
        (new Regex(@"\bdeclare\s+variable\b", RegexOptions.CultureInvariant), 2801),
        (new Regex(@"\bimport\s+module\b|\bmodule\s+namespace\b", RegexOptions.CultureInvariant), 2803),
        (new Regex(@"\btypeswitch\s*\(", RegexOptions.CultureInvariant), 2795),
        (
            new Regex(
                @"\b(ordered|unordered)\s*\{|\bvalidate\b|\bimport\s+schema\b|\(#",
                RegexOptions.CultureInvariant
            ),
            2796
        ),
        (new Regex(@"\b(for|let|some|every)\s+\$[\w:.-]+\s+(as|in|at|:=)", RegexOptions.CultureInvariant), 2793),
    ];

    // Defects of the engine that the slices do not fix; each has its own bug issue.
    private static readonly (Regex Pattern, int Issue)[] DefectRules =
    [
        (new Regex(@"(^|[^\w:-])namespace\s*::", RegexOptions.CultureInvariant), 2872),
    ];

    private static readonly Dictionary<int, string> Reasons = new()
    {
        [2872] = "The namespace axis is accepted where XPST0003 is expected.",
        [2931] = "The case needs a static base URI that the runner does not pass for a case without one.",
        [2917] = "Two attribute nodes with the same name that are copied into an element do not raise XQDY0025.",
        [2918] = "A text constructor with an empty string does not yield a zero-length text node.",
        [3028] =
            "Left after the prolog settings reach constructed nodes: the case needs a schema type (XQTY0086, XPST0008), or an unusable xml:base to be answered as the URI or as empty.",
        [3131] = "The case needs a source validated against a schema, and the engine is not schema-aware.",
        [2933] = "The case uses a direct constructor and fails for a gap of the engine outside the constructors.",
        [2873] = "The case calls fn:string-join with one argument, which XQuery 1.0 does not have.",
        [2790] = "The main module body, the version declaration, or a string literal is not handled yet.",
        [2793] = "The FLWOR clauses for, let, where, return, and the positional variable are not implemented yet.",
        [2794] = "The FLWOR order by clause is not implemented yet.",
        [2795] = "The typeswitch expression is not implemented yet.",
        [2796] =
            "Ordered and unordered expressions, pragmas, or the rejection of schema features are not implemented yet.",
        [2798] = "The computed constructors are not implemented yet.",
        [2799] = "The direct element and attribute constructors are not implemented yet.",
        [2801] = "The global and external variable declarations are not implemented yet.",
        [2802] = "The user-defined functions are not implemented yet.",
        [2803] = "The library modules and import module are not implemented yet.",
        [3065] =
            "The location hints of import schema are not validated, so XQST0009 is raised where XQST0046 is expected.",
        [3289] = "A variable that references itself raises XQST0054 where XPST0008 is expected.",
    };

    private static Dictionary<string, (int Issue, string Reason)>? s_xpathLinks;

    /// <summary>The links file: one line per baseline entry, case id, <c>#issue</c> and reason separated by tabs.</summary>
    public static string LinksPath { get; } = Path.Combine(Qt3Xq10Suite.BaselineDirectory, "known-failure-links.tsv");

    /// <summary>The committed list of known open issue numbers, one per line; the guard never asks GitHub.</summary>
    public static string OpenIssuesPath { get; } =
        Path.Combine(Qt3Xq10Suite.BaselineDirectory, "known-open-issues.lst");

    /// <summary>Gets the issue of the slice that fixes a case, by its test set and by the construct its query uses.</summary>
    /// <param name="caseId">The case id.</param>
    /// <param name="query">The query text.</param>
    /// <returns>The issue number, <see langword="null"/> when no slice owns the case.</returns>
    public static int? IssueFor(string caseId, string query)
    {
        if (DefectOf(caseId) is { } defect)
        {
            return defect;
        }

        var testSet = Qt3Xq10Run.TestSetOf(caseId);
        var code = query;
        var previous = string.Empty;
        while (!string.Equals(previous, code, StringComparison.Ordinal))
        {
            previous = code;
            code = Comments.Replace(code, " ");
        }

        // A direct element case that also needs another slice, such as a prolog setter or a function declaration, waits for that slice.
        if (testSet.StartsWith("prod-Dir", StringComparison.Ordinal))
        {
            foreach (var (pattern, issue) in QueryRules)
            {
                if (pattern.IsMatch(code))
                {
                    return issue;
                }
            }
        }

        foreach (var (pattern, issue) in SetRules)
        {
            if (Regex.IsMatch(testSet, pattern, RegexOptions.CultureInvariant))
            {
                return issue;
            }
        }

        foreach (var (pattern, issue) in QueryRules)
        {
            if (pattern.IsMatch(code))
            {
                return issue;
            }
        }
        foreach (var (pattern, issue) in DefectRules)
        {
            if (pattern.IsMatch(code))
            {
                return issue;
            }
        }

        return null;
    }

    // Cases that stay failing on purpose; the reason replaces the one of the linked issue.
    private static readonly Dictionary<string, string> Deviations = new(StringComparer.Ordinal)
    {
        ["prod-DirElemContent/K2-DirectConElemContent-35"] =
            "Documented deviation (decision of #2933): the default construction mode is implementation-defined and stays strip; the case expects preserve.",
    };

    // Cases that fail for a named defect, whatever construct their query uses.
    private static int? DefectOf(string caseId) =>
        caseId switch
        {
            "prod-BaseURIDecl/base-uri-26" or "prod-BaseURIDecl/K2-BaseURIProlog-5" => 2931,
            "prod-TreatExpr/treat-as-26" or "prod-TreatExpr/treat-as-27" => 2873,
            "prod-AxisStep.ancestor-or-self/K2-ancestor-or-selfAxis-6" or "prod-StepExpr/K2-Steps-35" => 2918,
            "prod-DirElemContent/Constr-cont-attr-7"
            or "prod-DirElemContent/Constr-cont-attr-8"
            or "fn-idref/fn-idref-dtd-8" => 2917,
            "misc-CombinedErrorCodes/XQST0046_01"
            or "prod-NodeTest/NodeTest013-2"
            or "fn-subsequence/fn-subsequence-mix-args-025"
            or "prod-DirElemContent/K2-DirectConElemContent-35"
            or "prod-NameTest/K2-NameTest-69"
            or "prod-NameTest/K2-NameTest-70"
            or "prod-NameTest/K2-NameTest-74"
            or "prod-NameTest/K2-NameTest-75"
            or "prod-NameTest/K2-NameTest-87"
            or "prod-NameTest/K2-NameTest-88"
            or "prod-NameTest/K2-NameTest-89"
            or "prod-NameTest/K2-NameTest-90"
            or "prod-NameTest/K2-NameTest-21"
            or "prod-NameTest/K2-NameTest-23"
            or "prod-NameTest/K2-NameTest-30"
            or "prod-NameTest/K2-NameTest-31"
            or "fn-id/K2-SeqIDFunc-4"
            or "fn-id/K2-SeqIDFunc-5"
            or "fn-id/K2-SeqIDFunc-6"
            or "fn-id/K2-SeqIDFunc-7"
            or "fn-id/fn-id-4"
            or "fn-idref/fn-idref-4" => 2933,
            "misc-CombinedErrorCodes/XQST0046_09" => 3065,
            "misc-CombinedErrorCodes/XQTY0086_1"
            or "prod-DirElemContent/Constr-cont-constrmod-9"
            or "prod-DirElemContent/Constr-cont-constrmod-10"
            or "prod-DirElemContent/Constr-cont-nsmode-7"
            or "prod-DirElemContent/Constr-cont-nsmode-8"
            or "prod-DirElemContent/Constr-cont-nsmode-10"
            or "prod-ForClause/ForExprType009"
            or "misc-CombinedErrorCodes/XQTY0086_2"
            or "misc-CombinedErrorCodes/XQTY0086_3" => 3131,
            "misc-StaticContext/static-context-1" => 3028,
            "prod-VarDecl/K-InternalVariablesWith-15a" => 3289,
            _ => null,
        };

    /// <summary>Writes the links file and the open issues list for the failing cases.</summary>
    /// <param name="failing">The included cases that do not pass.</param>
    /// <exception cref="InvalidOperationException">A case has no issue to link.</exception>
    public static void Write(IEnumerable<Qt3Case> failing)
    {
        var lines = new List<(string Id, int Issue, string Reason)>();
        var unplaced = new List<string>();
        foreach (var testCase in failing)
        {
            var query =
                testCase.QueryFile is not null && File.Exists(testCase.QueryFile)
                    ? File.ReadAllText(testCase.QueryFile)
                    : testCase.Query;
            if (IssueFor(testCase.Id, query) is { } issue)
            {
                lines.Add((testCase.Id, issue, Deviations.GetValueOrDefault(testCase.Id) ?? Reasons[issue]));
            }
            else if (XPathLinks().TryGetValue(testCase.Id, out var link))
            {
                lines.Add((testCase.Id, link.Issue, link.Reason));
            }
            else
            {
                unplaced.Add(testCase.Id);
            }
        }

        if (unplaced.Count > 0)
        {
            throw new InvalidOperationException(
                $"{unplaced.Count} cases link no issue:\n{string.Join('\n', unplaced.Take(200))}"
            );
        }

        lines.Sort(static (l, r) => string.CompareOrdinal(l.Id, r.Id));
        var text = new StringBuilder();
        foreach (var (id, issue, reason) in lines)
        {
            _ = text.Append(id)
                .Append('\t')
                .Append('#')
                .Append(issue.ToString(CultureInfo.InvariantCulture))
                .Append('\t')
                .Append(reason)
                .Append('\n');
        }

        var utf8 = new UTF8Encoding(false);
        File.WriteAllText(LinksPath, text.ToString(), utf8);
        var open = new StringBuilder(Header);
        foreach (var issue in lines.Select(l => l.Issue).Distinct().OrderBy(i => i))
        {
            _ = open.Append(issue.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }

        File.WriteAllText(OpenIssuesPath, open.ToString(), utf8);
    }

    internal static List<(string CaseId, int Issue)> ParseLinks(string text) =>
        [.. ParseLinkLines(text).Select(l => (l.CaseId, l.Issue))];

    internal static HashSet<int> ParseIssues(string text) =>
        [.. DataLines(text).Select(line => int.Parse(line, NumberStyles.None, CultureInfo.InvariantCulture))];

    internal static List<string> Verify(
        IReadOnlyCollection<string> baselineIds,
        List<(string CaseId, int Issue)> links,
        HashSet<int> openIssues
    )
    {
        var linked = new HashSet<string>(links.Select(link => link.CaseId), StringComparer.Ordinal);
        var baseline = new HashSet<string>(baselineIds, StringComparer.Ordinal);
        var problems = baselineIds
            .Where(id => !linked.Contains(id))
            .Select(id => $"The baseline entry '{id}' links no issue.")
            .ToList();
        foreach (var (caseId, issue) in links)
        {
            if (!baseline.Contains(caseId))
            {
                problems.Add($"The link of '{caseId}' to #{issue} has no baseline entry; remove it.");
            }

            if (!openIssues.Contains(issue))
            {
                problems.Add($"'{caseId}' links #{issue}, which is not in known-open-issues.lst.");
            }
        }

        return problems;
    }

    // The links of the XPath 2.0 baseline: the same case fails there for a defect of the XPath engine.
    private static Dictionary<string, (int Issue, string Reason)> XPathLinks() => s_xpathLinks ??= ReadXPathLinks();

    private static Dictionary<string, (int Issue, string Reason)> ReadXPathLinks()
    {
        var links = new Dictionary<string, (int, string)>(StringComparer.Ordinal);
        foreach (var tier in new[] { "qt3", "qt3-xp30", "qt3-xp31" })
        {
            var path = Path.Combine(
                Qt3Xq10Suite.RepositoryRoot,
                "tests",
                "conformance",
                "baselines",
                tier,
                "known-failure-links.tsv"
            );
            if (File.Exists(path))
            {
                foreach (var (caseId, issue, reason) in ParseLinkLines(File.ReadAllText(path)))
                {
                    _ = links.TryAdd(caseId, (issue, reason));
                }
            }
        }
        return links;
    }

    private static List<(string CaseId, int Issue, string Reason)> ParseLinkLines(string text)
    {
        var links = new List<(string, int, string)>();
        foreach (var line in DataLines(text))
        {
            var fields = line.Split('\t');
            if (
                fields.Length != 3
                || fields[0].Length == 0
                || string.IsNullOrWhiteSpace(fields[2])
                || fields[1].Length < 2
                || fields[1][0] != '#'
                || !int.TryParse(fields[1].AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var issue)
            )
            {
                throw new InvalidDataException($"Malformed link line '{line}': expected case id, #issue, reason.");
            }

            links.Add((fields[0], issue, fields[2]));
        }

        return links;
    }

    private static IEnumerable<string> DataLines(string text) =>
        text.Split('\n').Select(line => line.TrimEnd('\r')).Where(line => line.Length > 0 && line[0] != '#');
}
