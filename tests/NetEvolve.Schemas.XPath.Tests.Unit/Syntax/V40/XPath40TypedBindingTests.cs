namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Flow30;
using NetEvolve.Schemas.XPath.Types;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>
/// The positional and typed variable bindings of XPath 4.0: <c>for $i as T at $p in E</c>, <c>let $x as T := E</c>, and
/// <c>some|every $x as T in E</c>.
/// </summary>
public class XPath40TypedBindingTests
{
    private static readonly XPathStaticContext Statics = XPathStaticContext
        .Default.ToBuilder()
        .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
        .Build();

    [Test]
    [Arguments(
        "for $i at $p in $s return $p",
        "ForExpression(VariableBinding(i VariableReference(s) p) VariableReference(p))"
    )]
    [Arguments(
        "for $i as xs:integer in $s return $i",
        "ForExpression(VariableBinding(i VariableReference(s) SequenceType<Occurrence=ExactlyOne>(AtomicType(xs:integer))) VariableReference(i))"
    )]
    [Arguments(
        "for $i as xs:integer at $p in $s return $p",
        "ForExpression(VariableBinding(i VariableReference(s) SequenceType<Occurrence=ExactlyOne>(AtomicType(xs:integer)) p) VariableReference(p))"
    )]
    [Arguments(
        "let $x as xs:integer := 1 return $x",
        "LetExpression(VariableBinding(x IntegerLiteral<Lexeme=1> SequenceType<Occurrence=ExactlyOne>(AtomicType(xs:integer))) VariableReference(x))"
    )]
    [Arguments(
        "let $x as xs:integer* := (1, 2) return $x",
        "LetExpression(VariableBinding(x ParenthesizedExpression(SequenceExpression(IntegerLiteral<Lexeme=1> IntegerLiteral<Lexeme=2>)) SequenceType<Occurrence=ZeroOrMore>(AtomicType(xs:integer))) VariableReference(x))"
    )]
    [Arguments(
        "some $x as xs:integer in 1 satisfies $x",
        "QuantifiedExpression<Quantifier=Some>(VariableBinding(x IntegerLiteral<Lexeme=1> SequenceType<Occurrence=ExactlyOne>(AtomicType(xs:integer))) VariableReference(x))"
    )]
    [Arguments(
        "every $x as xs:integer in 1 satisfies $x",
        "QuantifiedExpression<Quantifier=Every>(VariableBinding(x IntegerLiteral<Lexeme=1> SequenceType<Occurrence=ExactlyOne>(AtomicType(xs:integer))) VariableReference(x))"
    )]
    public async Task Parse_BindingForms_InVersion40(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("for $i at $p in $s return $p")]
    [Arguments("for $i as xs:integer in $s return $i")]
    [Arguments("let $x as xs:integer := 1 return $x")]
    [Arguments("some $x as xs:integer in 1 satisfies $x")]
    [Arguments("every $x as xs:integer in 1 satisfies $x")]
    public async Task Parse_BindingForms_InVersion31_FailWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("some $x as xs:integer in 1 satisfies $x")]
    [Arguments("every $x as xs:integer in 1 satisfies $x")]
    public async Task Parse_TypedQuantified_InVersion20_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V20);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    public async Task Parse_UntypedBindings_AreUnchangedInVersion40() =>
        await Assert
            .That(Tree("for $i in $s return $i", XPathVersion.V40))
            .IsEqualTo(Tree("for $i in $s return $i", XPathVersion.V31));

    [Test]
    [Arguments("for $i in (10, 20, 30) return $i", "integer:10, integer:20, integer:30")]
    [Arguments("for $i at $p in (10, 20, 30) return $p", "integer:1, integer:2, integer:3")]
    [Arguments("for $i at $p in 5 to 7 return $p", "integer:1, integer:2, integer:3")]
    [Arguments("for $i at $p in () return $p", "()")]
    [Arguments("for $i at $p in (10, 20) return $i + $p", "integer:11, integer:22")]
    [Arguments("for $i as xs:integer in (1, 2) return $i", "integer:1, integer:2")]
    [Arguments("for $i as xs:decimal in (1, 2) return $i", "integer:1, integer:2")]
    [Arguments("for $i as xs:integer at $p in (7, 8) return $i * $p", "integer:7, integer:16")]
    [Arguments(
        "for $i at $p in (1, 2), $j at $q in (5, 6) return $p * 10 + $q",
        "integer:11, integer:12, integer:21, integer:22"
    )]
    public async Task Evaluate_For_BindsThePositionPerItemFromOne(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("let $x as xs:integer := 1 return $x", "integer:1")]
    [Arguments("let $x as xs:integer* := (1, 2) return $x", "integer:1, integer:2")]
    [Arguments("let $x as xs:integer? := () return ($x, 1)", "integer:1")]
    [Arguments("let $x as xs:integer := 1, $y as xs:integer := $x + 1 return $y", "integer:2")]
    public async Task Evaluate_Let_AcceptsAMatchingValue(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("some $x as xs:integer in (1, 2) satisfies $x = 2", "boolean:True")]
    [Arguments("every $x as xs:integer in (1, 2) satisfies $x = 2", "boolean:False")]
    [Arguments("some $x as xs:integer in 1 satisfies $x", "boolean:True")]
    public async Task Evaluate_Quantified_AcceptsMatchingItems(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("for $i as xs:string in (1, 2) return $i")]
    [Arguments("for $i as xs:integer in (1, 'a') return $i")]
    [Arguments("for $i as xs:integer at $p in ('a') return $p")]
    [Arguments("let $x as xs:integer := 'a' return $x")]
    [Arguments("let $x as xs:integer := (1, 2) return $x")]
    [Arguments("let $x as xs:integer := () return $x")]
    [Arguments("let $x as xs:integer+ := () return $x")]
    [Arguments("some $x as xs:string in 1 satisfies $x")]
    [Arguments("every $x as xs:integer in ('a') satisfies 1")]
    public async Task Evaluate_AValueThatDoesNotMatchTheType_RaisesXPTY0004(string expression) =>
        await Assert.That(Code(expression)).IsEqualTo("XPTY0004");

    [Test]
    public async Task Evaluate_PositionVariable_IsNotVisibleInTheSource() =>
        await Assert.That(Code("for $i at $p in ($p, 1) return $i")).IsEqualTo("XPST0008");

    [Test]
    public async Task Evaluate_PositionVariable_ShadowedBindingIsRestored() =>
        await Assert
            .That(Run("let $p := 'outer' return (for $i at $p in (1, 2) return $p, $p)"))
            .IsEqualTo("integer:1, integer:2, string:outer");

    private static string Run(string expression)
    {
        using var context = new XPathEvaluationContext();
        return ArithmeticFixture.Describe(Compile(expression).Evaluate(context));
    }

    private static string Code(string expression)
    {
        try
        {
            _ = Run(expression);
            return string.Empty;
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
        catch (InvalidOperationException exception)
        {
            return exception.Message;
        }
    }

    private static CompiledExpression Compile(string expression)
    {
        if (!XPathParser.TryParse(expression.AsSpan(), XPathVersion.V40, out var syntax, out var diagnostic))
        {
            throw new InvalidOperationException(diagnostic.QName.LocalName);
        }

        var registry = Flow30Fixture.Registry();
        SequenceTypeLowerings.Register(registry);
        return ExpressionCompiler.TryCompile(syntax!, expression, Statics, registry, out var compiled, out diagnostic)
            ? compiled!
            : throw new InvalidOperationException(diagnostic.QName.LocalName);
    }
}
