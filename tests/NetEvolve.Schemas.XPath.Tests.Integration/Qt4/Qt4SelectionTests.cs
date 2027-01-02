namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt4;

using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using static NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner.Qt3Fixtures;

public class Qt4SelectionTests
{
    private const string PinnedCommit = "722ef04708942469ad7c2891bc6101e7ee457a39";
    private const string PinnedChecksum = "0c62a1eeb303d3b170ff2219da5bb7a08942e58fbc8c3b3fcb695a656bd17aa2";

    private static Qt3Selection Select(string setDependencies, string caseDependencies)
    {
        using var temp = new TempDirectory();
        var root = WriteSuite(temp, ("set", setDependencies + TestCase("c1", caseDependencies)));
        return Qt4Selector.Select(Qt3CatalogReader.Read(root));
    }

    [Test]
    [Arguments("XP40", true)]
    [Arguments("XP40+", true)]
    [Arguments("XP10+", true)]
    [Arguments("XP20+", true)]
    [Arguments("XP30+", true)]
    [Arguments("XP31+", true)]
    [Arguments("XP40+ XQ40+", true)]
    [Arguments("XQ40+ XP40+", true)]
    [Arguments("XP20", false)]
    [Arguments("XP30", false)]
    [Arguments("XP31", false)]
    [Arguments("XQ10+", false)]
    [Arguments("XQ40+", false)]
    [Arguments("XT30+", false)]
    public async Task Select_SpecDependency_FollowsTheTokensThatIncludeXPath40(string value, bool selected)
    {
        var selection = Select(string.Empty, Dependency("spec", value));

        await Assert.That(selection.Selected.Count).IsEqualTo(selected ? 1 : 0);
        await Assert.That(selection.Excluded.Count).IsEqualTo(selected ? 0 : 1);
    }

    [Test]
    public async Task Select_UnsatisfiedSpecDependency_NegatesTheToken()
    {
        var negated = Select(string.Empty, Dependency("spec", "XP40+", "false"));
        var other = Select(string.Empty, Dependency("spec", "XP31", "false"));

        await Assert.That(negated.Selected.Count).IsEqualTo(0);
        await Assert.That(other.Selected.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments("", "staticTyping", null, true)]
    [Arguments("staticTyping", "", null, true)]
    [Arguments("", "staticTyping", "false", false)]
    [Arguments("", "other-feature", null, false)]
    public async Task Select_StaticTypingDependency_MarksTheCaseForStaticTyping(
        string setFeature,
        string caseFeature,
        string? satisfied,
        bool marked
    )
    {
        var setDependencies = string.IsNullOrEmpty(setFeature)
            ? string.Empty
            : Dependency("feature", setFeature, satisfied);
        var caseDependencies = string.IsNullOrEmpty(caseFeature)
            ? string.Empty
            : Dependency("feature", caseFeature, satisfied);

        var selection = Select(setDependencies, caseDependencies);

        await Assert.That(selection.Selected).HasSingleItem();
        await Assert.That(selection.Selected[0].StaticTyping).IsEqualTo(marked);
    }

    [Test]
    public async Task Select_SetLevelSpecDependency_AppliesToEveryCase()
    {
        var selection = Select(Dependency("spec", "XQ40+"), Dependency("spec", "XP40+"));

        await Assert.That(selection.Selected.Count).IsEqualTo(0);
        await Assert.That(selection.Excluded[0].Reason).Contains("XQuery or XSLT only");
    }

    [Test]
    public async Task Select_CaseForAProcessorWithoutAFeatureTheRunnerProvides_IsExcluded()
    {
        var absent = Select(string.Empty, Dependency("feature", "fn-load-xquery-module", "false"));
        var present = Select(string.Empty, Dependency("feature", "fn-load-xquery-module"));
        var other = Select(string.Empty, Dependency("feature", "schemaImport", "false"));

        await Assert.That(absent.Selected.Count).IsEqualTo(0);
        await Assert.That(absent.Excluded[0].Reason).Contains("fn-load-xquery-module");
        await Assert.That(present.Selected.Count).IsEqualTo(1);
        await Assert.That(other.Selected.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Select_CaseForAProcessorWithoutTheFileModule_IsExcluded()
    {
        var selection = Select(string.Empty, Dependency("feature", "expath-file", "false"));

        await Assert.That(selection.Selected.Count).IsEqualTo(0);
        await Assert.That(selection.Excluded[0].Reason).Contains("expath-file");
    }

    [Test]
    [Arguments("file-exists", "EXPath-file-exists-010", "backslash")]
    [Arguments("file-list-roots", "EXPath-file-listRoots-002", "drive")]
    public async Task Select_CaseWhoseOutcomeDependsOnTheOperatingSystem_IsExcluded(
        string set,
        string name,
        string reason
    )
    {
        using var temp = new TempDirectory();
        var root = WriteSuite(temp, (set, TestCase(name) + TestCase("c1")));

        var selection = Qt4Selector.Select(Qt3CatalogReader.Read(root));

        await Assert.That(selection.Selected.Select(c => c.Id)).IsEquivalentTo(new[] { $"{set}/c1" });
        await Assert.That(selection.Excluded[0].Reason).Contains(reason);
    }

    [Test]
    [Arguments("dtd-validation-option")]
    [Arguments("infoset-dtd")]
    public async Task Select_CaseForAProcessorWithoutDtdValidation_IsExcluded(string feature)
    {
        var absent = Select(string.Empty, Dependency("feature", feature, "false"));
        var present = Select(string.Empty, Dependency("feature", feature));

        await Assert.That(absent.Selected.Count).IsEqualTo(0);
        await Assert.That(absent.Excluded[0].Reason).Contains(feature);
        await Assert.That(present.Selected.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments("feature", "higherOrderFunctions")]
    [Arguments("feature", "schemaImport")]
    [Arguments("xml-version", "1.1")]
    [Arguments("collation", "http://example.invalid/collation")]
    public async Task Select_OtherDependencyTypes_NeverExclude(string type, string value)
    {
        var selection = Select(string.Empty, Dependency(type, value));

        await Assert.That(selection.Selected.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Manifest_IsPinnedToOneCommitAndItsChecksum()
    {
        await Assert.That(Qt4Suite.Manifest.Key).IsEqualTo("qt4");
        await Assert.That(Qt4Suite.Manifest.SourceUrl.AbsoluteUri).Contains(PinnedCommit);
        await Assert.That(Qt4Suite.Manifest.Sha256).IsEqualTo(PinnedChecksum);
        await Assert.That(Qt4Suite.Manifest.SubPath).IsEqualTo($"qt4tests-{PinnedCommit}");
    }

    [Test]
    public async Task Counts_EqualTheSelectionOfThePinnedSuite(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt4Suite.GetSelectionAsync(cancellationToken);

        await Assert
            .That(await File.ReadAllTextAsync(Qt4Suite.CountsFile, cancellationToken))
            .IsEqualTo(Qt4Suite.FormatCounts(selection));
        await Assert.That(selection.Selected.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task Baseline_ListsOnlySelectedCases_EachOnceInItsOwnFile(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt4Suite.GetSelectionAsync(cancellationToken);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var testCase in selection.Selected)
        {
            _ = ids.Add(testCase.Id);
        }

        var stray = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (testSet, baseline) in Qt4Suite.LoadBaselines())
        {
            foreach (var id in baseline.Ids)
            {
                if (!ids.Contains(id) || !id.StartsWith($"{testSet}/", StringComparison.Ordinal) || !seen.Add(id))
                {
                    stray.Add($"{testSet}.txt: {id}");
                }
            }
        }

        await Assert.That(stray).IsEmpty();
    }
}
