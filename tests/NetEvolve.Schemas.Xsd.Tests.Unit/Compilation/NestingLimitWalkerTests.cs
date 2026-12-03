namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compilation;

using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.Elements;
using NetEvolve.Schemas.Xsd.Versioning.Rules10;

/// <summary>
/// The walkers over the particle graph stop at <see cref="NestingLimit.MaxDepth"/> with an engine error (#1899). A schema document
/// cannot nest that deep inline (the reader limits the element depth), so the groups are built directly.
/// </summary>
public sealed class NestingLimitWalkerTests
{
    private static readonly DocumentLocation Where = new("file:///f.xsd", 1, 1);

    private static Particle Nested(int levels, ModelGroupCompositor compositor = ModelGroupCompositor.Sequence)
    {
        var particle = Particle.Create(Where, 1, 1, ModelGroup.Create(compositor, Where, []));
        for (var i = 1; i < levels; i++)
        {
            particle = Particle.Create(Where, 1, 1, ModelGroup.Create(compositor, Where, [particle]));
        }

        return particle;
    }

    private static (XsdIssueReporter Reporter, ValidationIssueCollector Collector) NewReporter()
    {
        var collector = new ValidationIssueCollector(ValidationLimits.Default);
        return (new XsdIssueReporter(collector), collector);
    }

    private static bool HasCeilingError(ValidationIssueCollector collector) =>
        collector.ToResult().Issues.Any(i => i.Code == XsdRuleCodes.ContentModelPositionCeilingExceeded);

    [Test]
    public async Task ModelGroupDepth_CountsInlineGroups()
    {
        await Assert.That(((ModelGroup)Nested(1).Term!).Depth).IsEqualTo(1);
        await Assert.That(((ModelGroup)Nested(7).Term!).Depth).IsEqualTo(7);
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task AllGroupLimitsCheckContent_NestedBeyondTheCeiling_ReportsAnEngineError(
        XsdVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (reporter, collector) = NewReporter();

        AllGroupLimits10.CheckContent(Nested(NestingLimit.MaxDepth + 10), version, reporter);

        await Assert.That(HasCeilingError(collector)).IsTrue();
    }

    [Test]
    public async Task AllGroupLimitsCheckContent_NestedWithinTheCeiling_ReportsNothing(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (reporter, collector) = NewReporter();

        AllGroupLimits10.CheckContent(Nested(NestingLimit.MaxDepth - 1), XsdVersion.V11, reporter);

        await Assert.That(collector.Count).IsEqualTo(0);
    }

    [Test]
    public async Task AllGroupLimitsCheckDefinition_NestedBeyondTheCeiling_ReportsAnEngineError(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (reporter, collector) = NewReporter();
        var definition = ModelGroupDefinition.Create(
            new XPathQName("urn:test", "d"),
            Where,
            (ModelGroup)Nested(NestingLimit.MaxDepth + 10).Term!
        );

        AllGroupLimits10.CheckDefinition(definition, XsdVersion.V10, reporter);

        await Assert.That(HasCeilingError(collector)).IsTrue();
    }

    [Test]
    public async Task ElementDeclarationsConsistentCheck_NestedBeyondTheCeiling_ReportsAnEngineError(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (reporter, collector) = NewReporter();

        ElementDeclarationsConsistent.Check((ModelGroup)Nested(NestingLimit.MaxDepth + 10).Term!, reporter);

        await Assert.That(HasCeilingError(collector)).IsTrue();
    }

    [Test]
    public async Task AllGroupLimitsCheckContent_AllGroupsNestedBeyondTheCeiling_ReportsAnEngineError(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (reporter, collector) = NewReporter();

        AllGroupLimits10.CheckContent(
            Nested(NestingLimit.MaxDepth + 10, ModelGroupCompositor.All),
            XsdVersion.V11,
            reporter
        );

        await Assert.That(HasCeilingError(collector)).IsTrue();
    }
}
