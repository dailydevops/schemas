namespace NetEvolve.Schemas.Schematron.Tests.Integration.Readme;

using System.Globalization;
using NetEvolve.Schemas.Conformance.Figures;
using NetEvolve.Schemas.Conformance.Reporting;
using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.Schematron.Tests.Integration.Conformance.Engine;
using NetEvolve.Schemas.Schematron.Tests.Integration.Conformance.Runner;
using NetEvolve.Schemas.Testing.Readme;

/// <summary>
/// The conformance statement of src/NetEvolve.Schemas.Schematron/README.md names every failing and every excluded case with its issue and
/// reason. The figures (counts, rates, and the table of the test sets) are generated between the markers of the blocks
/// <c>schematron-*</c> by tests/NetEvolve.Schemas.Conformance.Report and are not pinned here.
/// </summary>
/// <remarks>Like the conformance suites, the class runs on the designated leg only, because the run needs the fetched suite.</remarks>
[Explicit]
[Category(ConformanceCategory.Name)]
public class SchematronReadmeConformanceTests
{
    private const string Readme = "src/NetEvolve.Schemas.Schematron/README.md";

    private static readonly string LinksPath = Path.Combine(
        SchematronSuite.RepositoryRoot,
        "tests",
        "NetEvolve.Schemas.Schematron.Tests.Integration",
        "Conformance",
        "Engine",
        "known-failure-links.txt"
    );

    [Test]
    public async Task Readme_ListsEveryFailingAndEveryExcludedCaseWithItsIssueAndReason(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var readme = ReadmeSamples.ReadText(Readme);
        var results = await SchematronEngineRun.GetResultsAsync(cancellationToken);
        var links = KnownFailureLinks.Parse(await File.ReadAllTextAsync(LinksPath, cancellationToken));

        foreach (var result in results)
        {
            if (result.Outcome != CaseOutcome.Pass)
            {
                await Assert.That(readme).Contains($"`{result.CaseId}`");
            }
        }

        foreach (var link in links)
        {
            await Assert.That(readme).Contains($"#{link.Issue.ToString(CultureInfo.InvariantCulture)}");
            await Assert.That(readme).Contains(link.Reason);
        }
    }

    [Test]
    public async Task Readme_NamesTheReasonOfTheExcludedCases(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var readme = ReadmeSamples.ReadText(Readme);
        var skipped = (await SchematronEngineRun.GetResultsAsync(cancellationToken)).Where(r =>
            r.Outcome == CaseOutcome.Skipped
        );

        foreach (var result in skipped)
        {
            await Assert.That(result.Reason).IsNotNull();
            await Assert.That(readme).Contains("SCH-21");
            await Assert.That(readme).Contains("#378");
            await Assert.That(readme).Contains($"`{result.CaseId}`");
        }
    }

    [Test]
    [Arguments("schematron-suite")]
    [Arguments("schematron-sets")]
    [Arguments("schematron-stage4")]
    [Arguments("schematron-xliff")]
    [Arguments("schematron-en16931")]
    [Arguments("schematron-en16931-extended")]
    public async Task Readme_HasTheGeneratedFigureBlock(string id)
    {
        ArgumentNullException.ThrowIfNull(id);

        await Assert.That(ConformanceFigures.FindBlock(ReadmeSamples.ReadText(Readme), id)).IsNotNull();
    }
}
