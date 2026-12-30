namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt4;

using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Engine;
using NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;

public class Qt4Xq40BaselineRegenerationTests
{
    /// <summary>
    /// Regenerates the baseline files of XQuery 4.0 from the current selection with the baseline writer; run it with the explicit filter after
    /// a deliberate change of the rules, the pinned suite, or the engine. It rewrites <c>tests/conformance/baselines/qt4-xq40</c>.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the fetch.</param>
    /// <returns>A task that completes when the files are written.</returns>
    [Test]
    [Explicit]
    public async Task Baseline_RegenerateXQuery40(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Xq10Suite.GetSelectionAsync(XQueryVersion.V40, cancellationToken);

        Qt3Xq10Suite.RegenerateBaselines(
            selection,
            await Qt3Xq10Engine.GetSharedAsync(XQueryVersion.V40, cancellationToken),
            XQueryVersion.V40
        );

        await Assert
            .That(Qt3Xq10Suite.LoadBaselines(XQueryVersion.V40).Count)
            .IsEqualTo(selection.Cases.SelectedTestSets.Count);
    }
}
