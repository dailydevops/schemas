namespace NetEvolve.Schemas.Xsd.Tests.Integration.Readme;

using System.Globalization;
using NetEvolve.Schemas.Conformance.Reporting;
using NetEvolve.Schemas.Testing.Readme;
using NetEvolve.Schemas.Xsd.Tests.Integration.Differential;
using NetEvolve.Schemas.Xsd.Tests.Integration.Xsts;

/// <summary>
/// The conformance statement of src/NetEvolve.Schemas.Xsd/README.md equals the value of the conformance run: the applicable cases of the
/// schema tests and the instance tests of XSD 1.0 come from the pinned suite, the known failures from the committed lists that the run
/// keeps equal to the baseline, and the excluded cases from the selection.
/// </summary>
/// <remarks>Like the conformance suites, the class is explicit and selected by its category, because the selection needs the fetched suite.</remarks>
[Explicit]
[Category(ConformanceCategory.Name)]
public class XsdReadmeConformanceTests
{
    private const string Readme = "src/NetEvolve.Schemas.Xsd/README.md";
    private const string SchemaFailures =
        "tests/NetEvolve.Schemas.Xsd.Tests.Integration/SchemaTests/known-failures.txt";
    private const string InstanceFailures =
        "tests/NetEvolve.Schemas.Xsd.Tests.Integration/InstanceTests/known-failures.txt";

    [Test]
    [Arguments(XstsVersions.V10)]
    [Arguments(XstsVersions.V11)]
    public async Task Readme_StatesTheRowOfTheSchemaTests(string version, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(version);
        var applicable = await Applicable(XstsKind.Schema, version, cancellationToken);
        var failed = Failures(SchemaFailures, version);

        await Assert.That(failed).IsGreaterThan(0);
        await Assert.That(ReadmeSamples.ReadText(Readme)).Contains(Row("Schema tests", applicable, failed));
    }

    [Test]
    [Arguments(XstsVersions.V10)]
    [Arguments(XstsVersions.V11)]
    public async Task Readme_StatesTheRowOfTheInstanceTests(string version, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(version);
        var applicable = await Applicable(XstsKind.Instance, version, cancellationToken);
        var failed = Failures(InstanceFailures, version);

        await Assert.That(failed).IsGreaterThan(0);
        await Assert.That(ReadmeSamples.ReadText(Readme)).Contains(Row("Instance tests", applicable, failed));
    }

    [Test]
    [Arguments(XstsVersions.V10)]
    [Arguments(XstsVersions.V11)]
    public async Task Readme_StatesTheTotalAndTheExcludedCasesOfTheVersion(
        string version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(version);
        var selection = await XstsSuite.LoadSelectionAsync(cancellationToken);
        var applicable = selection.Selected.Count(c => c.Version == version);
        var failed = Failures(SchemaFailures, version) + Failures(InstanceFailures, version);
        var excluded = selection.Excluded.Count(c => c.Id.StartsWith(version + "/", StringComparison.Ordinal));
        var readme = ReadmeSamples.ReadText(Readme);

        await Assert.That(readme).Contains(Row("Both", applicable, failed));
        await Assert
            .That(readme)
            .Contains($"{excluded.ToString(CultureInfo.InvariantCulture)} excluded cases of XSD {version}");
    }

    private static async Task<int> Applicable(XstsKind kind, string version, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await XstsSuite.LoadSelectionAsync(cancellationToken);
        return selection.Selected.Count(c => c.Version == version && c.Case.Kind == kind);
    }

    // One line per case; the lines that start with a hash are the header.
    private static int Failures(string relativePath, string version) =>
        ReadmeSamples
            .ReadText(
                string.Equals(version, XstsVersions.V11, StringComparison.Ordinal)
                    ? relativePath.Replace("known-failures.txt", "known-failures-11.txt", StringComparison.Ordinal)
                    : relativePath
            )
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Count(line => line[0] != '#');

    // The rate as the job summary prints it: passed / applicable, truncated, never rounded up, to one decimal.
    private static string Row(string label, int applicable, int failed)
    {
        var passed = applicable - failed;
        var tenths = passed * 1000L / applicable;
        return string.Format(
            CultureInfo.InvariantCulture,
            "| {0} | {1} | {2} | {3} | {4}.{5}% |",
            label,
            applicable,
            passed,
            failed,
            tenths / 10,
            tenths % 10
        );
    }
}
