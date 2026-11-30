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
    [Arguments("random-number-generator(1)?number instance of xs:double", "boolean:true")]
    [Arguments("random-number-generator(1)?number ge 0 and random-number-generator(1)?number lt 1", "boolean:true")]
    [Arguments("random-number-generator(1)?next instance of function(*)", "boolean:true")]
    [Arguments("random-number-generator(1)?next() ! map:size(.)", "integer:3")]
    [Arguments("random-number-generator(1)?next()?next()?number lt 1", "boolean:true")]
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
    [Arguments("random-number-generator(42)?number eq random-number-generator(42)?number", "boolean:true")]
    [Arguments("random-number-generator('a')?number eq random-number-generator('a')?number", "boolean:true")]
    [Arguments("random-number-generator(1)?number eq random-number-generator(2)?number", "boolean:false")]
    [Arguments("random-number-generator(1)?number eq random-number-generator(1)?next()?number", "boolean:false")]
    [Arguments("random-number-generator(1)?next()?number eq random-number-generator(1)?next()?number", "boolean:true")]
    [Arguments("random-number-generator()?number eq random-number-generator()?number", "boolean:true")]
    [Arguments(
        "deep-equal(random-number-generator(7)?permute(1 to 20), random-number-generator(7)?permute(1 to 20))",
        "boolean:true"
    )]
    public async Task Calling_IsDeterministic(string expression, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("random-number-generator(3)?permute(1 to 10) => sort() => deep-equal(1 to 10)", "boolean:true")]
    [Arguments("count(random-number-generator(3)?permute(1 to 10))", "integer:10")]
    [Arguments("count(random-number-generator(3)?permute(()))", "integer:0")]
    [Arguments("random-number-generator(3)?permute('x')", "string:x")]
    [Arguments("deep-equal(random-number-generator(3)?permute(1 to 30), 1 to 30)", "boolean:false")]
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
