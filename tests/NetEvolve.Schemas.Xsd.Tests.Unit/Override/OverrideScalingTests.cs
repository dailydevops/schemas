namespace NetEvolve.Schemas.Xsd.Tests.Unit.Override;

using System;
using System.Diagnostics;
using System.Linq;
using NetEvolve.Schemas.Testing.Complexity;
using NetEvolve.Schemas.Xsd.Tests.Unit.Composition;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Composition.CompositionFixture;

/// <summary>Looking up the replaced components of an override takes time linear in the number of components (#1964).</summary>
public class OverrideScalingTests
{
    [Test]
    public async Task Override_WithManyComponents_LoadsInLinearTime(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var types = string.Concat(
            Enumerable
                .Range(0, 80_000)
                .Select(i => $"<xs:simpleType name=\"t{i}\"><xs:restriction base=\"xs:string\"/></xs:simpleType>")
        );

        var watch = Stopwatch.StartNew();
        var (set, issues) = Load(
            Schema($"<xs:override schemaLocation=\"b.xsd\">{types}</xs:override>"),
            new MapResolver().Add("file:///b.xsd", Schema(types))
        );
        watch.Stop();

        await Assert.That(issues.Count).IsEqualTo(0);
        await Assert.That(set.Units.Count).IsEqualTo(2);
        await Assert.That(watch.Elapsed).IsLessThan(ComplexityBound.Limit);
    }
}
