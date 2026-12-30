namespace NetEvolve.Schemas.Xsd.Tests.Unit.Override;

using System;
using System.Diagnostics;
using System.Linq;
using NetEvolve.Schemas.Xsd.Tests.Unit.Composition;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Composition.CompositionFixture;

/// <summary>Looking up the replaced components of an override takes time linear in the number of components (#1964).</summary>
public class OverrideScalingTests
{
    private const int Small = 2_000;
    private const int Factor = 8;

    // Both sizes run on the same machine, so its speed cancels out: linear loading takes about Factor times as long for
    // the large input, quadratic loading up to Factor * Factor = 64 times (more with cache misses: 74 measured).
    [Test]
    [NotInParallel]
    public async Task Override_WithManyComponents_LoadsInLinearTime(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var small = TimeSpan.MaxValue;
        var large = TimeSpan.MaxValue;

        // The fastest of several alternating runs drops the runs that JIT, GC or other processes slowed down.
        for (var run = 0; run < 3; run++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var elapsed = await MeasureAsync(Small);
            small = elapsed < small ? elapsed : small;

            elapsed = await MeasureAsync(Small * Factor);
            large = elapsed < large ? elapsed : large;
        }

        await Assert.That(large.TotalMilliseconds / small.TotalMilliseconds).IsLessThan(4 * Factor);
    }

    private static async Task<TimeSpan> MeasureAsync(int count)
    {
        var types = string.Concat(
            Enumerable
                .Range(0, count)
                .Select(i => $"<xs:simpleType name=\"t{i}\"><xs:restriction base=\"xs:string\"/></xs:simpleType>")
        );
        var root = Schema($"<xs:override schemaLocation=\"b.xsd\">{types}</xs:override>");
        var resolver = new MapResolver().Add("file:///b.xsd", Schema(types));

        // Garbage of the previous run is not part of this one.
        GC.Collect();
        var watch = Stopwatch.StartNew();
        var (set, issues) = Load(root, resolver);
        watch.Stop();

        await Assert.That(issues.Count).IsEqualTo(0);
        await Assert.That(set.Units.Count).IsEqualTo(2);
        return watch.Elapsed;
    }
}
