namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Conformance;

using NetEvolve.Schemas.XQuery.Api;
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
    public async Task Baseline_Regenerate(CancellationToken cancellationToken) =>
        await Regenerate(XQueryVersion.V10, cancellationToken);

    /// <summary>The same for XQuery 3.0: it rewrites <c>tests/conformance/baselines/qt3-xq30</c>.</summary>
    /// <param name="cancellationToken">A token to cancel the fetch.</param>
    /// <returns>A task that completes when the files are written.</returns>
    [Test]
    [Explicit]
    public async Task Baseline_RegenerateXQuery30(CancellationToken cancellationToken) =>
        await Regenerate(XQueryVersion.V30, cancellationToken);

    /// <summary>The same for XQuery 3.1: it rewrites <c>tests/conformance/baselines/qt3-xq31</c>.</summary>
    /// <param name="cancellationToken">A token to cancel the fetch.</param>
    /// <returns>A task that completes when the files are written.</returns>
    [Test]
    [Explicit]
    public async Task Baseline_RegenerateXQuery31(CancellationToken cancellationToken) =>
        await Regenerate(XQueryVersion.V31, cancellationToken);

    private static async Task Regenerate(XQueryVersion level, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Xq10Suite.GetSelectionAsync(level, cancellationToken);

        Qt3Xq10Suite.RegenerateBaselines(
            selection,
            await Qt3Xq10Engine.GetSharedAsync(level, cancellationToken),
            level
        );

        await Assert.That(Qt3Xq10Suite.LoadBaselines(level).Count).IsEqualTo(selection.Cases.SelectedTestSets.Count);
    }
}
