namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;

using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Selections;

public class Qt3Xp20SelectionTests
{
    private static readonly string[] DependencyTypes =
    [
        "spec ",
        "feature ",
        "unicode-normalization-form ",
        "xml-version ",
        "xsd-version ",
    ];

    [Test]
    public async Task Selection_Xp20_CoversTheSameCatalogAsTheLaterTiers(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Suite.GetSelectionAsync(cancellationToken);
        var later = await Qt3Xp3Selections.GetSelectionAsync(Qt3SpecLevel.XPath30, cancellationToken);

        await Assert.That(selection.Selected).IsNotEmpty();
        await Assert
            .That(selection.Selected.Count + selection.Excluded.Count)
            .IsEqualTo(later.Selected.Count + later.Excluded.Count);
    }

    [Test]
    public async Task Selection_XsDouble001_IsExcludedWithXsdVersionReason(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Suite.GetSelectionAsync(cancellationToken);
        Qt3Exclusion? found = null;
        foreach (var exclusion in selection.Excluded)
        {
            if (exclusion.CaseId.EndsWith("/xs-double-001", StringComparison.Ordinal))
            {
                found = exclusion;
            }
        }

        await Assert.That(found).IsNotNull();
        await Assert.That(found!.Reason).Contains("xsd-version");
    }

    [Test]
    public async Task Selection_EveryExclusion_CarriesReasonNamingTheDependency(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Suite.GetSelectionAsync(cancellationToken);
        var unnamed = new List<string>();
        foreach (var exclusion in selection.Excluded)
        {
            var named = false;
            foreach (var type in DependencyTypes)
            {
                named |= exclusion.Reason.StartsWith(type, StringComparison.Ordinal);
            }
            if (!named)
            {
                unnamed.Add(exclusion.CaseId);
            }
        }

        await Assert.That(unnamed).IsEmpty();
    }

    [Test]
    public async Task Selection_ExcludedFeatures_AreRecordedWithTheirReason(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Suite.GetSelectionAsync(cancellationToken);
        var all = string.Join(';', selection.Excluded.Select(e => e.Reason));

        await Assert.That(all).Contains("feature staticTyping");
        await Assert.That(all).Contains("feature namespace-axis");
        await Assert.That(all).Contains("xml-version 1.1");
    }
}
