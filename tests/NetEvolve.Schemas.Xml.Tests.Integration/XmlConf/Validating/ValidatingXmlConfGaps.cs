namespace NetEvolve.Schemas.Xml.Tests.Integration.XmlConf.Validating;

/// <summary>
/// The valid and invalid cases of the suite that the validating reader mode does not pass or does not run, each with its
/// reason. The tables are the single source of the known gaps; the suite builds its baseline from <see cref="Known"/>.
/// </summary>
internal static class ValidatingXmlConfGaps
{
    private const string NamespacesOff =
        "Needs namespace processing switched off; the reader has no such mode. Also in the reader baseline of the suite.";

    private const string NameLength =
        "A name that exceeds the default MaxNameLength (XML1105); the validation options cannot raise the reader limit. The reader run of the suite raises it and passes.";

    private const string Version =
        "A version other than 1.0 (XML0010), legal in the Fifth Edition; the reader supports 1.0 only. Also in the reader baseline of the suite.";

    private const string Missing =
        "The document is missing from the pinned archive. Also in the reader baseline of the suite.";

    private const string NelAsWhiteSpace =
        "NEL and LINE SEPARATOR are character data in XML 1.1 but the content model step treats them as white space, so element-only content with them is accepted (#2490).";

    private static string EntityReferences(string constraint) =>
        $"The reader has no event for an expanded entity reference, so the constraint {constraint} is not reported.";

    /// <summary>
    /// The cases that are not run because the reader cannot read them; each is a skipped result. The rate counts them
    /// neither as passed nor as failed.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Excluded { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["eduni-errata-4e/x-ibm-1-0.5-valid-P04-ibm04v01.xml"] = NamespacesOff,
            ["eduni-errata-4e/x-ibm-1-0.5-valid-P05-ibm05v01.xml"] = NamespacesOff,
            ["eduni-errata-4e/x-ibm-1-0.5-valid-P05-ibm05v02.xml"] = NamespacesOff,
            ["eduni-errata-4e/x-ibm-1-0.5-valid-P05-ibm05v03.xml"] = NamespacesOff,
            ["eduni-errata-4e/x-ibm-1-0.5-valid-P05-ibm05v05.xml"] = NamespacesOff,
            ["eduni-errata-4e/x-rmt-008b"] = Version,
            ["eduni-namespaces-misc/hst-bh-005"] = Missing,
            ["eduni-namespaces-misc/hst-bh-006"] = Missing,
            ["ibm-xml-1.1/ibm-1-1-valid-P04-ibm04v01.xml"] = NamespacesOff,
            ["ibm-xml-1.1/ibm-1-1-valid-P05-ibm05v01.xml"] = NamespacesOff,
            ["ibm-xml-1.1/ibm-1-1-valid-P05-ibm05v02.xml"] = NamespacesOff,
            ["ibm-xml-1.1/ibm-1-1-valid-P05-ibm05v03.xml"] = NamespacesOff,
            ["ibm-xml-1.1/ibm-1-1-valid-P05-ibm05v05.xml"] = NamespacesOff,
            ["ibm/ibm-valid-P85-ibm85v01.xml"] = NameLength,
            ["ibm/ibm-valid-P87-ibm87v01.xml"] = NameLength,
            ["oasis/o-p04pass1"] = NamespacesOff,
            ["oasis/o-p05pass1"] = NamespacesOff,
            ["oasis/o-p08pass1"] = NamespacesOff,
            ["xmltest/valid-sa-012"] = NamespacesOff,
        };

    /// <summary>The cases that run and fail: invalid documents for which the run reports no validity issue.</summary>
    public static IReadOnlyDictionary<string, string> Known { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["eduni-errata-2e/rmt-e2e-15a"] = EntityReferences("Element Valid for EMPTY content"),
            ["ibm-xml-1.1/ibm-1-1-valid-P46-ibm46i01.xml"] = NelAsWhiteSpace,
            ["ibm-xml-1.1/ibm-1-1-valid-P46-ibm46i02.xml"] = NelAsWhiteSpace,
        };
}
