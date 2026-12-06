namespace NetEvolve.Schemas.XPath.Tests.Unit.Context;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;

public class StaticTypingOptionTests
{
    [Test]
    public async Task Default_StaticTyping_IsFalse()
    {
        await Assert.That(XPathStaticContext.Default.StaticTyping).IsFalse();
        await Assert.That(new XPathStaticContext.Builder().Build().StaticTyping).IsFalse();
    }

    [Test]
    public async Task WithStaticTyping_NoArgument_TurnsTheOptionOn()
    {
        var context = XPathStaticContext.Default.ToBuilder().WithStaticTyping().Build();

        await Assert.That(context.StaticTyping).IsTrue();
        await Assert.That(XPathStaticContext.Default.StaticTyping).IsFalse();
    }

    [Test]
    public async Task WithStaticTyping_False_TurnsTheOptionOff()
    {
        var context = XPathStaticContext.Default.ToBuilder().WithStaticTyping().WithStaticTyping(false).Build();

        await Assert.That(context.StaticTyping).IsFalse();
    }

    [Test]
    public async Task ToBuilder_CopiesTheOption()
    {
        var on = XPathStaticContext.Default.ToBuilder().WithStaticTyping().Build();

        await Assert.That(on.ToBuilder().Build().StaticTyping).IsTrue();
        await Assert.That(on.ToBuilder().WithNamespace("p", "urn:p").Build().StaticTyping).IsTrue();
    }

    [Test]
    [Arguments(XPathVersion.V20)]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task Build_StaticTypingWithoutCompatibility_IsAccepted(XPathVersion version)
    {
        var context = XPathStaticContext.Default.ToBuilder().WithVersion(version).WithStaticTyping().Build();

        await Assert.That(context.StaticTyping).IsTrue();
    }

    [Test]
    public async Task Build_StaticTypingWithCompatibility_ThrowsInvalidOperationException()
    {
        var builder = XPathStaticContext.Default.ToBuilder().WithXPath10Compatibility(true).WithStaticTyping();

        _ = await Assert.That(() => builder.Build()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Build_CompatibilitySetAfterStaticTyping_ThrowsInvalidOperationException()
    {
        var builder = XPathStaticContext.Default.ToBuilder().WithStaticTyping().WithXPath10Compatibility(true);

        _ = await Assert.That(() => builder.Build()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Build_CompatibilityWithStaticTypingOff_IsAccepted()
    {
        var context = XPathStaticContext
            .Default.ToBuilder()
            .WithXPath10Compatibility(true)
            .WithStaticTyping(false)
            .Build();

        await Assert.That(context.XPath10Compatibility).IsTrue();
        await Assert.That(context.StaticTyping).IsFalse();
    }

    [Test]
    [Arguments("1 + 2")]
    [Arguments("(1, 2, 3)[. > 1]")]
    [Arguments("for $i in 1 to 3 return $i * 2")]
    [Arguments("string-join(('a', 'b'), '-')")]
    public async Task Evaluate_StaticTypingOn_MatchesTheOptionOff(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);

        var off = XPathStaticContext.Default;
        var on = off.ToBuilder().WithStaticTyping().Build();

        using var context = new XPathEvaluationContext();
        var expected = XPathExpression.Compile(expression, off).Evaluate(context);
        var actual = XPathExpression.Compile(expression, on).Evaluate(context);

        await Assert.That(actual.Count).IsEqualTo(expected.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            await Assert.That(actual[i].ToString()).IsEqualTo(expected[i].ToString());
        }
    }

    [Test]
    public async Task TryCompile_StaticTypingOn_ReportsTheSameErrorAsTheOptionOff()
    {
        var off = XPathExpression.TryCompile("1 +", XPathStaticContext.Default);
        var on = XPathExpression.TryCompile("1 +", XPathStaticContext.Default.ToBuilder().WithStaticTyping().Build());

        await Assert.That(off.Success).IsFalse();
        await Assert.That(on.Success).IsFalse();
        await Assert.That(on.Diagnostic.Code).IsEqualTo(off.Diagnostic.Code);
    }
}
