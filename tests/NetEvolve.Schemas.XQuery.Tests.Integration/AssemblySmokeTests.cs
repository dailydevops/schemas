namespace NetEvolve.Schemas.XQuery.Tests.Integration;

using System.Reflection;
using System.Runtime.CompilerServices;

public class AssemblySmokeTests
{
    [Test]
    public async Task XQueryAssembly_Loads_WithTheExpectedName()
    {
        var assembly = Assembly.Load("NetEvolve.Schemas.XQuery");

        await Assert.That(assembly.GetName().Name).IsEqualTo("NetEvolve.Schemas.XQuery");
    }

    [Test]
    public async Task XQueryAssembly_GrantsInternalsToThisTestAssembly()
    {
        var friends = Assembly
            .Load("NetEvolve.Schemas.XQuery")
            .GetCustomAttributes<InternalsVisibleToAttribute>()
            .Select(a => a.AssemblyName);

        await Assert.That(friends).Contains(typeof(AssemblySmokeTests).Assembly.GetName().Name!);
    }
}
