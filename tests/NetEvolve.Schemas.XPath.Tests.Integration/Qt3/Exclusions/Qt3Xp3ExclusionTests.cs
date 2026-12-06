namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Exclusions;

using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Selections;

public class Qt3Xp3ExclusionTests
{
    [Test]
    [Arguments(Qt3SpecLevel.XPath30)]
    [Arguments(Qt3SpecLevel.XPath31)]
    public async Task Files_EveryEntry_HasAReasonAndEveryDeferredFeatureItsDefId(Qt3SpecLevel level)
    {
        var entries = Qt3Xp3ExclusionFiles.Load(level);

        await Assert.That(entries).IsNotEmpty();
        await Assert.That(Qt3Xp3ExclusionFiles.Validate(entries)).IsEmpty();
    }

    [Test]
    public async Task Validate_EntryWithoutAReason_Fails()
    {
        var entry = new Qt3Xp3ExclusionEntry("set/case", " ", "");

        await Assert.That(Qt3Xp3ExclusionFiles.Validate([entry])).HasSingleItem();
    }

    [Test]
    public async Task Validate_DeferredFeatureWithoutItsDefId_Fails()
    {
        const string Reason = "fn:collection: DEF-49 (#61)";
        var without = new Qt3Xp3ExclusionEntry("set/case", Reason, "");
        var with = new Qt3Xp3ExclusionEntry("set/case", Reason, "DEF-49");

        await Assert.That(Qt3Xp3ExclusionFiles.Validate([without])).HasSingleItem();
        await Assert.That(Qt3Xp3ExclusionFiles.Validate([with])).IsEmpty();
    }

    [Test]
    public async Task Validate_UnknownDefId_Fails()
    {
        var entry = new Qt3Xp3ExclusionEntry("set/case", "a reason: DEF-99 (#1)", "DEF-99");

        await Assert.That(Qt3Xp3ExclusionFiles.Validate([entry])).HasSingleItem();
    }

    [Test]
    public async Task Validate_ReasonWithoutADefIdThatIsNotARule_Fails()
    {
        var entry = new Qt3Xp3ExclusionEntry("set/case", "something else", "");

        await Assert.That(Qt3Xp3ExclusionFiles.Validate([entry])).HasSingleItem();
    }

    [Test]
    [Arguments("spec XQ31+: applies to XQuery or XSLT only")]
    [Arguments("xml-version 1.1: an XML 1.1 case; the documents of the runner are XML 1.0")]
    public async Task Validate_ReasonOfAnExclusionRuleWithoutADeferredFeature_Passes(string reason)
    {
        var entry = new Qt3Xp3ExclusionEntry("set/case", reason, "");

        await Assert.That(Qt3Xp3ExclusionFiles.Validate([entry])).IsEmpty();
    }

    [Test]
    [Arguments(Qt3SpecLevel.XPath30)]
    [Arguments(Qt3SpecLevel.XPath31)]
    public async Task Files_CaseIds_AreUnique(Qt3SpecLevel level)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var duplicates = Qt3Xp3ExclusionFiles
            .Load(level)
            .Select(static e => e.CaseId)
            .Where(id => !seen.Add(id))
            .ToList();

        await Assert.That(duplicates).IsEmpty();
    }

    [Test]
    [Arguments(Qt3SpecLevel.XPath30)]
    [Arguments(Qt3SpecLevel.XPath31)]
    public async Task Files_ExcludedSet_EqualsTheExcludedSetOfTheSelection(
        Qt3SpecLevel level,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Xp3Selections.GetSelectionAsync(level, cancellationToken);

        var fromFiles = Qt3Xp3ExclusionFiles
            .Load(level)
            .Select(static e => $"{e.CaseId}\t{e.Reason}")
            .Order(StringComparer.Ordinal);
        var fromSelection = selection
            .Excluded.Select(static e => $"{e.CaseId}\t{e.Reason}")
            .Order(StringComparer.Ordinal);

        await Assert.That(fromFiles.SequenceEqual(fromSelection)).IsTrue();
    }

    [Test]
    [Arguments(Qt3SpecLevel.XPath30)]
    [Arguments(Qt3SpecLevel.XPath31)]
    public async Task Files_NoCase_IsBothExcludedAndInABaseline(Qt3SpecLevel level)
    {
        var excluded = Qt3Xp3ExclusionFiles.Load(level).Select(static e => e.CaseId);
        var baseline = Qt3Xp3Selections
            .LoadBaselines(level)
            .Values.Concat(Qt3Suite.LoadBaselines().Values)
            .SelectMany(static b => b.Ids);

        var both = Qt3Xp3ExclusionFiles.Overlap(excluded, baseline);

        await Assert.That(both).IsEmpty().Because(string.Join(Environment.NewLine, both));
    }

    [Test]
    public async Task Overlap_CaseInBothSets_IsReported()
    {
        var both = Qt3Xp3ExclusionFiles.Overlap(["set/a", "set/b"], ["set/b", "set/c"]);

        await Assert.That(both).HasSingleItem();
        await Assert.That(both[0]).IsEqualTo("set/b");
    }

    [Test]
    [Arguments("fn-sort/fn-sort-collation-4")]
    [Arguments("fn-sort/fn-sort-collation-5")]
    [Arguments("array-sort/array-sort-collation-4")]
    [Arguments("array-sort/array-sort-collation-5")]
    [Arguments("fn-function-lookup/fn-function-lookup-800")]
    public async Task Files_Xp31_NonCodepointCollationCaseOfTheHigherOrderSets_IsExcludedWithDef43(string caseId)
    {
        var entry = Qt3Xp3ExclusionFiles.Load(Qt3SpecLevel.XPath31).Single(e => e.CaseId == caseId);

        await Assert.That(entry.DefIds).IsEqualTo("DEF-43");
        await Assert.That(entry.Reason).Contains("(#55)");
    }

    [Test]
    public async Task Selection_Xp31_CaseOfTheSortSetThatNeedsNoCollation_StaysSelected(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Xp3Selections.GetSelectionAsync(Qt3SpecLevel.XPath31, cancellationToken);

        await Assert.That(selection.Selected.Select(static c => c.Id)).Contains("fn-sort/fn-sort-collation-6");
    }

    /// <summary>Rewrites the exclusion files of both levels; run it with the explicit filter after a deliberate change of the rules or of the pinned suite.</summary>
    [Test]
    [Explicit]
    [Arguments(Qt3SpecLevel.XPath30)]
    [Arguments(Qt3SpecLevel.XPath31)]
    public async Task Files_Regenerate(Qt3SpecLevel level, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Xp3Selections.GetSelectionAsync(level, cancellationToken);
        var directory = Qt3Xp3ExclusionFiles.DirectoryOf(level);

        _ = Directory.CreateDirectory(directory);
        foreach (var old in Directory.GetFiles(directory, "*.txt"))
        {
            File.Delete(old);
        }
        foreach (var (name, text) in Qt3Xp3ExclusionFiles.Format(selection.Excluded))
        {
            await File.WriteAllTextAsync(Path.Combine(directory, name), text, cancellationToken);
        }

        await Assert.That(Qt3Xp3ExclusionFiles.Load(level)).IsNotEmpty();
    }
}
