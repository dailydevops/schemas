namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

using System.Text.RegularExpressions;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Static;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;

/// <summary>
/// Selects the XQuery 1.0 cases of the QT3 catalog. A case is an XQuery 1.0 case when it carries a spec dependency and every spec dependency
/// (set level and case level, combined with AND) accepts <c>XQ10</c> or <c>XQ10+</c>; <c>satisfied="false"</c> negates. A case without a spec
/// dependency is not applicable, because the catalog does not say which language it is for. An included case is one that no entry of
/// <see cref="Qt3Xq10Exclusions"/> removes; an excluded case carries the text of each entry that applies.
/// </summary>
internal static partial class Qt3Xq10Selector
{
    private static readonly char[] Separators = [' ', '\t', '\r', '\n'];

    private static readonly Regex Collection = CollectionPattern();

    private static readonly Regex YearLimit = YearLimitPattern();

    // The year 25252734927766555 of the cbcl cases has 17 digits, the largest year of the library, and the cases expect FODT0001 for it.
    [GeneratedRegex(@"25252734927766555", RegexOptions.CultureInvariant)]
    private static partial Regex YearLimitPattern();

    [GeneratedRegex(@"(?<![\w.-])(?:fn:)?(?:uri-)?collection\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex CollectionPattern();

    /// <summary>Reads the catalog of a suite directory and selects its XQuery 1.0 cases.</summary>
    /// <param name="suiteRoot">The suite directory that holds <c>catalog.xml</c>.</param>
    /// <returns>The selection.</returns>
    public static Qt3Xq10Selection Select(string suiteRoot) =>
        Select(Qt3CatalogReader.Read(suiteRoot), Qt3Xq10ModuleScan.Scan(suiteRoot));

    /// <summary>Selects the XQuery 1.0 cases of the test sets.</summary>
    /// <param name="testSets">The test sets.</param>
    /// <param name="moduleCases">The ids of the cases that need module files.</param>
    /// <returns>The selection.</returns>
    public static Qt3Xq10Selection Select(IReadOnlyList<Qt3TestSet> testSets, IReadOnlySet<string> moduleCases)
    {
        var selected = new List<Qt3Case>();
        var excluded = new List<Qt3Exclusion>();
        var notApplicable = 0;
        foreach (var set in testSets)
        {
            foreach (var testCase in set.Cases)
            {
                if (!IsXQuery10(set.Dependencies, testCase.Dependencies))
                {
                    notApplicable++;
                    continue;
                }

                var reasons = new List<string>();
                CollectUnmet(set.Dependencies, reasons);
                CollectUnmet(testCase.Dependencies, reasons);
                CollectAssertion(testCase.Assertion, reasons);
                if (UsesCollection(testCase))
                {
                    reasons.Add(Qt3Xq10Exclusions.Find("query", "fn:collection").Text);
                }

                if (QueryText(testCase) is var query && YearLimit.IsMatch(query))
                {
                    reasons.Add(Qt3Xq10Exclusions.Find("query", "year of 17 digits").Text);
                }

                if (Qt3Xq10Exclusions.TryFind("case", testCase.Id) is { } caseRule)
                {
                    reasons.Add(caseRule.Text);
                }

                if (moduleCases.Contains(testCase.Id))
                {
                    reasons.Add(Qt3Xq10Exclusions.Find("module", "module files").Text);
                }

                if (reasons.Count == 0)
                {
                    selected.Add(testCase);
                }
                else
                {
                    excluded.Add(
                        new Qt3Exclusion(testCase.Id, string.Join("; ", reasons.Distinct(StringComparer.Ordinal)))
                    );
                }
            }
        }
        return new Qt3Xq10Selection(new Qt3Selection(selected, excluded), notApplicable);
    }

    private static bool IsXQuery10(IReadOnlyList<Qt3Dependency> set, IReadOnlyList<Qt3Dependency> testCase)
    {
        var positive = false;
        foreach (var dependency in set.Concat(testCase))
        {
            if (dependency.Type != "spec")
            {
                continue;
            }

            var tokens = dependency.Value.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
            if ((Array.IndexOf(tokens, "XQ10") >= 0 || Array.IndexOf(tokens, "XQ10+") >= 0) != dependency.Satisfied)
            {
                return false;
            }

            positive |= dependency.Satisfied;
        }
        return positive;
    }

    private static void CollectUnmet(IReadOnlyList<Qt3Dependency> dependencies, List<string> reasons)
    {
        foreach (var dependency in dependencies)
        {
            if (!dependency.Satisfied)
            {
                continue;
            }

            var tokens = dependency.Value.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
            var rule = dependency.Type switch
            {
                "feature" => Qt3Xq10Exclusions.TryFind("feature", dependency.Value),
                "xml-version" when Array.TrueForAll(tokens, static t => t == "1.1") => Qt3Xq10Exclusions.Find(
                    "xml-version",
                    "1.1"
                ),
                // XML 1.0 up to the fourth edition has narrower name characters; the names of the engine follow the fifth edition.
                "xml-version" when Array.TrueForAll(tokens, static t => t == "1.0:4-") => Qt3Xq10Exclusions.Find(
                    "xml-version",
                    "1.0:4-"
                ),
                // Only XSD 1.0 is supported; an XSD 1.1 only case is not applicable.
                "xsd-version" when Array.IndexOf(tokens, "1.0") < 0 => Qt3Xq10Exclusions.Find("xsd-version", "1.1"),
                // NFC, NFD, NFKC, NFKD and FULLY-NORMALIZED are supported (DEF-75, #87); a case for another form is not applicable.
                "unicode-normalization-form"
                    when !Array.TrueForAll(tokens, static t =>
                        t is "NFC" or "NFD" or "NFKC" or "NFKD" or "FULLY-NORMALIZED"
                    ) => Qt3Xq10Exclusions.Find("unicode-normalization-form", "FULLY-NORMALIZED"),
                _ => null,
            };
            if (rule is not null)
            {
                reasons.Add(rule.Text);
            }
        }
    }

    private static void CollectAssertion(Qt3Assertion assertion, List<string> reasons)
    {
        var rule = Qt3Xq10Exclusions.TryFind("assertion", assertion.Kind);
        if (rule is not null)
        {
            reasons.Add(rule.Text);
        }

        if (assertion.Children is not null)
        {
            foreach (var child in assertion.Children)
            {
                CollectAssertion(child, reasons);
            }
        }
    }

    // The text checked is the query, never the description.
    private static bool UsesCollection(Qt3Case testCase) => Collection.IsMatch(QueryText(testCase));

    private static string QueryText(Qt3Case testCase) =>
        testCase.QueryFile is not null && File.Exists(testCase.QueryFile)
            ? File.ReadAllText(testCase.QueryFile)
            : testCase.Query;
}
