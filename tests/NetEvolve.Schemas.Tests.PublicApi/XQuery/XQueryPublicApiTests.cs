namespace NetEvolve.Schemas.Tests.PublicApi.XQuery;

using System.Reflection;
using NetEvolve.Schemas.Tests.PublicApi.Shared;

/// <summary>Pins the public API of the XQuery assembly per library target framework; the skeleton exposes no type.</summary>
public class XQueryPublicApiTests
{
    private const string AssemblyName = "NetEvolve.Schemas.XQuery";

    [Test]
    public async Task PublicApi_XQuery_MatchesApprovedSnapshot() =>
        await PublicApiHarness.VerifyAsync(Assembly.Load(AssemblyName), AssemblyName, [AssemblyName]);
}
