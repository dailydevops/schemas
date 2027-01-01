namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt4;

using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;

/// <summary>
/// Selects the cases of the pinned QT4 suite that apply to an XPath 4.0 processor: the whole suite, filtered by the declared
/// <c>spec</c> dependencies only. A case that applies to XQuery or XSLT only, or to a different XPath version, is excluded with its
/// reason. Every other dependency is left to the engine: a case that needs a feature the engine lacks is a known failure in the
/// baseline, never a silent exclusion; the one exception is a case that describes a processor without a feature that the runner
/// provides (<c>satisfied="false"</c>), which does not apply to this engine. Set-level and case-level dependencies are combined with AND; <c>satisfied="false"</c> negates.
/// </summary>
internal static class Qt4Selector
{
    private static readonly char[] Separators = [' ', '\t', '\r', '\n'];

    // The features that the runner provides: the XQuery processor behind fn:load-xquery-module (#3487), file access in a sandbox (#3550),
    // and the DTD validation of fn:doc with the typing of ID and IDREF attributes (#3677).
    private static readonly string[] ProvidedFeatures =
    [
        "fn-load-xquery-module",
        "expath-file",
        "dtd-validation-option",
        "infoset-dtd",
    ];

    // Open ended tokens that include 4.0, and the exact token of 4.0.
    private static readonly string[] Accepted = ["XP10+", "XP20+", "XP30+", "XP31+", "XP40", "XP40+"];

    public static Qt3Selection Select(IReadOnlyList<Qt3TestSet> testSets)
    {
        ArgumentNullException.ThrowIfNull(testSets);
        var selected = new List<Qt3Case>();
        var excluded = new List<Qt3Exclusion>();
        foreach (var set in testSets)
        {
            var setReasons = new List<string>();
            CollectUnmet(set.Dependencies, setReasons);
            foreach (var testCase in set.Cases)
            {
                var reasons = new List<string>(setReasons);
                CollectUnmet(testCase.Dependencies, reasons);
                if (reasons.Count == 0)
                {
                    selected.Add(
                        Qt3Selector.CarriesStaticTyping(set, testCase)
                            ? testCase with
                            {
                                StaticTyping = true,
                            }
                            : testCase
                    );
                }
                else
                {
                    excluded.Add(new Qt3Exclusion(testCase.Id, string.Join("; ", reasons)));
                }
            }
        }
        return new Qt3Selection(selected, excluded);
    }

    private static void CollectUnmet(IReadOnlyList<Qt3Dependency> dependencies, List<string> reasons)
    {
        foreach (var dependency in dependencies)
        {
            if (
                dependency is { Type: "feature", Satisfied: false }
                && Array.IndexOf(ProvidedFeatures, dependency.Value) >= 0
            )
            {
                reasons.Add("feature " + dependency.Value + ": the runner provides it");
                continue;
            }

            if (!string.Equals(dependency.Type, "spec", StringComparison.Ordinal))
            {
                continue;
            }

            var tokens = dependency.Value.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
            if (Array.Exists(tokens, static t => Array.IndexOf(Accepted, t) >= 0) != dependency.Satisfied)
            {
                reasons.Add(
                    "spec "
                        + dependency.Value
                        + (
                            Array.Exists(tokens, static t => t.StartsWith("XP", StringComparison.Ordinal))
                                ? ": applies to another XPath version"
                                : ": applies to XQuery or XSLT only"
                        )
                );
            }
        }
    }
}
