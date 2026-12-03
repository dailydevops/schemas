namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation.StaticTyping;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation.Optimization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Sequences;

/// <summary>
/// The optional static typing feature (XPath 2.0, 2.2.3.1 and 2.3, DEF-41, #53), smallest slice: with the internal switch on, the
/// arithmetic of two literals, and of a literal with the folded value of an earlier arithmetic, whose static types have no operator is
/// XPTY0004 while the expression is compiled, also in a branch that is never evaluated. With the switch off, which is the default,
/// the same expression compiles and the error is dynamic, where the specification places it.
/// </summary>
public class StaticTypingTests
{
    [Test]
    [Arguments("1 + 'a'")]
    [Arguments("'a' + 'b'")]
    [Arguments("'a' * 2")]
    [Arguments("2 div 'a'")]
    [Arguments("-'a'")]
    [Arguments("+'a'")]
    [Arguments("xs:date('2020-01-01') + 1")]
    [Arguments("xs:date('2020-01-01') * 2")]
    [Arguments("xs:dayTimeDuration('P1D') + xs:yearMonthDuration('P1Y')")]
    [Arguments("(1 + 2) + 'a'")]
    [Arguments("'a' + (1 + 2)")]
    [Arguments("2 * (-'a')")]
    [Arguments("xs:boolean('true') + 1")]
    public async Task Off_TheErrorIsDynamic_TheExpressionCompiles(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Compile(expression, staticTyping: false);

        await Assert.That(result.Success).IsTrue();
        using var context = new XPathEvaluationContext();
        var failure = await Assert.That(() => result.Expression!.Compiled.Evaluate(context)).Throws<XPathException>();
        await Assert.That(failure!.Diagnostic.Code).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("1 + 'a'")]
    [Arguments("'a' + 'b'")]
    [Arguments("'a' * 2")]
    [Arguments("2 div 'a'")]
    [Arguments("-'a'")]
    [Arguments("+'a'")]
    [Arguments("xs:date('2020-01-01') + 1")]
    [Arguments("xs:date('2020-01-01') * 2")]
    [Arguments("xs:dayTimeDuration('P1D') + xs:yearMonthDuration('P1Y')")]
    [Arguments("(1 + 2) + 'a'")]
    [Arguments("'a' + (1 + 2)")]
    [Arguments("2 * (-'a')")]
    [Arguments("xs:boolean('true') + 1")]
    [Arguments("if (false()) then 1 + 'a' else 2")]
    [Arguments("if (true()) then 2 else 1 + 'a'")]
    [Arguments("(1, 2)[. + 1 > 0], 1 + 'a'")]
    public async Task On_TheErrorIsAStaticXPTY0004WithItsLocation(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Compile(expression, staticTyping: true);

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Diagnostic.Code).IsEqualTo("XPTY0004");
        await Assert.That(result.Diagnostic.Offset).IsGreaterThanOrEqualTo(0);
        await Assert.That(result.Diagnostic.Length).IsGreaterThan(0);
    }

    [Test]
    public async Task On_TheLocationIsTheOffendingOperation(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Compile("2 + (1 + 'a')", staticTyping: true);

        await Assert.That(result.Diagnostic.Offset).IsEqualTo(5);
        await Assert.That(result.Diagnostic.Length).IsEqualTo(7);
    }

    [Test]
    [Arguments("1 + 2", "integer:3")]
    [Arguments("1 + 2.5", "decimal:3.5")]
    [Arguments("1 + xs:double('1')", "double:2")]
    [Arguments("-1", "integer:-1")]
    [Arguments("xs:date('2020-01-01') + xs:dayTimeDuration('P1D')", "date:2020-01-02")]
    [Arguments("xs:dayTimeDuration('P1D') * 2", "duration:P2D")]
    [Arguments("xs:untypedAtomic('1') + 1", "double:2")]
    [Arguments("() + 'a'", "")]
    [Arguments("1 + ()", "")]
    [Arguments("if (false()) then 1 else 2 + 3", "integer:5")]
    [Arguments("'a' = 'b'", "boolean:false")]
    public async Task OnAndOff_WellTypedExpressions_GiveTheSameResult(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var off = Compile(expression, staticTyping: false);
        var on = Compile(expression, staticTyping: true);

        await Assert.That(off.Success).IsTrue();
        await Assert.That(on.Success).IsTrue();
        await Assert.That(Show(on)).IsEqualTo(Show(off));
        await Assert.That(Show(on)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(". + 'a'")]
    [Arguments("(1 to 3) + 'a'")]
    [Arguments("count((1, 2)) + 'a'")]
    [Arguments("1 + string-length('a') + 'a'")]
    [Arguments("if (. = 1) then 1 + 2 else 3")]
    public async Task On_OperandsThatAreNotLiterals_AreNotInferredYet(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The slice infers the static type of literals and of arithmetic over them only; any other operand keeps the dynamic check.
        var result = Compile(expression, staticTyping: true);

        await Assert.That(result.Success).IsTrue();
    }

    [Test]
    public async Task On_ArithmeticThatFailsDynamicallyForAnotherReason_StillCompiles(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Division by zero is a dynamic error (FOAR0001), not a type error: the types have an operator.
        var result = Compile("1 div 0", staticTyping: true);

        await Assert.That(result.Success).IsTrue();
        using var context = new XPathEvaluationContext();
        var failure = await Assert.That(() => result.Expression!.Compiled.Evaluate(context)).Throws<XPathException>();
        await Assert.That(failure!.Diagnostic.Code).IsEqualTo("FOAR0001");
    }

    [Test]
    public async Task On_WithoutConstantFolding_OnlyDirectLiteralOperandsAreChecked(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var direct = Compile("1 + 'a'", staticTyping: true, XPathOptimizations.None);
        var nested = Compile("(1 + 2) + 'a'", staticTyping: true, XPathOptimizations.None);

        await Assert.That(direct.Success).IsFalse();
        await Assert.That(nested.Success).IsTrue();
    }

    [Test]
    public async Task On_AnEmptyOrUntypedLiteralOperand_IsNotTypedStatically(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The empty sequence has no single item type, and xs:untypedAtomic is cast to xs:double at run time: both keep the dynamic check.
        var empty = Compile("() + 'a'", staticTyping: true, XPathOptimizations.None);
        var untyped = Compile("xs:untypedAtomic('1') + 'a'", staticTyping: true);

        await Assert.That(empty.Success).IsTrue();
        await Assert.That(untyped.Success).IsTrue();
    }

    [Test]
    public async Task Default_TheSwitchIsOff(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = XPathEngine.TryCompile("1 + 'a'", "1 + 'a'", null, XPathEngine.AllSlots);

        await Assert.That(result.Success).IsTrue();
    }

    private static XPathCompileResult Compile(
        string expression,
        bool staticTyping,
        XPathOptimizations optimizations = XPathOptimizations.All
    ) =>
        XPathEngine.TryCompile(
            expression,
            expression,
            Statics,
            XPathEngine.AllSlots,
            optimizations,
            allowXPath3: true,
            staticTyping: staticTyping
        );

    private static string Show(XPathCompileResult result)
    {
        using var context = new XPathEvaluationContext();
        return SequencesHarness.Show(result.Expression!.Compiled.Evaluate(context));
    }

    private static readonly XPathStaticContext Statics = XPathStaticContext
        .Default.ToBuilder()
        .WithVersion(XPathVersion.V31)
        .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
        .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
        .Build();
}
