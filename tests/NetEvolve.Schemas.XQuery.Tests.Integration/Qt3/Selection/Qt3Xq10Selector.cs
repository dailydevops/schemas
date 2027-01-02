namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

using System.Text.RegularExpressions;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Static;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XQuery.Api;

/// <summary>
/// Selects the XQuery cases of the QT3 catalog for a language level. A case belongs to a level when it carries a spec dependency and every spec
/// dependency (set level and case level, combined with AND) accepts the level: <c>XQ10</c> or <c>XQ10+</c> for XQuery 1.0, and <c>XQ30</c>,
/// <c>XQ30+</c> or <c>XQ10+</c> for XQuery 3.0, and <c>XQ31</c>, <c>XQ31+</c>, <c>XQ30+</c> or <c>XQ10+</c> for XQuery 3.1, and <c>XQ40</c>, <c>XQ40+</c>, <c>XQ31+</c>, <c>XQ30+</c> or <c>XQ10+</c> for XQuery 4.0 (the catalog of the QT4 suite); <c>satisfied="false"</c> negates. A case without a spec
/// dependency is not applicable, because the catalog does not say which language it is for. An included case is one that no entry of
/// <see cref="Qt3Xq10Exclusions"/> removes; an excluded case carries the text of each entry that applies.
/// </summary>
internal static partial class Qt3Xq10Selector
{
    private static readonly char[] Separators = [' ', '\t', '\r', '\n'];

    private static readonly string[] XQuery10Tokens = ["XQ10", "XQ10+"];

    private static readonly string[] XQuery30Tokens = ["XQ30", "XQ30+", "XQ10+"];

    private static readonly string[] XQuery31Tokens = ["XQ31", "XQ31+", "XQ30+", "XQ10+"];

    private static readonly string[] XQuery40Tokens = ["XQ40", "XQ40+", "XQ31+", "XQ30+", "XQ10+"];

    private static readonly Regex Collection = CollectionPattern();

    private static readonly Regex YearLimit = YearLimitPattern();

    // The year 25252734927766555 of the cbcl cases has 17 digits, the largest year of the library, and the cases expect FODT0001 for it.
    [GeneratedRegex(@"25252734927766555", RegexOptions.CultureInvariant)]
    private static partial Regex YearLimitPattern();

    [GeneratedRegex(@"(?<![\w.-])(?:fn:)?(?:uri-)?collection\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex CollectionPattern();

    /// <summary>Reads the catalog of a suite directory and selects its XQuery cases of a level.</summary>
    /// <param name="suiteRoot">The suite directory that holds <c>catalog.xml</c>.</param>
    /// <param name="level">The language level.</param>
    /// <returns>The selection.</returns>
    public static Qt3Xq10Selection Select(string suiteRoot, XQueryVersion level = XQueryVersion.V10) =>
        Select(Qt3CatalogReader.Read(suiteRoot), level);

    /// <summary>Selects the XQuery cases of a level of the test sets.</summary>
    /// <param name="testSets">The test sets.</param>
    /// <param name="level">The language level.</param>
    /// <returns>The selection.</returns>
    public static Qt3Xq10Selection Select(IReadOnlyList<Qt3TestSet> testSets, XQueryVersion level = XQueryVersion.V10)
    {
        var accepted = level switch
        {
            XQueryVersion.V40 => XQuery40Tokens,
            XQueryVersion.V31 => XQuery31Tokens,
            XQueryVersion.V30 => XQuery30Tokens,
            _ => XQuery10Tokens,
        };
        var selected = new List<Qt3Case>();
        var excluded = new List<Qt3Exclusion>();
        var notApplicable = 0;
        foreach (var set in testSets)
        {
            foreach (var testCase in set.Cases)
            {
                if (!IsOfLevel(set.Dependencies, testCase.Dependencies, accepted))
                {
                    notApplicable++;
                    continue;
                }

                var reasons = new List<string>();
                CollectUnmet(set.Dependencies, reasons, level);
                CollectUnmet(testCase.Dependencies, reasons, level);
                CollectAssertion(testCase.Assertion, reasons);
                if (UsesCollection(testCase))
                {
                    reasons.Add(Qt3Xq10Exclusions.Find("query", "fn:collection").Text);
                }

                if (QueryText(testCase) is var query && YearLimit.IsMatch(query))
                {
                    reasons.Add(Qt3Xq10Exclusions.Find("query", "year of 17 digits").Text);
                }

                // The year of this case differs from the pattern above, and other cases that use it pass, so it is named by id.
                if (Qt3Xq10Exclusions.TryFind("limit-case", testCase.Id) is { } limitRule)
                {
                    reasons.Add(limitRule.Text);
                }

                // A case whose outcome depends on the operating system is left out on every one (#3735).
                if (Qt3Xq10Exclusions.TryFind("platform-case", testCase.Id) is { } platformRule)
                {
                    reasons.Add(platformRule.Text);
                }

                // The case exclusions hold for XQuery 1.0 only: missing 3.0 features and documented deviations.
                if (level == XQueryVersion.V10 && Qt3Xq10Exclusions.TryFind("case", testCase.Id) is { } caseRule)
                {
                    reasons.Add(caseRule.Text);
                }

                // The cases of the Duplicates test set are marked XQ30+ but use fn:sort and maps, which are XQuery 3.1; the UCA collation cases need a
                // collation that the library does not register. Both hold for the XQuery 3.x runs only (#3453).
                if (level == XQueryVersion.V30 && Qt3Xq10Exclusions.TryFind("case-30", testCase.Id) is { } case30Rule)
                {
                    reasons.Add(case30Rule.Text);
                }

                if (
                    level is XQueryVersion.V30 or XQueryVersion.V31
                    && Qt3Xq10Exclusions.TryFind("case-3x", testCase.Id) is { } case3xRule
                )
                {
                    reasons.Add(case3xRule.Text);
                }

                // Under XQuery 4.0 only: a case that would need file access outside the file test sets is left out, not granted it (#3574).
                if (level == XQueryVersion.V40 && Qt3Xq10Exclusions.TryFind("case-40", testCase.Id) is { } case40Rule)
                {
                    reasons.Add(case40Rule.Text);
                }

                // Named cases only: other cases with a unicode-version dependency hold with the pinned version.
                if (Qt3Xq10Exclusions.TryFind("unicode-version", testCase.Id) is { } unicodeRule)
                {
                    reasons.Add(unicodeRule.Text);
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

    private static bool IsOfLevel(
        IReadOnlyList<Qt3Dependency> set,
        IReadOnlyList<Qt3Dependency> testCase,
        string[] accepted
    )
    {
        var positive = false;
        foreach (var dependency in set.Concat(testCase))
        {
            if (dependency.Type != "spec")
            {
                continue;
            }

            var tokens = dependency.Value.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
            if (Array.Exists(tokens, t => Array.IndexOf(accepted, t) >= 0) != dependency.Satisfied)
            {
                return false;
            }

            positive |= dependency.Satisfied;
        }
        return positive;
    }

    private static void CollectUnmet(
        IReadOnlyList<Qt3Dependency> dependencies,
        List<string> reasons,
        XQueryVersion level
    )
    {
        foreach (var dependency in dependencies)
        {
            // Under XQuery 3.0, 3.1 and 4.0 the runner binds fn:transform (XSLT 3.0) and fn:load-xquery-module, so only a case that expects a processor
            // without that service is not applicable (#3453).
            if (
                !dependency.Satisfied
                && level is XQueryVersion.V30 or XQueryVersion.V31 or XQueryVersion.V40
                && dependency
                    is {
                        Type: "feature",
                        Value: "fn-transform-XSLT" or "fn-transform-XSLT30" or "fn-load-xquery-module"
                    }
            )
            {
                reasons.Add(Qt3Xq10Exclusions.Find("feature-unsatisfied", dependency.Value).Text);
                continue;
            }

            // The library validates against a DTD and types ID and IDREF attributes, so a case for a processor without it does not apply.
            if (
                !dependency.Satisfied
                && dependency is { Type: "feature", Value: "dtd-validation-option" or "infoset-dtd" }
            )
            {
                reasons.Add(Qt3Xq10Exclusions.Find("feature-unsatisfied", dependency.Value).Text);
                continue;
            }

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
