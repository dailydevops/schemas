namespace NetEvolve.Schemas.XPath.Tests.Unit.Api;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;

/// <summary>A host function that declares parameter types gets the function conversion rules; one that declares none is unchanged (#586).</summary>
public class HostFunctionParameterTypeTests
{
    private static readonly XPathQName Name = new(ApiFixture.FunctionNamespace, "typed");

    private static XPathStaticContext Statics(XPathHostFunction function) =>
        ApiFixture.Builder().WithFunction(function).Build();

    [Test]
    public async Task ParameterTypes_DefaultOfAFunctionThatDeclaresNone_IsEmpty(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var function = new ConstantFunction(Name, 0, 0, 1);

        await Assert.That(function.ParameterTypes).IsEmpty();
    }

    [Test]
    public async Task Call_IntegerArgumentForDoubleParameter_ArrivesPromotedToDouble(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expression = ApiFixture.Compile("fn:typed(5)", Statics(new TypedHostFunction(Name, 1, 1, "xs:double")));
        using var context = new XPathEvaluationContext();

        var result = expression.Evaluate(context);

        await Assert.That(result[0].TryGetDouble(out var value)).IsTrue();
        await Assert.That(value).IsEqualTo(5d);
    }

    [Test]
    public async Task Call_StringArgumentForDoubleParameter_IsXPTY0004(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = Statics(new TypedHostFunction(Name, 1, 1, "xs:double"));

        await Assert.That(ApiFixture.Run("fn:typed('x')", statics: statics)).IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task Call_FunctionThatDeclaresNoTypes_ReceivesArgumentsAsEvaluated(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = Statics(new TypedHostFunction(Name, 1, 1));
        var expression = ApiFixture.Compile("fn:typed(5)", statics);
        using var context = new XPathEvaluationContext();

        var result = expression.Evaluate(context);

        await Assert.That(result[0].TryGetInteger(out var value)).IsTrue();
        await Assert.That(value).IsEqualTo(5L);
    }

    [Test]
    public async Task Call_EmptySequenceForExactlyOneParameter_IsXPTY0004(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = Statics(new TypedHostFunction(Name, 1, 1, "xs:string"));

        await Assert.That(ApiFixture.Run("fn:typed(())", statics: statics)).IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task Call_VariadicFunction_AppliesTheLastTypeToFurtherArguments(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = Statics(new TypedHostFunction(Name, 1, int.MaxValue, "xs:double"));

        await Assert.That(ApiFixture.Run("fn:typed(1, 'x')", statics: statics)).IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task Compile_InvalidParameterType_IsXPST0003(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = Statics(new TypedHostFunction(Name, 1, 1, "xs:double extra"));

        await Assert.That(ApiFixture.Run("fn:typed(1)", statics: statics)).IsEqualTo("error:XPST0003");
    }

    [Test]
    public async Task Compile_UnboundPrefixInParameterType_IsXPST0081(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = Statics(new TypedHostFunction(Name, 1, 1, "nope:double"));

        await Assert.That(ApiFixture.Run("fn:typed(1)", statics: statics)).IsEqualTo("error:XPST0081");
    }

    [Test]
    public async Task Compile_MoreParameterTypesThanMaxArity_ThrowsInvalidOperationException(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = Statics(new TypedHostFunction(Name, 1, 1, "xs:double", "xs:double"));

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() =>
        {
            _ = ApiFixture.Compile("fn:typed(1)", statics);
            return Task.CompletedTask;
        });
    }
}
