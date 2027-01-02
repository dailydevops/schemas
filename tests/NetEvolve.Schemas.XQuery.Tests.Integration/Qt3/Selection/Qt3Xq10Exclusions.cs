namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

/// <summary>
/// The exclusion list of the XQuery 1.0 selection. The first group is decision D5 of #2292; the second group repeats the host limits of the XPath
/// runner (outside D5). Update, Scripting and Full Text match no case of the pinned suite today, because the catalog has no such feature value and
/// its test sets are not XQuery 1.0 sets; the entries keep the decision visible and catch a re-pin that adds them.
/// </summary>
internal static class Qt3Xq10Exclusions
{
    private const string D5 = "D5";
    private const string XPathRunner = "rule of the XPath runner";
    private const string YearLimit = "decision of #889";
    private const string StringJoinArity = "decision of #2873";
    private const string PinnedUnicode = "decision of #3292";
    private const string XQuery10Deviation = "decision of #2933";
    private const string PinnedUnicodeReason =
        "the case expects no decomposition for code points unassigned in an old Unicode version; the pinned Unicode version is newer and decomposes some of them";
    private const string XQuery30Tier = "#3453";
    private const string Xq30WithXq31Functions =
        "the case is marked XQuery 3.0 and later but uses fn:sort or the map functions, which are XQuery 3.1; the XQuery 3.0 run raises XPST0017";
    private const string UcaCollation =
        "the case needs a Unicode Collation Algorithm collation with parameters that the engine does not register";
    private const string NameRules =
        "the name rules of the engine, XML 1.0 fifth edition, as in the XPath package (#2799)";

    public static IReadOnlyList<Qt3Xq10Rule> Entries { get; } =
    [
        new("feature", "XQUpdate", "the XQuery Update Facility is not implemented", D5),
        new("feature", "Scripting", "the XQuery Scripting Extension is not implemented", D5),
        new("feature", "FullText", "XQuery Full Text is not implemented", D5),
        new("feature", "schemaImport", "schema-aware processing; validate and import schema are rejected", D5),
        new("feature", "schemaValidation", "schema-aware processing; validate and import schema are rejected", D5),
        new("feature", "typedData", "schema-aware processing; typed data needs schema types", D5),
        new("feature", "schema-location-hint", "schema-aware processing; import schema is rejected", D5),
        new("feature", "staticTyping", "static typing is not implemented", D5),
        new("feature", "serialization", "serialization of the result is out of scope", D5),
        new("assertion", "serialization-matches", "serialization assertions: the result is not serialized", D5),
        new("assertion", "assert-serialization-error", "serialization assertions: the result is not serialized", D5),
        new("query", "fn:collection", "fn:collection and fn:uri-collection are out of scope", D5),
        new("feature", "non_empty_sequence_collection", "fn:collection and fn:uri-collection are out of scope", D5),
        new("feature", "collection-stability", "fn:collection and fn:uri-collection are out of scope", D5),
        new("feature", "directory-as-collection-uri", "fn:collection and fn:uri-collection are out of scope", D5),
        new(
            "query",
            "year of 17 digits",
            "the year limit of 17 digits is a documented limitation; the case expects FODT0001 for a smaller implementation-defined range",
            YearLimit
        ),
        new(
            "limit-case",
            "op-subtract-yearMonthDuration-from-dateTime/cbcl-subtract-yearMonthDuration-from-dateTime-002",
            "the result year has 17 digits and is within the year limit of 17 digits, a documented limitation; the case expects FODT0001 for a smaller implementation-defined range",
            YearLimit
        ),
        new(
            "case",
            "prod-TreatExpr/treat-as-26",
            "the case needs the one-argument fn:string-join of XPath 3.0; XQuery 1.0 has only the two-argument form",
            StringJoinArity
        ),
        new(
            "case",
            "prod-TreatExpr/treat-as-27",
            "the case needs the one-argument fn:string-join of XPath 3.0; XQuery 1.0 has only the two-argument form",
            StringJoinArity
        ),
        new(
            "case",
            "fn-subsequence/fn-subsequence-mix-args-025",
            "the case uses the simple map operator of XPath 3.0, which XQuery 1.0 does not have; XPST0003 is raised",
            XQuery10Deviation
        ),
        new(
            "case",
            "prod-DirElemContent/K2-DirectConElemContent-35",
            "the default construction mode is implementation-defined and is strip; the case expects preserve",
            XQuery10Deviation
        ),
        new(
            "platform-case",
            "file-list-roots/EXPath-file-listRoots-002",
            "the outcome depends on the operating system: file:list-roots returns the configured read roots, and the case accepts only \"/\" or a drive letter path",
            "#3735"
        ),
        new(
            "case-40",
            "fn-system-properties/fn-system-properties-supports-file-library",
            "the case expects the file library outside the file test sets; the run grants file access to those test sets only, so supports-file-library is false",
            "#3574"
        ),
        new("unicode-version", "fn-normalize-unicode/fn-normalize-unicode-11", PinnedUnicodeReason, PinnedUnicode),
        new("unicode-version", "fn-normalize-unicode/fn-normalize-unicode-11-6-0", PinnedUnicodeReason, PinnedUnicode),
        new("unicode-version", "fn-normalize-unicode/fn-normalize-unicode-11-6-2", PinnedUnicodeReason, PinnedUnicode),
        new(
            "feature-unsatisfied",
            "fn-transform-XSLT",
            "the case expects a processor without XSLT; fn:transform of the runner implements XSLT 3.0",
            XPathRunner
        ),
        new(
            "feature-unsatisfied",
            "fn-transform-XSLT30",
            "the case expects a processor without XSLT 3.0; fn:transform of the runner implements XSLT 3.0",
            XPathRunner
        ),
        new(
            "feature",
            "remote_http",
            "the case reads a resource over HTTP; the runner serves files of the suite directories only and opens no network connection",
            XPathRunner
        ),
        new(
            "feature-unsatisfied",
            "fn-load-xquery-module",
            "the case expects a processor without fn:load-xquery-module; the runner serves the modules of the case to it",
            XPathRunner
        ),
        new(
            "feature-unsatisfied",
            "dtd-validation-option",
            "the case expects a processor without the dtd-validation option of fn:doc; the library validates against a DTD",
            XPathRunner
        ),
        new(
            "feature-unsatisfied",
            "infoset-dtd",
            "the case expects a processor that does not type ID and IDREF attributes from a DTD; the library does",
            XPathRunner
        ),
        new("case-30", "app-Duplicates/duplicates-for-each-pair-1", Xq30WithXq31Functions, XQuery30Tier),
        new("case-30", "app-Duplicates/duplicates-maps-1", Xq30WithXq31Functions, XQuery30Tier),
        new("case-30", "app-Duplicates/duplicates-maps-2", Xq30WithXq31Functions, XQuery30Tier),
        new("case-30", "app-Duplicates/duplicates-maps-3", Xq30WithXq31Functions, XQuery30Tier),
        new("case-30", "app-Duplicates/duplicates-maps-4", Xq30WithXq31Functions, XQuery30Tier),
        new("case-30", "app-Duplicates/duplicates-windows-1", Xq30WithXq31Functions, XQuery30Tier),
        new("case-3x", "app-spec-examples/fo-test-fn-compare-002", UcaCollation, XPathRunner),
        new("case-3x", "app-spec-examples/fo-test-fn-compare-004", UcaCollation, XPathRunner),
        new("feature", "namespace-axis", "the namespace axis is not implemented", XPathRunner),
        new(
            "feature",
            "non_unicode_codepoint_collation",
            "a host collation of the test catalog other than the codepoint collation",
            XPathRunner
        ),
        new("xml-version", "1.1", "an XML 1.1 case; the documents of the runner are XML 1.0", XPathRunner),
        new(
            "xml-version",
            "1.0:4-",
            "an XML 1.0 fourth edition name rule; names follow the fifth edition, as in the XPath package",
            NameRules
        ),
        new("xsd-version", "1.1", "an XSD 1.1 case; the library targets XSD 1.0", XPathRunner),
        new(
            "unicode-normalization-form",
            "FULLY-NORMALIZED",
            "an implementation without the fully-normalized form of fn:normalize-unicode",
            XPathRunner
        ),
    ];

    public static Qt3Xq10Rule Find(string kind, string match) =>
        Entries.First(e =>
            string.Equals(e.Kind, kind, StringComparison.Ordinal)
            && string.Equals(e.Match, match, StringComparison.OrdinalIgnoreCase)
        );

    public static Qt3Xq10Rule? TryFind(string kind, string match) =>
        Entries.FirstOrDefault(e =>
            string.Equals(e.Kind, kind, StringComparison.Ordinal)
            && string.Equals(e.Match, match, StringComparison.OrdinalIgnoreCase)
        );
}
