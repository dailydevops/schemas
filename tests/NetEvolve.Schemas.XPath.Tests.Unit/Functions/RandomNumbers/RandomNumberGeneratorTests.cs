namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.RandomNumbers;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps.MapFixture;

/// <summary><c>fn:random-number-generator</c> (Functions and Operators 3.1, 17.3): a map with a number, the next generator, and a permutation function.</summary>
public class RandomNumberGeneratorTests
{
    [Test]
    [Arguments("map:size(random-number-generator(1))", "integer:3")]
    [Arguments("map:size(random-number-generator())", "integer:3")]
    [Arguments("map:get(random-number-generator(1), 'number') instance of xs:double", "boolean:True")]
    [Arguments("let $n := map:get(random-number-generator(1), 'number') return $n ge 0 and $n lt 1", "boolean:True")]
    [Arguments("map:get(random-number-generator(1), 'next') instance of function(*)", "boolean:True")]
    [Arguments("map:size(map:get(random-number-generator(1), 'next')())", "integer:3")]
    [Arguments("random-number-generator(1)?next instance of function() as map(xs:string, item())", "boolean:True")]
    [Arguments(
        "let $g := map:get(random-number-generator(1), 'next')() return map:get(map:get($g, 'next')(), 'number') lt 1",
        "boolean:True"
    )]
    public async Task Calling_ReturnsTheGeneratorMap(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(
        "map:get(random-number-generator(42), 'number') eq map:get(random-number-generator(42), 'number')",
        "boolean:True"
    )]
    [Arguments(
        "map:get(random-number-generator('a'), 'number') eq map:get(random-number-generator('a'), 'number')",
        "boolean:True"
    )]
    [Arguments(
        "map:get(random-number-generator(1), 'number') eq map:get(random-number-generator(2), 'number')",
        "boolean:False"
    )]
    [Arguments(
        "map:get(random-number-generator(1), 'number') eq map:get(map:get(random-number-generator(1), 'next')(), 'number')",
        "boolean:False"
    )]
    [Arguments(
        "map:get(map:get(random-number-generator(1), 'next')(), 'number') eq map:get(map:get(random-number-generator(1), 'next')(), 'number')",
        "boolean:True"
    )]
    [Arguments(
        "map:get(random-number-generator(), 'number') eq map:get(random-number-generator(), 'number')",
        "boolean:True"
    )]
    [Arguments(
        "deep-equal(map:get(random-number-generator(7), 'permute')(1 to 20), map:get(random-number-generator(7), 'permute')(1 to 20))",
        "boolean:True"
    )]
    public async Task Calling_IsDeterministic(string expression, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(
        "let $p := map:get(random-number-generator(3), 'permute')(1 to 10) return sum($p) eq 55 and count(distinct-values($p)) eq 10",
        "boolean:True"
    )]
    [Arguments("count(map:get(random-number-generator(3), 'permute')(1 to 10))", "integer:10")]
    [Arguments("count(map:get(random-number-generator(3), 'permute')(()))", "integer:0")]
    [Arguments("map:get(random-number-generator(3), 'permute')('x')", "string:x")]
    [Arguments("deep-equal(map:get(random-number-generator(3), 'permute')(1 to 30), 1 to 30)", "boolean:False")]
    public async Task Permuting_ReturnsAPermutation(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    public async Task Calling_WithMoreThanOneSeed_RaisesXPTY0004(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code("random-number-generator((1, 2))")).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Calling_BeforeXPath31_IsNotAFunction(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code("random-number-generator(1)", XPathVersion.V30)).IsEqualTo("XPST0017");
    }
}
