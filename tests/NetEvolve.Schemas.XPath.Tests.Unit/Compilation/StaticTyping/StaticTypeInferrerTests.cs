namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation.StaticTyping;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation.StaticTyping;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Static type inference for primary expressions and operators (Formal Semantics, section 4), table-driven.</summary>
public class StaticTypeInferrerTests
{
    private static readonly XPathStaticContext Context = XPathStaticContext
        .Default.ToBuilder()
        .WithVariable(Name("s"), "xs:string*")
        .WithVariable(Name("u"))
        .WithVariable(Name("d"), "xs:date")
        .WithVariable(Name("dur"), "xs:dayTimeDuration")
        .WithVariable(Name("n"), "node()*")
        .WithVariable(Name("a"), "element(a)*")
        .WithVariable(Name("b"), "element(b)*")
        .WithVariable(Name("bad"), "xs:nosuchtype")
        .WithStaticTyping()
        .Build();

    private static XPathQName Name(string local) => new(string.Empty, local);

    private static Expression Parse(string text) =>
        XPathParser.TryParse(text, XPathVersion.V31, 100, out var syntax, out _)
            ? syntax!
            : throw new InvalidOperationException(text);

    private static StaticTypeInferrer Inferrer() => new(StaticTypeEnvironment.Create(Context));

    private static string Infer(string text) => Inferrer().Infer(Parse(text)).ToString();

    [Test]
    [Arguments("1", "xs:integer")]
    [Arguments("1.5", "xs:decimal")]
    [Arguments("1e0", "xs:double")]
    [Arguments("'a'", "xs:string")]
    [Arguments("()", "empty-sequence()")]
    [Arguments(".", "item()")]
    [Arguments("(1)", "xs:integer")]
    [Arguments("(1, 'a')", "(xs:integer|xs:string)+")]
    [Arguments("$s", "xs:string*")]
    [Arguments("$u", "item()*")]
    [Arguments("$bad", "item()*")]
    [Arguments("$undeclared", "item()*")]
    public async Task Infer_PrimaryExpression_GivesTheDeclaredOrLiteralType(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("1 + 1", "xs:integer")]
    [Arguments("1 - 1.5", "xs:decimal")]
    [Arguments("1.5 * 2", "xs:decimal")]
    [Arguments("1 + 1e0", "xs:double")]
    [Arguments("1 div 2", "xs:decimal")]
    [Arguments("1 idiv 2", "xs:integer")]
    [Arguments("1 mod 2", "xs:integer")]
    [Arguments("1e0 idiv 2", "xs:integer")]
    [Arguments("() + 1", "empty-sequence()")]
    [Arguments("$a + 1", "xs:double?")]
    [Arguments("$u + 1", "xs:anyAtomicType?")]
    [Arguments("$n + 1", "xs:anyAtomicType?")]
    [Arguments("$d - $d", "xs:dayTimeDuration")]
    [Arguments("$d + $dur", "xs:date")]
    [Arguments("$dur * 2", "xs:dayTimeDuration")]
    [Arguments("$dur div $dur", "xs:decimal")]
    [Arguments("-1", "xs:integer")]
    [Arguments("+1.5", "xs:decimal")]
    [Arguments("-(1e0)", "xs:double")]
    [Arguments("-()", "empty-sequence()")]
    public async Task Infer_Arithmetic_FollowsTheOperatorTable(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("1 = 1", "xs:boolean")]
    [Arguments("1 = 1 or 2 = 2", "xs:boolean")]
    [Arguments("$u = 'a'", "xs:boolean")]
    [Arguments("$n = 'a'", "xs:boolean")]
    [Arguments("() = 1", "xs:boolean")]
    [Arguments("1 eq 1.5", "xs:boolean")]
    [Arguments("() eq 1", "empty-sequence()")]
    [Arguments("$u lt 1", "xs:boolean?")]
    [Arguments(". is .", "xs:boolean")]
    [Arguments("$n << $n", "xs:boolean?")]
    [Arguments("1 and 0", "xs:boolean")]
    [Arguments("1 to 3", "xs:integer*")]
    [Arguments("'a' || 'b'", "xs:string")]
    [Arguments("1 instance of xs:integer", "xs:boolean")]
    [Arguments("'1' castable as xs:integer", "xs:boolean")]
    [Arguments("'1' cast as xs:integer", "xs:integer")]
    [Arguments("'1' cast as xs:integer?", "xs:integer?")]
    [Arguments("$u treat as xs:string+", "xs:string+")]
    [Arguments("$u treat as element(a)", "element(a)")]
    public async Task Infer_ComparisonLogicalAndTypeExpressions_GiveTheFormalSemanticsType(
        string expression,
        string expected
    ) => await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("$a union $b", "(element(a)|element(b))*")]
    [Arguments("$a | $a", "element(a)*")]
    [Arguments("$n intersect $a", "element(a)*")]
    [Arguments("$a intersect $b", "empty-sequence()")]
    [Arguments("$a except $b", "element(a)*")]
    [Arguments("() union ()", "empty-sequence()")]
    public async Task Infer_SetOperators_GiveNodeSequenceTypes(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("'a' + 1")]
    [Arguments("1 - 'a'")]
    [Arguments("'a' * 2")]
    [Arguments("1 idiv 'a'")]
    [Arguments("$d + 1")]
    [Arguments("$d + $d")]
    [Arguments("-'a'")]
    [Arguments("+$d")]
    [Arguments("1 lt 'a'")]
    [Arguments("1 eq 'a'")]
    [Arguments("1 = 'a'")]
    [Arguments("'a' >= $d")]
    [Arguments("1 is 2")]
    [Arguments("1 << $n")]
    [Arguments("'a' to 3")]
    [Arguments("1 to 1.5")]
    [Arguments("1 union 2")]
    [Arguments("$a intersect 'a'")]
    public async Task Infer_OperandsThatCannotMatch_RaiseXpty0004AtTheNode(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var inferrer = Inferrer();
        var syntax = Parse(expression);

        var exception = Assert.Throws<XPathException>(() => inferrer.Infer(syntax));

        await Assert.That(exception!.Diagnostic.Code).IsEqualTo("XPTY0004");
        await Assert.That(exception.Diagnostic.Offset).IsEqualTo(0);
        await Assert.That(exception.Diagnostic.Length).IsEqualTo(expression.Length);
    }

    [Test]
    public async Task Infer_NestedFailure_ReportsThePositionOfTheInnerNode()
    {
        var inferrer = Inferrer();
        var syntax = Parse("1 + ('a' * 2)");

        var exception = Assert.Throws<XPathException>(() => inferrer.Infer(syntax));

        await Assert.That(exception!.Diagnostic.Offset).IsEqualTo(5);
        await Assert.That(exception.Diagnostic.Length).IsEqualTo(7);
    }

    [Test]
    public async Task Infer_RecordsTheTypeOfEveryVisitedNodeInASideTable()
    {
        var inferrer = Inferrer();
        var syntax = (ArithmeticExpression)Parse("1 + 1.5");

        _ = inferrer.Infer(syntax);

        await Assert.That(inferrer.TypeOf(syntax.Left)!.ToString()).IsEqualTo("xs:integer");
        await Assert.That(inferrer.TypeOf(syntax.Right)!.ToString()).IsEqualTo("xs:decimal");
        await Assert.That(inferrer.TypeOf(syntax)!.ToString()).IsEqualTo("xs:decimal");
    }

    [Test]
    [Arguments("for $x in 1 return 'a' + 1")]
    [Arguments("let $x := 1 return $x")]
    [Arguments("if (1) then 1 else 'a'")]
    public async Task Infer_ConstructsOutsideThisPackage_WidenAndAreAccepted(string expression) =>
        await Assert.That(Infer(expression)).IsEqualTo("item()*");

    [Test]
    public async Task Compile_WithTheOptionOn_RaisesXpty0004AtCompileTime()
    {
        var result = XPathExpression.TryCompile("1 + ('a' * 2)", Context);

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Diagnostic.Code).IsEqualTo("XPTY0004");
        await Assert.That(result.Diagnostic.Offset).IsEqualTo(5);
    }

    [Test]
    [Arguments("1 + 1")]
    [Arguments("$u + 1")]
    [Arguments("$s = 'a'")]
    public async Task Compile_WithTheOptionOn_AcceptsValidExpressions(string expression) =>
        await Assert.That(XPathExpression.TryCompile(expression, Context).Success).IsTrue();

    [Test]
    public async Task Compile_WithTheOptionOff_RunsNoTypingPass()
    {
        var off = Context.ToBuilder().WithStaticTyping(false).Build();

        var result = XPathExpression.TryCompile("$s + 'a'", off);

        await Assert.That(result.Success).IsTrue();
    }
}
