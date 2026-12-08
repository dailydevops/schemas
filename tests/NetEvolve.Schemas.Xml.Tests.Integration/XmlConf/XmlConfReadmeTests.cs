namespace NetEvolve.Schemas.Xml.Tests.Integration.XmlConf;

using System.Globalization;
using NetEvolve.Schemas.Conformance.Figures;
using NetEvolve.Schemas.Conformance.Reporting;
using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.Testing.Readme;
using NetEvolve.Schemas.Xml.Tests.Integration.XmlConf.Validating;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>
/// Pins the classes of the conformance section of src/NetEvolve.Schemas.Xml/README.md to the run of the reader over the pinned suite.
/// The figures (counts and rates) are generated between the markers of the blocks <c>xml-suite</c>, <c>xml-reader</c>, <c>xml-editions</c>,
/// and <c>xml-validation</c> by tests/NetEvolve.Schemas.Conformance.Report and are not pinned here.
/// </summary>
[Explicit]
[Category(ConformanceCategory.Name)]
public class XmlConfReadmeTests
{
    private const string Readme = "src/NetEvolve.Schemas.Xml/README.md";

    /// <summary>The cases the filter drops, by the start of the reason of the filter, with the label and the reason of the readme.</summary>
    private static readonly (string FilterReason, string Label, string Reason)[] ExcludedClasses =
    [
        ("Namespaces in XML 1.1 case;", "Namespaces in XML 1.1", "Namespaces in XML 1.1 is not supported."),
        (
            "Applies only to XML 1.0 editions one to four;",
            "XML 1.0 editions one to four only",
            "They apply to the name rules of the older editions and run separately with `NameEdition.Xml10SecondEdition`, see [XML 1.0 editions one to four](#xml-10-editions-one-to-four)."
        ),
    ];

    /// <summary>The cases that fail, by class: the label and the reason of the readme and the case ids.</summary>
    private static readonly (string Label, string Reason, string[] Ids)[] KnownFailures =
    [
        (
            "Namespace processing off",
            "The case needs namespace processing switched off; the reader has no such mode.",
            [
                "eduni-errata-4e/x-ibm-1-0.5-valid-P04-ibm04v01.xml",
                "eduni-errata-4e/x-ibm-1-0.5-valid-P05-ibm05v01.xml",
                "eduni-errata-4e/x-ibm-1-0.5-valid-P05-ibm05v02.xml",
                "eduni-errata-4e/x-ibm-1-0.5-valid-P05-ibm05v03.xml",
                "eduni-errata-4e/x-ibm-1-0.5-valid-P05-ibm05v05.xml",
                "ibm-xml-1.1/ibm-1-1-valid-P04-ibm04v01.xml",
                "ibm-xml-1.1/ibm-1-1-valid-P05-ibm05v01.xml",
                "ibm-xml-1.1/ibm-1-1-valid-P05-ibm05v02.xml",
                "ibm-xml-1.1/ibm-1-1-valid-P05-ibm05v03.xml",
                "ibm-xml-1.1/ibm-1-1-valid-P05-ibm05v05.xml",
                "oasis/o-p04pass1",
                "oasis/o-p05pass1",
                "oasis/o-p08pass1",
                "xmltest/valid-sa-012",
            ]
        ),
        (
            "Document missing from the archive",
            "The case names a document that the pinned archive does not contain.",
            [
                "eduni-namespaces-misc/hst-bh-001",
                "eduni-namespaces-misc/hst-bh-002",
                "eduni-namespaces-misc/hst-bh-003",
                "eduni-namespaces-misc/hst-bh-004",
                "eduni-namespaces-misc/hst-bh-005",
                "eduni-namespaces-misc/hst-bh-006",
                "eduni-namespaces-misc/hst-lhs-007",
                "eduni-namespaces-misc/hst-lhs-008",
                "eduni-namespaces-misc/hst-lhs-009",
            ]
        ),
        (
            "Version other than 1.0",
            "The document declares version 1.7, which the Fifth Edition allows; the reader accepts 1.0 only and reports XML0010.",
            ["eduni-errata-4e/x-rmt-008b"]
        ),
        (
            "Text declaration of an external entity in XML 1.1",
            "The reader accepts a malformed text declaration or a restricted character in an external entity of an XML 1.1 document, where the suite expects a fatal error (#2488).",
            [
                "ibm-xml-1.1/ibm-1-1-not-wf-P77-ibm77n04.xml",
                "ibm-xml-1.1/ibm-1-1-not-wf-P77-ibm77n05.xml",
                "ibm-xml-1.1/ibm-1-1-not-wf-P77-ibm77n06.xml",
                "ibm-xml-1.1/ibm-1-1-not-wf-P77-ibm77n10.xml",
                "ibm-xml-1.1/ibm-1-1-not-wf-P77-ibm77n11.xml",
                "ibm-xml-1.1/ibm-1-1-not-wf-P77-ibm77n12.xml",
                "ibm-xml-1.1/ibm-1-1-not-wf-P77-ibm77n15.xml",
                "ibm-xml-1.1/ibm-1-1-not-wf-P77-ibm77n19.xml",
                "ibm-xml-1.1/ibm-1-1-not-wf-P77-ibm77n20.xml",
                "ibm-xml-1.1/ibm-1-1-not-wf-P77-ibm77n21.xml",
            ]
        ),
    ];

    /// <summary>The cases the validation run does not run, by class: the label and the reason of the readme and the case ids.</summary>
    private static readonly (string Label, string Reason, string[] Ids)[] NotRun =
    [
        (
            "Namespace processing off",
            "The case needs namespace processing switched off; the reader has no such mode.",
            [
                "eduni-errata-4e/x-ibm-1-0.5-valid-P04-ibm04v01.xml",
                "eduni-errata-4e/x-ibm-1-0.5-valid-P05-ibm05v01.xml",
                "eduni-errata-4e/x-ibm-1-0.5-valid-P05-ibm05v02.xml",
                "eduni-errata-4e/x-ibm-1-0.5-valid-P05-ibm05v03.xml",
                "eduni-errata-4e/x-ibm-1-0.5-valid-P05-ibm05v05.xml",
                "ibm-xml-1.1/ibm-1-1-valid-P04-ibm04v01.xml",
                "ibm-xml-1.1/ibm-1-1-valid-P05-ibm05v01.xml",
                "ibm-xml-1.1/ibm-1-1-valid-P05-ibm05v02.xml",
                "ibm-xml-1.1/ibm-1-1-valid-P05-ibm05v03.xml",
                "ibm-xml-1.1/ibm-1-1-valid-P05-ibm05v05.xml",
                "oasis/o-p04pass1",
                "oasis/o-p05pass1",
                "oasis/o-p08pass1",
                "xmltest/valid-sa-012",
            ]
        ),
        (
            "Document missing from the archive",
            "The case names a document that the pinned archive does not contain.",
            ["eduni-namespaces-misc/hst-bh-005", "eduni-namespaces-misc/hst-bh-006"]
        ),
        (
            "Name above the default limit",
            "The document has a name longer than the default `MaxNameLength` and is rejected with XML1105.",
            ["ibm/ibm-valid-P85-ibm85v01.xml", "ibm/ibm-valid-P87-ibm87v01.xml"]
        ),
        (
            "Version other than 1.0",
            "The document declares version 1.7, which the Fifth Edition allows; the reader accepts 1.0 only and reports XML0010.",
            ["eduni-errata-4e/x-rmt-008b"]
        ),
    ];

    /// <summary>The cases the validation run fails, by class: the label and the reason of the readme and the case ids.</summary>
    private static readonly (string Label, string Reason, string[] Ids)[] ValidationFailures =
    [
        (
            "Expanded entity reference",
            "The reader has no event for an expanded entity reference, so the content of an EMPTY element that comes from a reference is not reported.",
            ["eduni-errata-2e/rmt-e2e-15a"]
        ),
        (
            "NEL and LINE SEPARATOR as white space",
            "NEL and LINE SEPARATOR are character data in XML 1.1 but the content model step treats them as white space, so element-only content with them is accepted (#2490).",
            ["ibm-xml-1.1/ibm-1-1-valid-P46-ibm46i01.xml", "ibm-xml-1.1/ibm-1-1-valid-P46-ibm46i02.xml"]
        ),
    ];

    [Test]
    public async Task Readme_NamesTheExcludedClassesOfTheReaderRun(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await XmlConfSuite.LoadSelectionAsync(cancellationToken);
        var results = await XmlConfRunner.RunAsync(
            selection,
            new PipelineXmlConfReader(XmlConfSuite.SuiteRoot),
            cancellationToken
        );
        var readme = ReadmeSamples.ReadText(Readme);

        await Assert.That(readme).Contains("## Conformance");
        await Assert.That(results.Count(r => r.Outcome == CaseOutcome.Skipped)).IsEqualTo(selection.Excluded.Count);
        await Assert.That(ConformanceFigures.FindBlock(readme, "xml-suite")).IsNotNull();
        await Assert.That(ConformanceFigures.FindBlock(readme, "xml-reader")).IsNotNull();

        foreach (var group in selection.Excluded.GroupBy(e => e.Reason, StringComparer.Ordinal))
        {
            var (_, label, reason) = ExcludedClasses.Single(c =>
                group.Key.StartsWith(c.FilterReason, StringComparison.Ordinal)
            );
            await Assert.That(readme).Contains($"| {label} | {Number(group.Count())} | {reason} |");
        }

        await Assert
            .That(selection.Excluded.Select(e => e.Reason).Distinct(StringComparer.Ordinal).Count())
            .IsEqualTo(ExcludedClasses.Length);
    }

    [Test]
    public async Task Readme_HasTheGeneratedRateOfTheEditionRun(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var cases = await XmlConfSuite.LoadOlderEditionCasesAsync(cancellationToken);
        var results = await XmlConfRunner.RunAsync(
            new XmlConfSelection(cases, []),
            new PipelineXmlConfReader(XmlConfSuite.SuiteRoot, NameEdition.Xml10SecondEdition),
            cancellationToken
        );
        var readme = ReadmeSamples.ReadText(Readme);

        await Assert.That(results.Count(r => r.Outcome == CaseOutcome.Fail)).IsEqualTo(0);
        await Assert.That(readme).Contains("### XML 1.0 editions one to four");
        await Assert.That(ConformanceFigures.FindBlock(readme, "xml-editions")).IsNotNull();
    }

    [Test]
    public async Task Readme_NamesEveryClassOfTheKnownFailures(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await XmlConfSuite.LoadSelectionAsync(cancellationToken);
        var baselined = XmlConfSuite
            .LoadBaselines(selection)
            .Values.SelectMany(b => b.Ids)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();
        var readme = ReadmeSamples.ReadText(Readme);

        await Assert
            .That(baselined)
            .IsEquivalentTo(KnownFailures.SelectMany(c => c.Ids).OrderBy(name => name, StringComparer.Ordinal));
        foreach (var (label, reason, ids) in KnownFailures)
        {
            await Assert.That(readme).Contains($"| {label} | {Number(ids.Length)} | {reason} |");
        }
    }

    [Test]
    public async Task Readme_NamesTheGapsOfTheDtdValidationRun(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await XmlConfSuite.LoadSelectionAsync(cancellationToken);
        var results = await ValidatingXmlConfRunner.RunAsync(
            selection,
            XmlConfSuite.SuiteRoot,
            ValidatingXmlConfGaps.Excluded,
            cancellationToken
        );
        var readme = ReadmeSamples.ReadText(Readme);

        await Assert.That(results).IsNotEmpty();
        await Assert.That(ConformanceFigures.FindBlock(readme, "xml-validation")).IsNotNull();

        // The classes of the readme partition the two tables of the gaps.
        await Assert.That(NotRun.Sum(c => c.Ids.Length)).IsEqualTo(ValidatingXmlConfGaps.Excluded.Count);
        await Assert
            .That(NotRun.SelectMany(c => c.Ids).OrderBy(id => id, StringComparer.Ordinal))
            .IsEquivalentTo(ValidatingXmlConfGaps.Excluded.Keys.OrderBy(id => id, StringComparer.Ordinal));
        foreach (var (label, reason, ids) in NotRun)
        {
            await Assert.That(readme).Contains($"| {label} | {Number(ids.Length)} | {reason} |");
        }

        await Assert
            .That(ValidationFailures.SelectMany(c => c.Ids).OrderBy(id => id, StringComparer.Ordinal))
            .IsEquivalentTo(ValidatingXmlConfGaps.Known.Keys.OrderBy(id => id, StringComparer.Ordinal));
        foreach (var (label, reason, ids) in ValidationFailures)
        {
            await Assert.That(readme).Contains($"| {label} | {Number(ids.Length)} | {reason} |");
        }
    }

    private static string Number(long value) => value.ToString("N0", CultureInfo.InvariantCulture);
}
