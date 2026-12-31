namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation.StaticTyping;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation.StaticTyping;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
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
        .WithVariable(Name("t"), "xs:time")
        .WithVariable(Name("dt"), "xs:dateTime")
        .WithVariable(Name("ym"), "xs:yearMonthDuration")
        .WithVariable(Name("dd"), "xs:duration")
        .WithVariable(Name("f"), "xs:float")
        .WithVariable(Name("url"), "xs:anyURI")
        .WithVariable(Name("txt"), "text()")
        .WithVariable(Name("com"), "comment()")
        .WithVariable(Name("arr"), "array(xs:integer)")
        .WithVariable(Name("fn"), "function(*)")
        .WithVariable(Name("el"), "element()")
        .WithVariable(Name("emp"), "empty-sequence()")
        .WithStaticTyping()
        .Build();

    // The declared types of array and function variables need the XPath 3.1 grammar.
    private static readonly XPathStaticContext Context31 = Context.ToBuilder().WithVersion(XPathVersion.V31).Build();

    private static XPathQName Name(string local) => new(string.Empty, local);

    private static Expression Parse(string text) =>
        XPathParser.TryParse(text, XPathVersion.V31, 100, out var syntax, out _)
            ? syntax!
            : throw new InvalidOperationException(text);

    private static StaticTypeInferrer Inferrer() => new(StaticTypeEnvironment.Create(Context31));

    private static string Infer(string text) => Inferrer().Infer(Parse(text)).ToString();

    // XPath 4.0: an entry without a colon merges maps, so nothing is known of the keys and values of the result.
    [Test]
    [Arguments("map { 'a': 1 }")]
    [Arguments("map { 'a': 1, map { 'b': 2 } }")]
    [Arguments("map { map { 'b': 2 } }")]
    [Arguments("map { $m, 'a': 1 }")]
    public async Task Infer_MapConstructor_WithAnEntryThatMergesMaps_IsAMap(string expression)
    {
        var environment = Context.ToBuilder().WithVersion(XPathVersion.V40).WithVariable(Name("m"), "map(*)").Build();
        _ = XPathParser.TryParse(expression, XPathVersion.V40, 100, out var syntax, out _);

        var type = new StaticTypeInferrer(StaticTypeEnvironment.Create(environment)).Infer(syntax!).ToString();

        await Assert.That(type).StartsWith("map(");
    }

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
    [Arguments("$dt + $dur", "xs:dateTime")]
    [Arguments("$dur + $dt", "xs:dateTime")]
    [Arguments("$d + $ym", "xs:date")]
    [Arguments("$t + $dur", "xs:time")]
    [Arguments("$dt - $dur", "xs:dateTime")]
    [Arguments("$dt - $dt", "xs:dayTimeDuration")]
    [Arguments("$ym + $ym", "xs:yearMonthDuration")]
    [Arguments("$ym - $ym", "xs:yearMonthDuration")]
    [Arguments("$ym * 2", "xs:yearMonthDuration")]
    [Arguments("2 * $ym", "xs:yearMonthDuration")]
    [Arguments("$ym div 2", "xs:yearMonthDuration")]
    [Arguments("$ym div $ym", "xs:decimal")]
    [Arguments("$dd + $dd", "xs:anyAtomicType")]
    [Arguments("1 + $f", "xs:float")]
    [Arguments("$f div 1", "xs:float")]
    [Arguments("$emp + 1", "empty-sequence()")]
    [Arguments("1 + $emp", "empty-sequence()")]
    [Arguments("-$f", "xs:float")]
    [Arguments("-$dd", "xs:anyAtomicType")]
    [Arguments("-$u", "xs:anyAtomicType?")]
    public async Task Infer_TemporalAndNumericOperands_FollowTheOperatorTable(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("$txt + 1", "xs:double")]
    [Arguments("$el * 2", "xs:double")]
    [Arguments("$arr + 1", "xs:anyAtomicType?")]
    [Arguments("$fn + 1", "xs:anyAtomicType")]
    [Arguments("$com || 'a'", "xs:string")]
    public async Task Infer_AtomizedOperands_UseTheTypeOfTheAtomizedItems(string expression, string expected)
    {
        var type = Infer(expression);

        await Assert.That(type).IsEqualTo(expected);
    }

    [Test]
    [Arguments("$com = 'a'", "xs:boolean")]
    [Arguments("$txt eq 'a'", "xs:boolean")]
    [Arguments("$url eq 'a'", "xs:boolean")]
    [Arguments("$f = 1", "xs:boolean")]
    [Arguments("$u = $d", "xs:boolean")]
    [Arguments("$arr = 1", "xs:boolean")]
    [Arguments("$ym eq $ym", "xs:boolean")]
    public async Task Infer_ComparableOperands_AreAccepted(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("$com + 1")]
    [Arguments("$d + $t")]
    [Arguments("$t + $ym")]
    [Arguments("$ym + $dur")]
    [Arguments("$dur * $dur")]
    [Arguments("$ym div $dur")]
    [Arguments("$d * 2")]
    [Arguments("$dt - $d")]
    [Arguments("1 - $d")]
    [Arguments("$url eq 1")]
    [Arguments("$d = $dt")]
    [Arguments("1 to $d")]
    [Arguments("$d to 1")]
    [Arguments("1 union $a")]
    [Arguments("$a except 1")]
    public async Task Infer_IncompatibleTypedOperands_RaiseXpty0004(string expression)
    {
        var inferrer = Inferrer();
        var syntax = Parse(expression);

        var exception = Assert.Throws<XPathException>(() => inferrer.Infer(syntax));

        await Assert.That(exception!.Diagnostic.Code).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("$u to 3", "xs:integer*")]
    [Arguments("$txt to 3", "xs:integer*")]
    [Arguments("() to 3", "empty-sequence()")]
    [Arguments("3 to ()", "empty-sequence()")]
    public async Task Infer_Range_AcceptsUntypedAndEmptyOperands(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("$a is $b", "xs:boolean?")]
    [Arguments("$n is .", "xs:boolean?")]
    [Arguments("() is .", "empty-sequence()")]
    [Arguments("() << $n", "empty-sequence()")]
    [Arguments("$n >> $n", "xs:boolean?")]
    public async Task Infer_NodeComparison_AcceptsNodeAndEmptyOperands(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("$a union ()", "element(a)*")]
    [Arguments("$n union .", "node()+")]
    [Arguments("$a intersect $a", "element(a)*")]
    [Arguments("$el intersect $el", "element(*)?")]
    [Arguments("$a except ()", "element(a)*")]
    [Arguments("() except $a", "empty-sequence()")]
    public async Task Infer_SetOperatorsWithEmptyOrItemOperands_ReadItemAsNode(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    public async Task Infer_SequenceOfDeclaredTypes_ConcatenatesTheOccurrences() =>
        await Assert.That(Infer("(1, $s, ())")).IsEqualTo("(xs:integer|xs:string)+");

    [Test]
    public async Task TypeOf_NodeThatWasNotVisited_IsNull() =>
        await Assert.That(Inferrer().TypeOf(Parse("1"))).IsNull();

    [Test]
    public void Constructor_NullEnvironment_Throws() =>
        Assert.Throws<ArgumentNullException>(() => _ = new StaticTypeInferrer(null!));

    [Test]
    public void Infer_NullExpression_Throws() => Assert.Throws<ArgumentNullException>(() => Inferrer().Infer(null!));

    [Test]
    public async Task Infer_NestingBeyondTheRecursionLimit_Throws()
    {
        var limits = XPathLimits.Default.WithMaxRecursionDepth(2);
        var inferrer = new StaticTypeInferrer(StaticTypeEnvironment.Create(Context31), limits);

        var exception = Assert.Throws<XPathException>(() => inferrer.Infer(Parse("((((1))))")));

        await Assert.That(exception).IsNotNull();
    }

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
