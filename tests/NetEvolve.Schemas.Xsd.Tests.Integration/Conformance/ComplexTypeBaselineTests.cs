namespace NetEvolve.Schemas.Xsd.Tests.Integration.Conformance;

using NetEvolve.Schemas.Conformance.Baseline;
using NetEvolve.Schemas.Xsd.Tests.Integration.Xsts;

/// <summary>
/// The XSTS baseline criterion for complex type definitions (XSD-08): in the XSTS 1.0 test sets about complex types no schema test
/// stays in the known-failure baseline, and every remaining instance failure is tracked by an open issue. The checks read the
/// committed baseline files and known-failure lists only, so they need no suite download.
/// </summary>
public class ComplexTypeBaselineTests
{
    private static readonly string[] ComplexTypeTestSets =
    [
        "ibmMeta-restrictionOfComplexTypes",
        "msMeta-ComplexType_w3c",
        "saxonMeta-Complex",
        "sunMeta-CType",
    ];

    private static readonly string TestsDirectory = Path.Combine(
        XstsSuite.RepositoryRoot,
        "tests",
        "NetEvolve.Schemas.Xsd.Tests.Integration"
    );

    private static IEnumerable<string[]> ReadList(string relativePath) =>
        File.ReadAllLines(Path.Combine(TestsDirectory, relativePath))
            .Where(line => line.Length > 0 && line[0] != '#')
            .Select(line => line.Split('\t'));

    private static string[] Failing10(string testSet) =>
        [
            .. BaselineFiles
                .Load(XstsSuite.BaselineDirectory, testSet)
                .Ids.Where(id => id.StartsWith("1.0/", StringComparison.Ordinal))
                .OrderBy(id => id, StringComparer.Ordinal),
        ];

    [Test]
    public async Task ComplexTypeTestSets_HaveNoFailingSchemaTestOfXsd10(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var listed = ReadList(Path.Combine("SchemaTests", "known-failures.txt"))
            .Where(row => ComplexTypeTestSets.Contains(row[0], StringComparer.Ordinal))
            .ToArray();

        await Assert.That(listed).IsEmpty();
    }

    [Test]
    [Arguments("ibmMeta-restrictionOfComplexTypes")]
    [Arguments("msMeta-ComplexType_w3c")]
    [Arguments("saxonMeta-Complex")]
    [Arguments("sunMeta-CType")]
    public async Task ComplexTypeTestSet_EveryFailureOfXsd10_IsAnInstanceTestWithAnOpenIssue(
        string testSet,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(testSet);
        cancellationToken.ThrowIfCancellationRequested();

        var tracked = ReadList(Path.Combine("InstanceTests", "known-failures.txt"))
            .Where(row => string.Equals(row[0], testSet, StringComparison.Ordinal))
            .ToArray();

        await Assert
            .That(tracked.Select(row => row[1]).OrderBy(id => id, StringComparer.Ordinal))
            .IsEquivalentTo(Failing10(testSet));
        await Assert.That(tracked.Where(row => !row[2].StartsWith('#', StringComparison.Ordinal))).IsEmpty();
    }
}
