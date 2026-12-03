namespace NetEvolve.Schemas.XPath.Tests.Unit.Api;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>A host function that declares parameters gets the function conversion rules; one that declares none is unchanged (#586).</summary>
public class HostFunctionParameterTypeTests
{
    private static readonly XPathQName Name = new(ApiFixture.FunctionNamespace, "typed");

    private static XPathStaticContext Statics(XPathHostFunction function) =>
        ApiFixture.Builder().WithFunction(function).Build();

    private static TypedHostFunction Typed(
        XPathHostItemType itemType,
        XPathHostOccurrence occurrence = XPathHostOccurrence.ExactlyOne
    ) => new(Name, 1, 1, new XPathHostParameter("x", itemType, occurrence));

    [Test]
    public async Task Parameters_DefaultOfAFunctionThatDeclaresNone_IsEmpty(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var function = new ConstantFunction(Name, 0, 0, 1);

        await Assert.That(function.DeclaredParameters).IsEmpty();
    }

    [Test]
    public async Task Call_IntegerArgumentForDoubleParameter_ArrivesPromotedToDouble(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expression = ApiFixture.Compile("fn:typed(5)", Statics(Typed(XPathHostItemType.Double)));
        using var context = new XPathEvaluationContext();

        var result = expression.Evaluate(context);

        await Assert.That(result[0].TryGetDouble(out var value)).IsTrue();
        await Assert.That(value).IsEqualTo(5d);
    }

    [Test]
    public async Task Call_StringArgumentForDoubleParameter_IsXPTY0004(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = Statics(Typed(XPathHostItemType.Double));

        await Assert.That(ApiFixture.Run("fn:typed('x')", statics: statics)).IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task Call_FunctionThatDeclaresNoParameters_ReceivesArgumentsAsEvaluated(
        CancellationToken cancellationToken
    )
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

        var statics = Statics(Typed(XPathHostItemType.String));

        await Assert.That(ApiFixture.Run("fn:typed(())", statics: statics)).IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task Call_VariadicFunction_AppliesTheLastParameterToFurtherArguments(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = Statics(
            new TypedHostFunction(Name, 1, int.MaxValue, new XPathHostParameter("x", XPathHostItemType.Double))
        );

        await Assert.That(ApiFixture.Run("fn:typed(1, 'x')", statics: statics)).IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task Compile_MoreParametersThanMaxArity_ThrowsInvalidOperationException(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameter = new XPathHostParameter("x", XPathHostItemType.Double);
        var statics = Statics(new TypedHostFunction(Name, 1, 1, parameter, parameter));

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() =>
        {
            _ = ApiFixture.Compile("fn:typed(1)", statics);
            return Task.CompletedTask;
        });
    }

    [Test]
    public async Task Compile_FewerParametersThanMinArity_ThrowsInvalidOperationException(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = Statics(new TypedHostFunction(Name, 2, 2, new XPathHostParameter("x", XPathHostItemType.Double)));

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() =>
        {
            _ = ApiFixture.Compile("fn:typed(1, 2)", statics);
            return Task.CompletedTask;
        });
    }

    [Test]
    public async Task Call_ZeroOrOneParameter_AcceptsTheEmptySequence(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expression = ApiFixture.Compile(
            "fn:typed(())",
            Statics(Typed(XPathHostItemType.String, XPathHostOccurrence.ZeroOrOne))
        );
        using var context = new XPathEvaluationContext();

        await Assert.That(expression.Evaluate(context).Count).IsEqualTo(0);
    }

    [Test]
    public async Task Call_ZeroOrOneParameterWithTwoItems_IsXPTY0004(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = Statics(Typed(XPathHostItemType.String, XPathHostOccurrence.ZeroOrOne));

        await Assert.That(ApiFixture.Run("fn:typed(('a', 'b'))", statics: statics)).IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task Call_OneOrMoreParameterWithEmptySequence_IsXPTY0004(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = Statics(Typed(XPathHostItemType.String, XPathHostOccurrence.OneOrMore));

        await Assert.That(ApiFixture.Run("fn:typed(())", statics: statics)).IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task Call_ZeroOrMoreNodeParameterWithAnAtomicValue_IsXPTY0004(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = Statics(Typed(XPathHostItemType.Node, XPathHostOccurrence.ZeroOrMore));

        await Assert.That(ApiFixture.Run("fn:typed(1)", statics: statics)).IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task Call_UntypedAtomicArgumentForDoubleParameter_IsCastToDouble(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expression = ApiFixture.Compile("fn:typed(/a)", Statics(Typed(XPathHostItemType.Double)));
        using var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load("<a>2.5</a>")));

        var result = expression.Evaluate(context);

        await Assert.That(result[0].TryGetDouble(out var value)).IsTrue();
        await Assert.That(value).IsEqualTo(2.5d);
    }

    [Test]
    public async Task Compile_EveryItemType_IsBound(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var itemType in Enum.GetValues<XPathHostItemType>())
        {
            _ = ApiFixture.Compile("fn:typed(())", Statics(Typed(itemType, XPathHostOccurrence.ZeroOrMore)));
        }

        await Task.CompletedTask;
    }

    [Test]
    public async Task PublicEnumerations_ShareNamesAndValuesWithTheInternalOnes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var itemType in Enum.GetValues<XPathHostItemType>())
        {
            await Assert.That(((XPathItemType)(int)itemType).ToString()).IsEqualTo(itemType.ToString());
        }

        foreach (var occurrence in Enum.GetValues<XPathHostOccurrence>())
        {
            await Assert.That(((Occurrence)(int)occurrence).ToString()).IsEqualTo(occurrence.ToString());
        }
    }

    [Test]
    public async Task Parameter_ConstructedWithValues_ExposesThem(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameter = new XPathHostParameter("count", XPathHostItemType.Integer, XPathHostOccurrence.OneOrMore);

        await Assert.That(parameter.Name).IsEqualTo("count");
        await Assert.That(parameter.ItemType).IsEqualTo(XPathHostItemType.Integer);
        await Assert.That(parameter.Occurrence).IsEqualTo(XPathHostOccurrence.OneOrMore);
    }

    [Test]
    public async Task Parameter_DefaultOccurrence_IsExactlyOne(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameter = new XPathHostParameter("x", XPathHostItemType.String);

        await Assert.That(parameter.Occurrence).IsEqualTo(XPathHostOccurrence.ExactlyOne);
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments(" ")]
    public async Task Parameter_BlankName_ThrowsArgumentException(string? name, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _ = await Assert.ThrowsAsync<ArgumentException>(() =>
        {
            _ = new XPathHostParameter(name!, XPathHostItemType.String);
            return Task.CompletedTask;
        });
    }

    [Test]
    [Arguments(-1, 0)]
    [Arguments(18, 0)]
    [Arguments(0, -1)]
    [Arguments(0, 4)]
    public async Task Parameter_UndefinedEnumValue_ThrowsArgumentOutOfRangeException(
        int itemType,
        int occurrence,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        _ = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
        {
            _ = new XPathHostParameter("x", (XPathHostItemType)itemType, (XPathHostOccurrence)occurrence);
            return Task.CompletedTask;
        });
    }
}
