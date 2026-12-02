namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Evaluate;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Evaluate;

/// <summary>The bounded least-recently-used cache of the compiled dynamic expressions (DEF-10, issue #22).</summary>
public class DynamicExpressionCacheTests
{
    [Test]
    public async Task Constructor_CapacityBelowOne_Throws() =>
        await Assert.That(() => new DynamicExpressionCache<string>(0)).Throws<ArgumentOutOfRangeException>();

    [Test]
    public async Task GetOrAdd_SameKey_CreatesOnce()
    {
        var cache = new DynamicExpressionCache<string>(2);
        var created = 0;

        var first = cache.GetOrAdd("a", _ => $"v{++created}");
        var second = cache.GetOrAdd("a", _ => $"v{++created}");

        await Assert.That(first).IsEqualTo("v1");
        await Assert.That(second).IsEqualTo("v1");
        await Assert.That(cache.Count).IsEqualTo(1);
    }

    [Test]
    public async Task GetOrAdd_BeyondTheCapacity_EvictsTheLeastRecentlyUsed()
    {
        var cache = new DynamicExpressionCache<string>(2);
        _ = cache.GetOrAdd("a", _ => "1");
        _ = cache.GetOrAdd("b", _ => "2");
        _ = cache.GetOrAdd("a", _ => "x");
        _ = cache.GetOrAdd("c", _ => "3");

        await Assert.That(cache.Count).IsEqualTo(2);
        await Assert.That(cache.Contains("a")).IsTrue();
        await Assert.That(cache.Contains("b")).IsFalse();
        await Assert.That(cache.Contains("c")).IsTrue();
    }

    [Test]
    public async Task GetOrAdd_NullFactory_Throws() =>
        await Assert
            .That(() => new DynamicExpressionCache<string>(1).GetOrAdd("a", null!))
            .Throws<ArgumentNullException>();
}
