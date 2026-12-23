namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Conformance;

using NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Engine;
using NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

public class Qt3Xq10BaselineRegenerationTests
{
    /// <summary>
    /// Regenerates the baseline files and the links from the current selection with the baseline writer; run it with the explicit filter after
    /// a deliberate change of the rules, the pinned suite, or the engine. It rewrites <c>tests/conformance/baselines/qt3-xq10</c>.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the fetch.</param>
    /// <returns>A task that completes when the files are written.</returns>
    [Test]
    [Explicit]
    public async Task Baseline_Regenerate(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Xq10Suite.GetSelectionAsync(cancellationToken);

        Qt3Xq10Suite.RegenerateBaselines(selection, await Qt3Xq10Engine.GetSharedAsync(cancellationToken));

        await Assert.That(Qt3Xq10Suite.LoadBaselines().Count).IsEqualTo(selection.Cases.SelectedTestSets.Count);
    }
}
