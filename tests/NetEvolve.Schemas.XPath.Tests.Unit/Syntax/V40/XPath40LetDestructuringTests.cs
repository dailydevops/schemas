namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using System;
using System.Linq;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>
/// The destructuring bindings of the XPath 4.0 let expression: <c>let $($a, $b) := E</c> (sequence), <c>let $[$a, $b] := E</c> (array),
/// and <c>let ${$x, $y} := E</c> (map).
/// </summary>
public class XPath40LetDestructuringTests
{
    private static readonly XPathStaticContext Statics = XPathStaticContext
        .Default.ToBuilder()
        .WithVersion(XPathVersion.V40)
        .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
        .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
        .WithNamespace("array", "http://www.w3.org/2005/xpath-functions/array")
        .Build();

    [Test]
    [Arguments("let $($a, $b) := (1, 2) return $a")]
    [Arguments("let $($a as xs:integer, $b as xs:integer*) := (1, 2) return $a")]
    [Arguments("let $($a, $b) as xs:integer* := (1, 2) return $a")]
    [Arguments("let $[$a, $b] := [1, 2] return $a")]
    [Arguments("let $[$a as xs:integer, $b] as array(xs:integer) := [1, 2] return $a")]
    [Arguments("let ${$a, $b} := map { 'a': 1, 'b': 2 } return $a")]
    [Arguments("let ${$a as xs:integer, $b} as map(*) := map { 'a': 1, 'b': 2 } return $a")]
    [Arguments("let $x := 1, $($a, $b) := (2, 3), $[$c] := [4], ${$d} := map { 'd': 5 } return $x")]
    public async Task Parse_DestructuringBinding_IsALetExpression(string text) =>
        await Assert.That(Tree(text, XPathVersion.V40)).StartsWith("LetExpression(");

    [Test]
    [Arguments("let $($a, $b) := (1, 2) return $a")]
    [Arguments("let $($a as xs:integer, $b) := (1, 2) return $a")]
    [Arguments("let $[$a, $b] := [1, 2] return $a")]
    [Arguments("let ${$a, $b} := map { 'a': 1 } return $a")]
    [Arguments("let ${$a as xs:integer} := map { 'a': 1 } return $a")]
    public async Task Parse_DestructuringBinding_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("let $() := (1, 2) return 1")]
    [Arguments("let $[] := [1] return 1")]
    [Arguments("let ${} := map { } return 1")]
    [Arguments("let $($a, ) := (1, 2) return 1")]
    [Arguments("let $($a) := (1, 2)")]
    public async Task Parse_DestructuringBinding_WithoutVariablesOrReturn_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("let $($a, $b) := (1, 2) return $a", "integer:1")]
    [Arguments("let $($a, $b) := (1, 2) return $b", "integer:2")]
    [Arguments("let $($a, $b) := (1, 2, 3, 4) return $b", "integer:2, integer:3, integer:4")]
    [Arguments("let $($a) := (1, 2, 3) return $a", "integer:1, integer:2, integer:3")]
    [Arguments("let $($a, $b, $c) := (1, 2) return ($a, $b, count($c))", "integer:1, integer:2, integer:0")]
    [Arguments("let $($a, $b) := () return (count($a), count($b))", "integer:0, integer:0")]
    [Arguments("let $($_, $_, $x) := (1, 2, 3, 4) return $x", "integer:3, integer:4")]
    [Arguments("let $($a, $b) := (1, 2), $c := $a + $b return $c", "integer:3")]
    [Arguments("let $a := 10, $($b, $c) := ($a, $a + 1) return $c", "integer:11")]
    [Arguments("let $a := 'outer' return (let $($a, $b) := (1, 2) return $a, $a)", "integer:1, string:outer")]
    public async Task Evaluate_SequenceBinding_BindsTheItemsAndTheRest(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("let $($a as xs:integer, $b as xs:integer) := (1, 2) return $a + $b", "integer:3")]
    [Arguments("let $($a as xs:integer, $b as xs:integer*) := (1, 2, 3) return $b", "integer:2, integer:3")]
    [Arguments("let $($a, $b) as xs:integer* := (1, 2) return $b", "integer:2")]
    [Arguments("let $($a as xs:decimal, $b) := (1, 'x') return $a", "integer:1")]
    public async Task Evaluate_SequenceBinding_AcceptsMatchingTypes(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("let $($a as xs:string, $b) := (1, 2) return $a")]
    [Arguments("let $($a, $b as xs:integer) := (1) return $b")]
    [Arguments("let $($a as xs:integer, $b as xs:integer) := (1, 2, 3) return $b")]
    [Arguments("let $($a, $b) as xs:string* := (1, 2) return $a")]
    [Arguments("let $($a, $b) as xs:integer+ := () return $a")]
    public async Task Evaluate_SequenceBinding_WithATypeThatDoesNotFit_RaisesXPTY0004(string expression) =>
        await Assert.That(Code(expression)).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("let $[$a, $b] := [1, 2] return $a", "integer:1")]
    [Arguments("let $[$a, $b] := [1, 2] return $b", "integer:2")]
    [Arguments("let $[$a, $b] := [(1, 2), (3, 4)] return $b", "integer:3, integer:4")]
    [Arguments("let $[$a, $b] := [1, 2, 3] return $b", "integer:2")]
    [Arguments("let $[$a] := [()] return count($a)", "integer:0")]
    [Arguments("let $[$_, $_, $x] := [1, 2, 3] return $x", "integer:3")]
    [Arguments("let $[$a, $b] := array { 5, 6 } return $a + $b", "integer:11")]
    [Arguments("let $[$a as xs:integer, $b as xs:integer*] := [1, (2, 3)] return $b", "integer:2, integer:3")]
    [Arguments("let $[$a, $b] as array(xs:integer) := [1, 2] return $a + $b", "integer:3")]
    public async Task Evaluate_ArrayBinding_BindsTheMembers(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("let $[$a, $b] := [1] return $b", "FOAY0001")]
    [Arguments("let $[$a] := [] return $a", "FOAY0001")]
    [Arguments("let $[$a, $b] := (1, 2) return $a", "XPTY0004")]
    [Arguments("let $[$a] := 1 return $a", "XPTY0004")]
    [Arguments("let $[$a] := map { 'a': 1 } return $a", "XPTY0004")]
    [Arguments("let $[$a as xs:string] := [1] return $a", "XPTY0004")]
    [Arguments("let $[$a] as array(xs:string) := [1] return $a", "XPTY0004")]
    public async Task Evaluate_ArrayBinding_WithAValueThatDoesNotFit_RaisesTheError(string expression, string code) =>
        await Assert.That(Code(expression)).IsEqualTo(code);

    [Test]
    [Arguments("let ${$a, $b} := map { 'a': 1, 'b': 2 } return $a + $b", "integer:3")]
    [Arguments("let ${$a} := map { 'a': (1, 2) } return $a", "integer:1, integer:2")]
    [Arguments("let ${$a, $b} := map { 'a': 1, 'c': 3 } return count($b)", "integer:0")]
    [Arguments("let ${$a, $b} := map { } return (count($a), count($b))", "integer:0, integer:0")]
    [Arguments("let ${$a, $b} := map { 'a': 1, 'b': 2, 'c': 3 } return $b", "integer:2")]
    [Arguments(
        "let ${$a as xs:integer, $b as xs:integer*} := map { 'a': 1, 'b': (2, 3) } return $b",
        "integer:2, integer:3"
    )]
    [Arguments("let ${$a, $b} as map(xs:string, xs:integer) := map { 'a': 1, 'b': 2 } return $a + $b", "integer:3")]
    [Arguments("let ${$local:c} := map { 'c': 7 } return $local:c", "integer:7")]
    public async Task Evaluate_MapBinding_BindsTheEntriesByLocalName(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("let ${$a} := (1, 2) return $a")]
    [Arguments("let ${$a} := 1 return $a")]
    [Arguments("let ${$a} := [1] return $a")]
    [Arguments("let ${$a as xs:integer} := map { 'b': 1 } return $a")]
    [Arguments("let ${$a as xs:string} := map { 'a': 1 } return $a")]
    [Arguments("let ${$a} as map(xs:string, xs:string) := map { 'a': 1 } return $a")]
    public async Task Evaluate_MapBinding_WithAValueThatDoesNotFit_RaisesXPTY0004(string expression) =>
        await Assert.That(Code(expression)).IsEqualTo("XPTY0004");

    [Test]
    public async Task Evaluate_DestructuringBinding_IsNotVisibleInItsOwnSource() =>
        await Assert.That(Code("let $($a, $b) := ($a, 1) return $b")).IsEqualTo("XPST0008");

    [Test]
    public async Task Evaluate_DestructuringBinding_DoesNotLeakTheTemporaryVariable() =>
        await Assert
            .That(Run("let $x := 5 return (let $($a, $b) := (1, 2) return $a, let $[$c] := [3] return $c, $x)"))
            .IsEqualTo("integer:1, integer:3, integer:5");

    // The coerced value of a declared type has to be a single array or map, whatever the declared type allows.
    [Test]
    [Arguments("let $[$a] as array(*)? := () return $a")]
    [Arguments("let $[$a] as array(*)? := [1][false()] return 1")]
    [Arguments("let $[$a] as array(*)* := ([1], [2]) return 1")]
    [Arguments("let $[$a] as item() := map { 1: 2 } return $a")]
    [Arguments("let ${$a} as map(*)? := () return 1")]
    [Arguments("let ${$a} as map(*)* := (map { }, map { }) return 1")]
    [Arguments("let ${$a} as item() := [1] return 1")]
    public async Task Evaluate_DestructuringBinding_WithoutASingleContainer_RaisesXPTY0004(string expression) =>
        await Assert.That(Code(expression)).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("let $[$a] as array(*)? := [1] return $a", "integer:1")]
    [Arguments("let ${$a} as map(*)* := map { 'a': 2 } return $a", "integer:2")]
    public async Task Evaluate_DestructuringBinding_WithAWiderDeclaredType_AcceptsASingleContainer(
        string expression,
        string expected
    ) => await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("NaN")]
    [Arguments("allowing")]
    [Arguments("ancestor")]
    [Arguments("ancestor-or-self")]
    [Arguments("and")]
    [Arguments("as")]
    [Arguments("at")]
    [Arguments("div")]
    [Arguments("for")]
    [Arguments("function")]
    [Arguments("if")]
    [Arguments("let")]
    [Arguments("map")]
    [Arguments("return")]
    [Arguments("to")]
    [Arguments("union")]
    public async Task Evaluate_KeywordVariableName_IsAccepted(string name) =>
        await Assert.That(Run($"let ${name} := 1 return ${name}")).IsEqualTo("integer:1");

    // Variables named like keywords, one let clause each: more clauses than the parser allows nesting levels.
    [Test]
    public async Task Evaluate_ManyChainedLetClauses_DoNotExceedTheNestingDepth()
    {
        var clauses = string.Concat(Enumerable.Range(0, 150).Select(i => $"let $v{i} := {i} "));

        await Assert.That(Run(clauses + "return $v0 + $v149")).IsEqualTo("integer:149");
    }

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

        return ExpressionCompiler.TryCompile(
            syntax!,
            expression,
            Statics,
            XPathEngine.CreateRegistry(XPathEngine.AllSlots),
            out var compiled,
            out diagnostic
        )
            ? compiled!
            : throw new InvalidOperationException(diagnostic.QName.LocalName);
    }
}
