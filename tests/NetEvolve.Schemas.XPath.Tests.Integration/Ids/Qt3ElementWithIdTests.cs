namespace NetEvolve.Schemas.XPath.Tests.Integration.Ids;

using NetEvolve.Schemas.Conformance.Reporting;
using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;

/// <summary>
/// The five QT3 cases of <c>fn:element-with-id</c> (#2592) under XPath 3.0 and 3.1, where the function exists. The XPath 2.0 tier selects them
/// too, but runs every case under XPath 2.0, where the function is not registered, so their entries stay in the baseline <c>qt3/fn-element-with-id.txt</c>
/// and this test is the proof that they pass where they apply.
/// </summary>
[Explicit]
[Category(ConformanceCategory.Name)]
public class Qt3ElementWithIdTests
{
    [Test]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task ElementWithId_Cases_PassWhereTheFunctionExists(
        XPathVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var selection = await Qt3Suite.GetSelectionAsync(cancellationToken);
        var engine = await Qt3Engine.GetSharedAsync(cancellationToken, version);

        var results = Qt3Runner.Run(selection.SelectedIn("fn-element-with-id"), engine);

        await Assert.That(results.Count).IsEqualTo(5);
        await Assert
            .That(
                results.Where(static r => r.Outcome != CaseOutcome.Pass).Select(static r => r.CaseId + ": " + r.Reason)
            )
            .IsEmpty();
    }
}
