namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Selections;

using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;

/// <summary>
/// The exclusion list of the XPath 3.0 and 3.1 selections: the deferred features of the issue (DEF-40 to DEF-49, DEF-68,
/// DEF-73, DEF-74, and DEF-76) and the three rules the XPath 2.0 selection already has. The list is preliminary until XP-73 closes it.
/// </summary>
/// <remarks>
/// Limitation: the cases that apply to XQuery or XSLT only are not applicable to an XPath processor. The spec dependency excludes them,
/// so no entry and no deferred feature covers them.
/// </remarks>
internal static class Qt3Xp3Exclusions
{
    private const string Feature = "feature ";
    private const string Schema = "schema-aware processing";
    private const string Uca = "Unicode Collation Algorithm collations";
    private const string UcaOne = "a Unicode Collation Algorithm collation";
    private const string Collection = "fn:collection and fn:uri-collection";
    private const string Transform = "fn:transform";
    private const string XQueryModule = "fn:load-xquery-module";
    private const string Collation = "a non-codepoint collation that the engine does not register";
    private const string OtherSet = "a case of another test set that uses ";

    private static readonly char[] Separators = [' ', '\t', '\r', '\n'];

    // The cases that still fail with the XSLT runner of the Schematron package; the open options are tracked in #2348.
    private static readonly string[] OpenTransformCases =
    [
        "fn-function-lookup/fn-function-lookup-766b",
        "fn-transform/fn-transform-10",
        "fn-transform/fn-transform-11",
        "fn-transform/fn-transform-12",
        "fn-transform/fn-transform-13",
        "fn-transform/fn-transform-13a",
        "fn-transform/fn-transform-14",
        "fn-transform/fn-transform-16",
        "fn-transform/fn-transform-17",
        "fn-transform/fn-transform-18",
        "fn-transform/fn-transform-1a",
        "fn-transform/fn-transform-1d",
        "fn-transform/fn-transform-22",
        "fn-transform/fn-transform-25",
        "fn-transform/fn-transform-26",
        "fn-transform/fn-transform-27",
        "fn-transform/fn-transform-28",
        "fn-transform/fn-transform-29",
        "fn-transform/fn-transform-30",
        "fn-transform/fn-transform-31",
        "fn-transform/fn-transform-32",
        "fn-transform/fn-transform-33",
        "fn-transform/fn-transform-34",
        "fn-transform/fn-transform-35",
        "fn-transform/fn-transform-36",
        "fn-transform/fn-transform-36a",
        "fn-transform/fn-transform-37",
        "fn-transform/fn-transform-38",
        "fn-transform/fn-transform-39",
        "fn-transform/fn-transform-4",
        "fn-transform/fn-transform-40",
        "fn-transform/fn-transform-43",
        "fn-transform/fn-transform-44",
        "fn-transform/fn-transform-45",
        "fn-transform/fn-transform-46",
        "fn-transform/fn-transform-47",
        "fn-transform/fn-transform-48",
        "fn-transform/fn-transform-5",
        "fn-transform/fn-transform-50",
        "fn-transform/fn-transform-51",
        "fn-transform/fn-transform-52",
        "fn-transform/fn-transform-53",
        "fn-transform/fn-transform-54",
        "fn-transform/fn-transform-55",
        "fn-transform/fn-transform-56",
        "fn-transform/fn-transform-57",
        "fn-transform/fn-transform-58",
        "fn-transform/fn-transform-6",
        "fn-transform/fn-transform-60",
        "fn-transform/fn-transform-61",
        "fn-transform/fn-transform-62",
        "fn-transform/fn-transform-63",
        "fn-transform/fn-transform-64",
        "fn-transform/fn-transform-65",
        "fn-transform/fn-transform-66",
        "fn-transform/fn-transform-67",
        "fn-transform/fn-transform-68",
        "fn-transform/fn-transform-69",
        "fn-transform/fn-transform-71",
        "fn-transform/fn-transform-72",
        "fn-transform/fn-transform-73",
        "fn-transform/fn-transform-74",
        "fn-transform/fn-transform-76",
        "fn-transform/fn-transform-77",
        "fn-transform/fn-transform-78",
        "fn-transform/fn-transform-79",
        "fn-transform/fn-transform-7b",
        "fn-transform/fn-transform-7c",
        "fn-transform/fn-transform-7d",
        "fn-transform/fn-transform-7e",
        "fn-transform/fn-transform-80",
        "fn-transform/fn-transform-81",
        "fn-transform/fn-transform-82b",
        "fn-transform/fn-transform-82c",
        "fn-transform/fn-transform-82d",
        "fn-transform/fn-transform-82e",
        "fn-transform/fn-transform-83",
        "fn-transform/fn-transform-84",
        "fn-transform/fn-transform-85",
        "fn-transform/fn-transform-86",
        "fn-transform/fn-transform-87",
        "fn-transform/fn-transform-88",
        "fn-transform/fn-transform-9",
        "fn-transform/fn-transform-901",
        "fn-transform/fn-transform-902",
        "fn-transform/fn-transform-err-12",
        "fn-transform/fn-transform-err-15",
        "fn-transform/fn-transform-err-17",
        "fn-transform/fn-transform-err-18",
        "fn-transform/fn-transform-err-2",
        "fn-transform/fn-transform-err-3",
        "fn-transform/fn-transform-err-4",
        "fn-transform/fn-transform-err-5",
        "fn-transform/fn-transform-err-8",
        "fn-transform/fn-transform-err-9",
        "fn-transform/fn-transform-err-9a",
    ];

    /// <summary>Gets every entry: first the dependencies, then the test sets, then the patterns.</summary>
    public static IReadOnlyList<Qt3ExclusionEntry> All { get; } =
    [
        new(Qt3ExclusionKind.Dependency, $"{Feature}schemaImport", Schema, "DEF-40", 52),
        new(Qt3ExclusionKind.Dependency, $"{Feature}schemaValidation", Schema, "DEF-40", 52),
        new(Qt3ExclusionKind.Dependency, $"{Feature}typedData", Schema, "DEF-40", 52),
        new(Qt3ExclusionKind.Dependency, $"{Feature}schema-location-hint", Schema, "DEF-40", 52),
        new(Qt3ExclusionKind.Dependency, $"{Feature}staticTyping", "static typing", "DEF-41", 53),
        new(Qt3ExclusionKind.Dependency, $"{Feature}namespace-axis", "the namespace axis", "DEF-42", 54),
        new(Qt3ExclusionKind.Dependency, $"{Feature}simple-uca-fallback", Uca, "DEF-43", 55),
        new(Qt3ExclusionKind.Dependency, $"{Feature}advanced-uca-fallback", Uca, "DEF-43", 55),
        new(Qt3ExclusionKind.Dependency, $"{Feature}serialization", "serialization", "DEF-46", 58),
        new(Qt3ExclusionKind.Dependency, $"{Feature}fn-load-xquery-module", XQueryModule, "DEF-48", 60),
        new(Qt3ExclusionKind.Dependency, $"{Feature}non_empty_sequence_collection", Collection, "DEF-49", 61),
        new(Qt3ExclusionKind.Dependency, $"{Feature}directory-as-collection-uri", Collection, "DEF-49", 61),
        new(Qt3ExclusionKind.Dependency, $"{Feature}collection-stability", Collection, "DEF-49", 61),
        new(
            Qt3ExclusionKind.Dependency,
            $"{Feature}remote_http",
            "a case that needs a remote HTTP resource; the runner uses no network"
        ),
        new(Qt3ExclusionKind.Dependency, "xml-version 1.1", "an XML 1.1 case; the documents of the runner are XML 1.0"),
        new(Qt3ExclusionKind.Dependency, "xsd-version 1.1", "an XSD 1.1 case; the library targets XSD 1.0"),
        new(
            Qt3ExclusionKind.Dependency,
            $"{Feature}non_unicode_codepoint_collation",
            "a host collation of the test catalog other than the codepoint collation"
        ),
        new(
            Qt3ExclusionKind.Dependency,
            "unicode-normalization-form FULLY-NORMALIZED",
            "a case for an implementation without the fully-normalized form of fn:normalize-unicode"
        ),
        new(
            Qt3ExclusionKind.Dependency,
            "default-language fr-CA",
            "a default language other than the default of the engine",
            "DEF-69",
            81
        ),
        new(Qt3ExclusionKind.TestSet, "fn-parse-json", "the JSON function fn:parse-json", "DEF-44", 56),
        new(Qt3ExclusionKind.TestSet, "fn-json-doc", "the JSON function fn:json-doc", "DEF-44", 56),
        new(Qt3ExclusionKind.TestSet, "fn-json-to-xml", "the JSON function fn:json-to-xml", "DEF-45", 57),
        new(Qt3ExclusionKind.TestSet, "fn-xml-to-json", "the JSON function fn:xml-to-json", "DEF-45", 57),
        new(Qt3ExclusionKind.TestSet, "fn-serialize", "serialization with fn:serialize", "DEF-46", 58),
        new(Qt3ExclusionKind.TestSet, "misc-UCACollation", Uca, "DEF-43", 55),
        new(Qt3ExclusionKind.TestSet, "fn-load-xquery-module", XQueryModule, "DEF-48", 60),
        new(Qt3ExclusionKind.TestSet, "fn-collection", "fn:collection", "DEF-49", 61),
        new(Qt3ExclusionKind.TestSet, "fn-uri-collection", "fn:uri-collection", "DEF-49", 61),
        new(Qt3ExclusionKind.TestSet, "fn-collation-key", "fn:collation-key", "DEF-68", 80),
        new(Qt3ExclusionKind.TestSet, "fn-parse-ietf-date", "fn:parse-ietf-date", "DEF-73", 85),
        new(Qt3ExclusionKind.TestSet, "fn-random-number-generator", "fn:random-number-generator", "DEF-74", 86),
        new(
            Qt3ExclusionKind.Pattern,
            @"\b(?:parse-json|json-doc)\b",
            $"{OtherSet}fn:parse-json or fn:json-doc",
            "DEF-44",
            56
        ),
        new(
            Qt3ExclusionKind.Pattern,
            @"\b(?:json-to-xml|xml-to-json)\b",
            $"{OtherSet}fn:json-to-xml or fn:xml-to-json",
            "DEF-45",
            57
        ),
        new(Qt3ExclusionKind.Pattern, @"\bserialize\b", $"{OtherSet}fn:serialize", "DEF-46", 58),
        new(Qt3ExclusionKind.Pattern, "2013/collation/UCA", OtherSet + UcaOne, "DEF-43", 55),
        new(Qt3ExclusionKind.Pattern, @"\bload-xquery-module\b", OtherSet + XQueryModule, "DEF-48", 60),
        new(
            Qt3ExclusionKind.Pattern,
            @"\b(?:uri-)?collection\b",
            $"{OtherSet}fn:collection or fn:uri-collection",
            "DEF-49",
            61
        ),
        new(Qt3ExclusionKind.Pattern, @"\bcollation-key\b", $"{OtherSet}fn:collation-key", "DEF-68", 80),
        new(Qt3ExclusionKind.Pattern, @"\bparse-ietf-date\b", $"{OtherSet}fn:parse-ietf-date", "DEF-73", 85),
        new(
            Qt3ExclusionKind.Pattern,
            @"\brandom-number-generator\b",
            $"{OtherSet}fn:random-number-generator",
            "DEF-74",
            86
        ),
        new(
            Qt3ExclusionKind.Pattern,
            "html-ascii-case-insensitive",
            $"{OtherSet}the HTML ASCII case-insensitive collation",
            "DEF-76",
            88
        ),
        .. OpenTransformCases.Select(id => new Qt3ExclusionEntry(Qt3ExclusionKind.Case, id, Transform, "DEF-47", 59)),
        new(Qt3ExclusionKind.Case, "fn-sort/fn-sort-collation-4", Collation, "DEF-43", 55),
        new(Qt3ExclusionKind.Case, "fn-sort/fn-sort-collation-5", Collation, "DEF-43", 55),
        new(Qt3ExclusionKind.Case, "array-sort/array-sort-collation-4", Collation, "DEF-43", 55),
        new(Qt3ExclusionKind.Case, "array-sort/array-sort-collation-5", Collation, "DEF-43", 55),
        new(Qt3ExclusionKind.Case, "fn-function-lookup/fn-function-lookup-800", Collation, "DEF-43", 55),
        new(Qt3ExclusionKind.Case, "app-spec-examples/fo-test-fn-compare-002", Collation, "DEF-43", 55),
        new(Qt3ExclusionKind.Case, "app-spec-examples/fo-test-fn-compare-004", Collation, "DEF-43", 55),
    ];

    /// <summary>Determines whether a dependency of the catalog is the one of a <see cref="Qt3ExclusionKind.Dependency"/> entry.</summary>
    /// <param name="entry">The entry.</param>
    /// <param name="dependency">The dependency of a test set or a case.</param>
    /// <returns>
    /// <see langword="true"/> when the case needs what the entry excludes: a satisfied dependency with the type and the value of the
    /// key (for <c>unicode-normalization-form</c> an unsatisfied one), where <c>xml-version</c> matches when every version is 1.1 and <c>xsd-version</c> when 1.0 is not one of them.
    /// </returns>
    public static bool Matches(Qt3ExclusionEntry entry, Qt3Dependency dependency)
    {
        if (entry.Kind != Qt3ExclusionKind.Dependency)
        {
            return false;
        }

        var space = entry.Key.IndexOf(' ', StringComparison.Ordinal);
        if (!string.Equals(entry.Key[..space], dependency.Type, StringComparison.Ordinal))
        {
            return false;
        }

        var value = entry.Key[(space + 1)..];
        if (dependency.Type == "unicode-normalization-form")
        {
            // Every normalization form is supported, so only a case written for a processor without the form is not applicable.
            return !dependency.Satisfied && string.Equals(dependency.Value, value, StringComparison.Ordinal);
        }

        if (!dependency.Satisfied)
        {
            return false;
        }

        var tokens = dependency.Value.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        return dependency.Type switch
        {
            "xml-version" => Array.TrueForAll(tokens, t => string.Equals(t, value, StringComparison.Ordinal)),
            "xsd-version" => Array.IndexOf(tokens, "1.0") < 0,
            _ => string.Equals(dependency.Value, value, StringComparison.Ordinal),
        };
    }
}
