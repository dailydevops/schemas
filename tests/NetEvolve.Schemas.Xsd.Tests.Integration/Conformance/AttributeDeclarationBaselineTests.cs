namespace NetEvolve.Schemas.Xsd.Tests.Integration.Conformance;

using NetEvolve.Schemas.Conformance.Baseline;
using NetEvolve.Schemas.Xsd.Tests.Integration.Xsts;

/// <summary>
/// The XSTS baseline criterion for attribute declarations, attribute groups, and attribute uses (XSD-08): the XSTS 1.0 baseline of
/// the attribute test sets is pinned. No XSD 1.1 construct detour and no open validator defect remains: the only failures of
/// XSD 1.0 are test groups that deliberately run in strict 1.0 mode (design 146, DP-16) and one instance that exceeds the default
/// attribute limit. The checks read the committed baseline files and known-failure lists only, so they need no suite download.
/// </summary>
public class AttributeDeclarationBaselineTests
{
    private static readonly string[] AttributeTestSets =
    [
        "ibmMeta-anyAttribute",
        "ibmMeta-constraintsOnAttribute",
        "ibmMeta-defaultAttributesApply",
        "msMeta-AttributeGroup_w3c",
        "msMeta-Attribute_w3c",
        "sunMeta-AttrDecl",
        "sunMeta-AttrUse",
    ];

    // Failures of XSD 1.0 that are by design and not tracked by a defect issue.
    private static readonly string[] ByDesign =
    [
        "ibmMeta-anyAttribute\t1.0/s3_10_6ii01/s3_10_6v01i",
        "ibmMeta-anyAttribute\t1.0/s3_10_6ii01/s3_10_6v01s",
        "ibmMeta-anyAttribute\t1.0/s3_10_6ii02/s3_10_6v02i",
        "ibmMeta-anyAttribute\t1.0/s3_10_6ii02/s3_10_6v02s",
        "ibmMeta-anyAttribute\t1.0/s3_10_6ii04/s3_10_6v04i",
        "ibmMeta-anyAttribute\t1.0/s3_10_6ii04/s3_10_6v04s",
        "msMeta-AttributeGroup_w3c\t1.0/attgD003/attgD003.v",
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

    private static string[] Key(IEnumerable<string[]> rows) =>
        [.. rows.Select(row => row[0] + "\t" + row[1]).OrderBy(key => key, StringComparer.Ordinal)];

    [Test]
    public async Task AttributeTestSets_OnlyTheStrictModeSchemaTestsOfXsd10AreKnownFailures(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var listed = ReadList(Path.Combine("SchemaTests", "known-failures.txt"))
            .Where(row => AttributeTestSets.Contains(row[0], StringComparer.Ordinal))
            .ToArray();

        await Assert
            .That(Key(listed))
            .IsEquivalentTo(ByDesign.Where(key => key[^1] == 's').OrderBy(key => key, StringComparer.Ordinal));
        await Assert.That(listed.All(row => row[3].Contains("DP-16", StringComparison.Ordinal))).IsTrue();
    }

    [Test]
    [Arguments("ibmMeta-anyAttribute")]
    [Arguments("ibmMeta-constraintsOnAttribute")]
    [Arguments("ibmMeta-defaultAttributesApply")]
    [Arguments("msMeta-AttributeGroup_w3c")]
    [Arguments("msMeta-Attribute_w3c")]
    [Arguments("sunMeta-AttrDecl")]
    [Arguments("sunMeta-AttrUse")]
    public async Task AttributeTestSet_EveryFailureOfXsd10_IsListedAndNoneIsAnUntrackedDefect(
        string testSet,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(testSet);
        cancellationToken.ThrowIfCancellationRequested();

        var tracked = ReadList(Path.Combine("SchemaTests", "known-failures.txt"))
            .Concat(ReadList(Path.Combine("InstanceTests", "known-failures.txt")))
            .Where(row => string.Equals(row[0], testSet, StringComparison.Ordinal))
            .ToArray();

        await Assert
            .That(tracked.Select(row => row[1]).OrderBy(id => id, StringComparer.Ordinal))
            .IsEquivalentTo(Failing10(testSet));

        var untracked = Key(tracked.Where(row => row[2][0] != '#'));
        await Assert
            .That(untracked)
            .IsEquivalentTo(ByDesign.Where(key => key.StartsWith(testSet + "\t", StringComparison.Ordinal)));
    }
}
