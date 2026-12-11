namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Arrays;

/// <summary>The XPath 4.0 sequence functions <c>fn:foot</c>, <c>fn:trunk</c>, and <c>fn:items-at</c> (Functions and Operators 4.0, 2.1).</summary>
public class Xpath4SequenceFunctionTests
{
    [Test]
    [Arguments("foot", 1)]
    [Arguments("trunk", 1)]
    [Arguments("items-at", 2)]
    public async Task Registry_ResolvesInXPath40Only(string local, int arity, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V20)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V30)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V31)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V40)).IsTrue();
    }

    [Test]
    public async Task Registry_KeepsXPath31FunctionsVisibleInXPath40(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Delta3Harness.TryResolve("head", 1, out _, XPathVersion.V40)).IsTrue();
        await Assert.That(Delta3Harness.TryResolve("string-join", 2, out _, XPathVersion.V40)).IsTrue();
    }

    [Test]
    [Arguments("foot((1, 2))")]
    [Arguments("trunk((1, 2))")]
    [Arguments("items-at((1, 2), 1)")]
    public async Task Compile_InXPath31_ReturnsXpst0017_AndInXPath40Succeeds(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Code(query, XPathVersion.V31)).IsEqualTo("XPST0017");
        await Assert.That(ArrayFixture.Code(query, XPathVersion.V40)).IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments("foot", "1 2 3 4 5", "5")]
    [Arguments("foot", "9", "9")]
    [Arguments("foot", "", "")]
    [Arguments("trunk", "1 2 3 4 5", "1|2|3|4")]
    [Arguments("trunk", "9", "")]
    [Arguments("trunk", "", "")]
    public async Task FootAndTrunk_FollowTheSpecificationExamples(
        string local,
        string values,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(values);

        await Assert
            .That(Delta3Harness.Show(Delta3Harness.Call(local, XPathVersion.V40, Delta3Harness.IntsOf(values))))
            .IsEqualTo(expected);
    }

    [Test]
    [Arguments("11 12 13 14 15 16 17 18 19 20", "4", "14")]
    [Arguments("11 12 13 14 15 16 17 18 19 20", "4 5 6", "14|15|16")]
    [Arguments("11 12 13 14 15 16 17 18 19 20", "7 3", "17|13")]
    [Arguments("11 12 13", "0 4 -1 2 2", "12|12")]
    [Arguments("11 12 13", "", "")]
    [Arguments("", "1", "")]
    public async Task ItemsAt_ReturnsTheItemsInTheOrderOfThePositions(
        string input,
        string positions,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(positions);

        await Assert
            .That(
                Delta3Harness.Show(
                    Delta3Harness.Call(
                        "items-at",
                        XPathVersion.V40,
                        Delta3Harness.IntsOf(input),
                        Delta3Harness.IntsOf(positions)
                    )
                )
            )
            .IsEqualTo(expected);
    }
}
