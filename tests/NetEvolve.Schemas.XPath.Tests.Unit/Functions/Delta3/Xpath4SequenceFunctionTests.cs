namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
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
    [Arguments("replicate", 2)]
    [Arguments("all-equal", 1)]
    [Arguments("all-equal", 2)]
    [Arguments("all-different", 1)]
    [Arguments("all-different", 2)]
    public async Task Registry_ResolvesTheValueFunctionsInXPath40Only(
        string local,
        int arity,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V31)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve(local, arity, out _, XPathVersion.V40)).IsTrue();
    }

    [Test]
    [Arguments("replicate((1, 2), 2)")]
    [Arguments("all-equal((1, 2))")]
    [Arguments("all-different((1, 2))")]
    public async Task Compile_ValueFunctions_InXPath31_ReturnXpst0017_AndInXPath40Succeed(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(ArrayFixture.Code(query, XPathVersion.V31)).IsEqualTo("XPST0017");
        await Assert.That(ArrayFixture.Code(query, XPathVersion.V40)).IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments("replicate", "0", 6, "0|0|0|0|0|0")]
    [Arguments("replicate", "1 2", 2, "1|2|1|2")]
    [Arguments("replicate", "1 2", 0, "")]
    [Arguments("replicate", "", 3, "")]
    [Arguments("all-equal", "1 2 3", 0, "false")]
    [Arguments("all-equal", "5 5 5", 0, "true")]
    [Arguments("all-equal", "", 0, "true")]
    [Arguments("all-equal", "7", 0, "true")]
    [Arguments("all-different", "1 2 3", 0, "true")]
    [Arguments("all-different", "1 2 1", 0, "false")]
    [Arguments("all-different", "", 0, "true")]
    public async Task ValueFunctions_FollowTheSpecificationExamples(
        string local,
        string values,
        int count,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(values);

        var input = Delta3Harness.IntsOf(values);
        var result =
            local == "replicate"
                ? Delta3Harness.Call(local, XPathVersion.V40, input, Delta3Harness.Ints(count))
                : Delta3Harness.Call(local, XPathVersion.V40, input);
        await Assert.That(Delta3Harness.Show(result)).IsEqualTo(expected);
    }

    [Test]
    public async Task Replicate_WithANegativeCount_IsATypeError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var failure = await Assert
            .That(() =>
                Delta3Harness.Call("replicate", XPathVersion.V40, Delta3Harness.Ints(1), Delta3Harness.Ints(-1))
            )
            .Throws<XPathException>();
        await Assert.That(failure!.Diagnostic.Code).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task AllEqual_UsesTheCollation(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string codepoint = "http://www.w3.org/2005/xpath-functions/collation/codepoint";
        await Assert
            .That(
                Delta3Harness.Show(
                    Delta3Harness.Call(
                        "all-equal",
                        XPathVersion.V40,
                        Delta3Harness.Str("a", "A"),
                        Delta3Harness.Str(codepoint)
                    )
                )
            )
            .IsEqualTo("false");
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
