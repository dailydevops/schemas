namespace NetEvolve.Schemas.Tests.Architecture.PackageGraph;

using NetEvolve.Schemas.Tests.Architecture.Shared;
using NetEvolve.Schemas.Tests.Architecture.Shared.Fixtures;

public class HttpBoundaryTests
{
    private const string Dependency = "System.Net.Http";
    private const string Boundary = "NetEvolve.Schemas.Resources.Http";

    [Test]
    [MethodDataSource(typeof(SourceAssemblies), nameof(SourceAssemblies.Names))]
    public async Task SourceAssembly_UsesSystemNetHttp_OnlyInTheHttpResolverNamespace(string name)
    {
        var violations = ArchitectureRules.FindTypesDependingOnOutside(
            SourceAssemblies.Load(name),
            Dependency,
            Boundary
        );

        await Assert.That(violations).IsEmpty();
    }

    [Test]
    public async Task FixtureUsingSystemNetHttpOutsideTheBoundary_IsReported()
    {
        var violations = ArchitectureRules.FindTypesDependingOnOutside(
            typeof(HttpOutsideBoundaryFixture).Assembly,
            Dependency,
            Boundary
        );

        await Assert.That(violations).Contains(typeof(HttpOutsideBoundaryFixture).FullName!);
    }

    [Test]
    public async Task FixtureUsingSystemNetHttpInsideTheBoundary_IsNotReported()
    {
        var violations = ArchitectureRules.FindTypesDependingOnOutside(
            typeof(HttpOutsideBoundaryFixture).Assembly,
            Dependency,
            "NetEvolve.Schemas.Tests.Architecture.Shared.Fixtures"
        );

        await Assert.That(violations).DoesNotContain(typeof(HttpOutsideBoundaryFixture).FullName!);
    }
}
