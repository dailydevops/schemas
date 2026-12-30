namespace NetEvolve.Schemas.XQuery.Tests.Unit.Api;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;

public sealed class XQueryExpressionTests
{
    [Test]
    public async Task Compile_AndEvaluate_ReturnsTheValue(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expression = XQueryExpression.Compile("1 + 2", cancellationToken: cancellationToken);
        using var context = new XQueryEvaluationContext();

        var result = expression.Evaluate(context);

        await Assert.That(expression.Source).IsEqualTo("1 + 2");
        await Assert.That(expression.Version).IsEqualTo(XQueryVersion.V10);
        await Assert.That(Integer(result)).IsEqualTo(3);
    }

    [Test]
    public async Task TryCompile_OfASyntaxError_ReturnsTheDiagnostic(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = XQueryExpression.TryCompile("1 +", cancellationToken: cancellationToken);

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Expression).IsNull();
        await Assert.That(result.Diagnostic.Code).IsEqualTo("XPST0003");
    }

    [Test]
    public async Task TryCompile_OfTheSimpleMapOperatorInXQuery10_ReturnsASyntaxError(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = XQueryExpression.TryCompile("1 ! .", cancellationToken: cancellationToken);

        await Assert.That(result.Diagnostic.Code).IsEqualTo("XPST0003");
    }

    [Test]
    public async Task Compile_OfASyntaxError_ThrowsXQueryException(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var exception = await Assert
            .That(() => XQueryExpression.Compile("1 +", cancellationToken: cancellationToken))
            .Throws<XQueryException>();

        await Assert.That(exception!.Code).IsEqualTo("XPST0003");
    }

    [Test]
    public async Task Evaluate_OfFnError_ThrowsWithDiagnosticErrorObjectAndInnerException(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expression = XQueryExpression.Compile("error((), 'boom', 42)", cancellationToken: cancellationToken);
        using var context = new XQueryEvaluationContext();

        var exception = await Assert.That(() => _ = expression.Evaluate(context)).Throws<XQueryException>();

        await Assert.That(exception!.Code).IsEqualTo("FOER0000");
        await Assert.That(exception.Message).IsEqualTo("boom");
        await Assert.That(Integer(exception.ErrorObject!.Value)).IsEqualTo(42);
        await Assert.That(exception.InnerException).IsTypeOf<XPathException>();
    }

    [Test]
    public async Task TryEvaluate_OfADynamicError_ReturnsTheStatusAndAnEmptyValue(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expression = XQueryExpression.Compile(
            "declare variable $v external; $v",
            cancellationToken: cancellationToken
        );
        using var context = new XQueryEvaluationContext();

        var result = expression.TryEvaluate(context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(result.Value.Count).IsEqualTo(0);
        await Assert.That(result.Diagnostic.Code).IsEqualTo("XPDY0002");
    }

    [Test]
    public async Task Evaluate_OfAnExternalVariable_ReadsTheContext(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var name = new XPathQName(string.Empty, "v");
        var statics = XQueryStaticContext.Default.ToBuilder().WithVariable(name).Build();
        var expression = XQueryExpression.Compile("$v * 2", statics, cancellationToken: cancellationToken);
        using var context = new XQueryEvaluationContext();
        context.Variables.Set(name, XdmItem.FromInteger(21));

        var result = expression.TryEvaluate(context);

        await Assert.That(Integer(result.Value)).IsEqualTo(42);
    }

    [Test]
    public async Task Evaluate_OfAContextItem_ReadsTheContext(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expression = XQueryExpression.Compile(". + position() + last()", cancellationToken: cancellationToken);
        using var context = new XQueryEvaluationContext();
        context.SetContextItem(XdmItem.FromInteger(1), 2, 3);

        await Assert.That(Integer(expression.Evaluate(context))).IsEqualTo(6);
    }

    [Test]
    public async Task Evaluate_WithAHostFunction_CallsIt(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = XQueryStaticContext
            .Default.ToBuilder()
            .WithNamespace("app", "urn:example:app")
            .WithFunction(new AnswerFunction("urn:example:app"))
            .Build();
        var expression = XQueryExpression.Compile("app:answer()", statics, cancellationToken: cancellationToken);
        using var context = new XQueryEvaluationContext();

        await Assert.That(Integer(expression.Evaluate(context))).IsEqualTo(42);
    }

    [Test]
    public async Task HostFunction_WinsOverAQueryFunctionOfTheSameName(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = XQueryStaticContext
            .Default.ToBuilder()
            .WithFunction(new AnswerFunction("http://www.w3.org/2005/xquery-local-functions"))
            .Build();
        var expression = XQueryExpression.Compile(
            "declare function local:answer() { 1 }; local:answer()",
            statics,
            cancellationToken: cancellationToken
        );
        using var context = new XQueryEvaluationContext();

        await Assert.That(Integer(expression.Evaluate(context))).IsEqualTo(42);
    }

    [Test]
    public async Task StaticContext_Settings_AreAppliedAndReadBack(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = XQueryStaticContext
            .Default.ToBuilder()
            .WithVersion(XQueryVersion.V10)
            .WithBaseUri(new Uri("urn:example:base"))
            .WithDefaultElementNamespace("urn:example:ns")
            .WithMaxRecursionDepth(5)
            .WithMaxModuleCount(3)
            .Build();

        await Assert.That(statics.BaseUri!.OriginalString).IsEqualTo("urn:example:base");
        await Assert.That(statics.DefaultElementNamespace).IsEqualTo("urn:example:ns");
        await Assert.That(statics.MaxRecursionDepth).IsEqualTo(5);
        await Assert.That(statics.MaxModuleCount).IsEqualTo(3);
        await Assert
            .That(
                XQueryExpression
                    .TryCompile("((((((((1))))))))", statics, cancellationToken: cancellationToken)
                    .Diagnostic.Code
            )
            .IsEqualTo("XPST0003");
    }

    [Test]
    public async Task StaticContext_Defaults_AreTheDocumentedOnes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = XQueryStaticContext.Default;

        await Assert.That(statics.MaxRecursionDepth).IsEqualTo(100);
        await Assert.That(statics.MaxModuleCount).IsEqualTo(16);
        await Assert.That(statics.ModuleResolver).IsNull();
        await Assert.That(statics.BaseUri).IsNull();
    }

    [Test]
    public async Task StaticContext_InvalidArguments_Throw(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var builder = XQueryStaticContext.Default.ToBuilder();

        await Assert.That(() => builder.WithMaxModuleCount(0)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => builder.WithMaxRecursionDepth(201)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => builder.WithVersion((XQueryVersion)7)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task StaticContext_UnknownDefaultCollation_ThrowsXQueryException(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var builder = XQueryStaticContext.Default.ToBuilder().WithDefaultCollation("urn:example:none");

        var exception = await Assert.That(() => builder.Build()).Throws<XQueryException>();

        await Assert.That(exception!.Code).IsEqualTo("FOCH0002");
    }

    [Test]
    public async Task EvaluationContext_Defaults_DenyAndBound(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var context = new XQueryEvaluationContext();

        await Assert.That(context.ResourceResolver).IsNull();
        await Assert.That(context.AllowExternalEntities).IsFalse();
        await Assert.That(context.MaxExternalResources).IsEqualTo(16);
        await Assert.That(context.MaxRecursionDepth).IsEqualTo(200);
        await Assert.That(context.WorkBudget).IsNull();
        await Assert.That(() => context.MaxRecursionDepth = 201).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => context.MaxExternalResources = 0).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task EvaluationContext_MaxRecursionDepth_BoundsFunctionCalls(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expression = XQueryExpression.Compile(
            "declare function local:f($n) { if ($n = 0) then 0 else local:f($n - 1) }; local:f(20) + 0",
            cancellationToken: cancellationToken
        );
        using var context = new XQueryEvaluationContext { MaxRecursionDepth = 2 };

        var result = expression.TryEvaluate(context);

        await Assert.That(result.Diagnostic.Code).IsEqualTo("{urn:netevolve:schemas:xpath}XP0003");
    }

    [Test]
    public async Task EvaluationContext_WorkBudget_EndsTheEvaluation(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expression = XQueryExpression.Compile(
            "count(for $i in 1 to 100000 return $i)",
            cancellationToken: cancellationToken
        );
        using var context = new XQueryEvaluationContext { WorkBudget = new XPathWorkBudget(10) };

        var result = expression.TryEvaluate(context);

        await Assert.That(result.Diagnostic.Code).IsEqualTo("{urn:netevolve:schemas:xpath}XP0010");
    }

    [Test]
    public async Task CanceledToken_IsNeverTranslated(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expression = XQueryExpression.Compile(
            "count(for $i in 1 to 100000 return $i)",
            cancellationToken: cancellationToken
        );
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        using var context = new XQueryEvaluationContext { CancellationToken = source.Token };

        await Assert.That(() => _ = expression.TryEvaluate(context)).Throws<OperationCanceledException>();
        await Assert
            .That(() => _ = XQueryExpression.TryCompile("1", cancellationToken: source.Token))
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task DisposedContextAndNulls_Throw(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expression = XQueryExpression.Compile("1", cancellationToken: cancellationToken);
        var context = new XQueryEvaluationContext();
        context.Dispose();

        await Assert.That(() => _ = expression.TryEvaluate(context)).Throws<ObjectDisposedException>();
        await Assert.That(() => _ = expression.Evaluate(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => _ = XQueryExpression.TryCompile(null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task Reset_ClearsVariablesAndContextItem(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expression = XQueryExpression.Compile(".", cancellationToken: cancellationToken);
        using var context = new XQueryEvaluationContext();
        context.SetContextItem(XdmItem.FromInteger(1));

        context.Reset();

        await Assert.That(expression.TryEvaluate(context).Diagnostic.Code).IsEqualTo("XPDY0002");
    }

    [Test]
    public async Task Results_CompareByValue(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var first = XQueryExpression.TryCompile("1 +", cancellationToken: cancellationToken);
        var second = XQueryExpression.TryCompile("1 +", cancellationToken: cancellationToken);
        using var context = new XQueryEvaluationContext();
        var expression = XQueryExpression.Compile("()", cancellationToken: cancellationToken);

        await Assert.That(first == second).IsTrue();
        await Assert.That(first != second).IsFalse();
        await Assert.That(first.GetHashCode()).IsEqualTo(second.GetHashCode());
        await Assert.That(expression.TryEvaluate(context) == expression.TryEvaluate(context)).IsTrue();
    }

    private static long Integer(XdmSequence value) =>
        value.Count == 1 && value[0].TryGetInteger(out var result) ? (long)result : long.MinValue;

    private sealed class AnswerFunction(string namespaceName)
        : XPathHostFunction(new XPathQName(namespaceName, "answer"), 0, 0)
    {
        public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
        {
            invocation.Result = XdmSequence.Create(XdmItem.FromInteger(42));
            return XPathEvaluationStatus.Ok;
        }
    }
}
