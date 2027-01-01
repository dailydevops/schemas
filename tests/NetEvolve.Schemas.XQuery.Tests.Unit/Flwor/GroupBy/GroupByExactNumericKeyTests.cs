namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flwor.GroupBy;

using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>
/// XQuery 4.0 groups numeric keys of different types by their exact values, as <c>fn:distinct-values</c> does, so the decimal 1.1 and the
/// double 1.1e0 are two groups; XQuery 3.1 and lower promote the decimal to the double and find one group.
/// </summary>
public class GroupByExactNumericKeyTests
{
    private const string Query = "string(count(for $n in (1.1, 1.1e0, 2.1, 2.1e0, 3.5, 3.5e0) group by $n return $n))";

    [Test]
    public async Task GroupBy_NumbersOfDifferentTypes_UnderVersion40_GroupsByExactValue() =>
        await Assert.That(RunAt(Query, XQueryVersion.V40)).IsEqualTo(("5", string.Empty));

    [Test]
    public async Task GroupBy_NumbersOfDifferentTypes_UnderVersion31_PromotesTheDecimal() =>
        await Assert.That(RunAt(Query, XQueryVersion.V31)).IsEqualTo(("3", string.Empty));
}
