namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;

/// <summary>
/// Selects the XPath 2.0 cases. Only declared catalog dependencies filter; set-level and case-level dependencies
/// are combined with AND. The one exception is <see cref="LaterVersionCases"/>. The schemaImport and schemaValidation cases are selected: the engine registers the schemas of the environment and validates its sources (XSD 1.0 only). Limitation: XSD 1.1 and XML 1.1 cases and the features no package covers yet are excluded. The static typing
/// profile (<c>staticTyping: true</c>) treats the dependency <c>feature staticTyping</c> as met and selects only the cases that carry it.
/// </summary>
internal static class Qt3Selector
{
    private static readonly char[] Separators = [' ', '\t', '\r', '\n'];

    // The catalog admits these cases for XPath 2.0, but they call fn:element-with-id, which exists from XPath 3.0 on.
    // Excluded here, so the XPath 3.0 tier records them.
    private const string ElementWithIdReason = "spec XP30+: fn:element-with-id exists from XPath 3.0";

    private static readonly HashSet<string> LaterVersionCases = new(StringComparer.Ordinal)
    {
        "fn-element-with-id/fn-element-with-id-1",
        "fn-element-with-id/fn-element-with-id-2",
        "fn-element-with-id/fn-element-with-id-3",
        "fn-element-with-id/fn-element-with-id-4",
        "fn-element-with-id/fn-element-with-id-5",
    };

    public static Qt3Selection Select(IReadOnlyList<Qt3TestSet> testSets, bool staticTyping = false)
    {
        var selected = new List<Qt3Case>();
        var excluded = new List<Qt3Exclusion>();
        foreach (var set in testSets)
        {
            var reasons = new List<string>();
            CollectUnmet(set.Dependencies, reasons, staticTyping);
            var setReasons = reasons.Count;
            foreach (var testCase in set.Cases)
            {
                reasons.RemoveRange(setReasons, reasons.Count - setReasons);
                CollectUnmet(testCase.Dependencies, reasons, staticTyping);
                if (LaterVersionCases.Contains(testCase.Id))
                {
                    reasons.Add(ElementWithIdReason);
                }

                if (staticTyping && !CarriesStaticTyping(set, testCase))
                {
                    continue;
                }

                if (reasons.Count == 0)
                {
                    selected.Add(testCase);
                }
                else
                {
                    excluded.Add(new Qt3Exclusion(testCase.Id, string.Join("; ", reasons)));
                }
            }
        }
        return new Qt3Selection(selected, excluded);
    }

    internal static bool CarriesStaticTyping(Qt3TestSet set, Qt3Case testCase) =>
        IsStaticTyping(set.Dependencies) || IsStaticTyping(testCase.Dependencies);

    private static bool IsStaticTyping(IReadOnlyList<Qt3Dependency> dependencies)
    {
        foreach (var dependency in dependencies)
        {
            if (dependency is { Satisfied: true, Type: "feature", Value: "staticTyping" })
            {
                return true;
            }
        }
        return false;
    }

    private static void CollectUnmet(IReadOnlyList<Qt3Dependency> dependencies, List<string> reasons, bool staticTyping)
    {
        foreach (var dependency in dependencies)
        {
            if (!IsMet(dependency, staticTyping))
            {
                reasons.Add($"{dependency.Type} {dependency.Value}");
            }
        }
    }

    private static bool IsMet(Qt3Dependency dependency, bool staticTyping)
    {
        var tokens = dependency.Value.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        switch (dependency.Type)
        {
            case "spec":
                // XP20, XP20+ and XP10+ cover XPath 2.0; XQ* and XT* never match, XP30+ and later do not either.
                return ContainsAny(tokens, "XP20", "XP20+", "XP10+") == dependency.Satisfied;
            case "feature" when dependency.Satisfied:
                return (staticTyping && dependency.Value == "staticTyping")
                    || dependency.Value
                        is not ("staticTyping" or "namespace-axis" or "non_unicode_codepoint_collation");
            case "xml-version" when dependency.Satisfied:
                return !Array.TrueForAll(tokens, static t => string.Equals(t, "1.1", StringComparison.Ordinal));
            case "unicode-normalization-form":
                // NFC, NFD, NFKC, NFKD, and FULLY-NORMALIZED are supported (DEF-75, #87); a case for an absent form is not applicable.
                return dependency.Satisfied
                    == Array.TrueForAll(tokens, static t =>
                        t is "NFC" or "NFD" or "NFKC" or "NFKD" or "FULLY-NORMALIZED"
                    );
            case "xsd-version" when dependency.Satisfied:
                return ContainsAny(tokens, "1.0");
            default:
                return true;
        }
    }

    private static bool ContainsAny(string[] tokens, params string[] wanted)
    {
        foreach (var token in tokens)
        {
            if (Array.IndexOf(wanted, token) >= 0)
            {
                return true;
            }
        }
        return false;
    }
}
