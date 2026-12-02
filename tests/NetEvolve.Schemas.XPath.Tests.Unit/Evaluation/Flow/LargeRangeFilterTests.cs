namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Flow;

using System;
using static NetEvolve.Schemas.XPath.Tests.Unit.Api.ApiFixture;

/// <summary>A positional filter on an unread lazy range reads it through a cursor, so memory follows the selected items (#1854).</summary>
public class LargeRangeFilterTests
{
    private const long Budget = 256 * 1024;

    private static long Allocated(string expression)
    {
        _ = Run(expression); // warm up: JIT and caches do not count
        var before = GC.GetAllocatedBytesForCurrentThread();
        _ = Run(expression);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    [Test]
    [Arguments("(1 to 10000000)[1]")]
    [Arguments("(1 to 10000000)[position() le 3]")]
    [Arguments("(1 to 10000000)[last()]")]
    public async Task PositionalFilter_OverALargeRange_DoesNotMaterializeTheRange(string expression) =>
        await Assert.That(Allocated(expression)).IsLessThan(Budget);

    [Test]
    [Arguments("(5 to 10)[1]", "5")]
    [Arguments("(5 to 10)[3]", "7")]
    [Arguments("(5 to 10)[last()]", "10")]
    [Arguments("count((5 to 10)[position() le 3])", "3")]
    [Arguments("count((5 to 10)[position() ge 5])", "2")]
    [Arguments("count((5 to 10)[7])", "0")]
    [Arguments("count((5 to 10)[position() = 2][. = 6])", "1")]
    public async Task PositionalFilter_OverARange_KeepsItsResult(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);
}
