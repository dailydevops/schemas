namespace NetEvolve.Schemas.XPath.Tests.Integration.Ids;

using NetEvolve.Schemas.Conformance.Reporting;
using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Selections;

/// <summary>
/// The five QT3 cases of <c>fn:element-with-id</c> (#2592) under XPath 3.0 and 3.1, where the function exists. The XPath 2.0 selection excludes
/// them, so the XPath 3.0 tier records them.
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
        var selection = await Qt3Xp3Selections.GetSelectionAsync(Qt3SpecLevel.XPath30, cancellationToken);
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
