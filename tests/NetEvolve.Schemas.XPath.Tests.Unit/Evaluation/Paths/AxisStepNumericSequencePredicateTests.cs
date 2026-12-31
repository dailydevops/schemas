namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Paths;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// A predicate of an axis step that yields a sequence of numbers selects the items at those positions under XPath 4.0, as the predicate of a
/// filter expression does; the bounds of a range are clamped to the size of the list and the range is never built (#3584). Under XPath 3.1 such a
/// predicate has no effective boolean value.
/// </summary>
public class AxisStepNumericSequencePredicateTests
{
    private const string Items =
        "parse-xml('<r><i>0</i><i>1</i><i>2</i><i>3</i><i>4</i><i>5</i><i>6</i><i>7</i><i>8</i><i>9</i></r>')/r";

    private static string Values(string step, XPathVersion version = XPathVersion.V40) =>
        MapFixture.Run($"string-join({Items}/{step} ! string(), ',')", version);

    [Test]
    [Arguments("*[6 to 7]", "string:5,6")]
    [Arguments("*[6 to last()]", "string:5,6,7,8,9")]
    [Arguments("*[last() - 1 to last()]", "string:8,9")]
    [Arguments("*[last() - 4 to 7]", "string:5,6")]
    [Arguments("*[2 to last() - 1]", "string:1,2,3,4,5,6,7,8")]
    [Arguments("*[0 to 2]", "string:0,1")]
    [Arguments("*[-5 to 2]", "string:0,1")]
    [Arguments("*[5 to 1]", "string:")]
    [Arguments("*[11 to 20]", "string:")]
    [Arguments("*[2 to 6][position() mod 2 = 1]", "string:1,3,5")]
    [Arguments("*[(1, 3)]", "string:0,2")]
    [Arguments("*[(3, 1, 3)]", "string:0,2")]
    [Arguments("*[(1.0, 2.0)]", "string:0,1")]
    [Arguments("*[()]", "string:")]
    [Arguments("*[4]", "string:3")]
    [Arguments("descendant::i[8 to 9]", "string:7,8")]
    public async Task NumericSequencePredicate_UnderXPath40_SelectsThePositions(
        string step,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Values(step)).IsEqualTo(expected);
    }

    // The bounds are clamped, so a range beyond the range size limit and beyond 64 bits selects the items that exist.
    [Test]
    [Arguments("*[3 to 113667776004]", "string:2,3,4,5,6,7,8,9")]
    [Arguments("*[last() - 113667776003 to 1]", "string:0")]
    [Arguments("*[2 to 99999999999999999999999]", "string:1,2,3,4,5,6,7,8,9")]
    [Arguments("*[-99999999999999999999999 to 2]", "string:0,1")]
    [Arguments("*[2 to 10][position() mod 113667776004 = 1]", "string:1")]
    public async Task RangePredicate_WithHugeBounds_IsClampedWithoutBuildingTheRange(
        string step,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Values(step)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("*[(1, 'a')]")]
    [Arguments("*[('a', 'b')]")]
    public async Task SequenceWithAnItemThatIsNoNumber_UnderXPath40_StillRaisesFORG0006(
        string step,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code($"{Items}/{step}", XPathVersion.V40)).IsEqualTo("FORG0006");
    }

    [Test]
    [Arguments("*[6 to 7]")]
    [Arguments("*[1 to last()]")]
    [Arguments("*[(1, 3)]")]
    [Arguments("descendant::i[2 to 3]")]
    public async Task NumericSequencePredicate_UnderXPath31_StillRaisesFORG0006(
        string step,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code($"{Items}/{step}", XPathVersion.V31)).IsEqualTo("FORG0006");
    }

    [Test]
    [Arguments("*[2]", "string:1")]
    [Arguments("*[last()]", "string:9")]
    [Arguments("*[position() > 8]", "string:8,9")]
    [Arguments("*[. = '4']", "string:4")]
    public async Task SingleNumberAndBooleanPredicates_AreUnchangedUnderXPath31(
        string step,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Values(step, XPathVersion.V31)).IsEqualTo(expected);
    }
}
