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

/// <summary>Static type inference for function calls, maps, arrays, lookups, arrows, and function items (design #2334, work package 7).</summary>
public class StaticTypeFunctionInferenceTests
{
    private static readonly XPathStaticContext Context = XPathStaticContext
        .Default.ToBuilder()
        .WithVersion(XPathVersion.V31)
        .WithVariable(Name("s"), "xs:string*")
        .WithVariable(Name("u"))
        .WithVariable(Name("d"), "xs:date")
        .WithVariable(Name("url"), "xs:anyURI")
        .WithVariable(Name("n"), "node()*")
        .WithVariable(Name("arr"), "array(xs:integer)")
        .WithVariable(Name("mm"), "map(xs:string, xs:integer)")
        .WithVariable(Name("fn"), "function(*)")
        .WithVariable(Name("sf"), "function(xs:integer) as xs:string")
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
    [Arguments("count($s)", "xs:integer")]
    [Arguments("fn:count($s)", "xs:integer")]
    [Arguments("string-length('a')", "xs:integer")]
    [Arguments("string-length($u)", "xs:integer")]
    [Arguments("string-length($n)", "xs:integer")]
    [Arguments("string-length($url)", "xs:integer")]
    [Arguments("string-length(())", "xs:integer")]
    [Arguments("string-length(.)", "xs:integer")]
    [Arguments("true()", "xs:boolean")]
    [Arguments("contains('a', 'b')", "xs:boolean")]
    [Arguments("concat('a', 1)", "xs:string")]
    [Arguments("no-such-function(1)", "item()*")]
    [Arguments("no-such-prefix:f(1)", "item()*")]
    [Arguments("count(no-such-function(1))", "xs:integer")]
    public async Task Infer_FunctionCall_GivesTheDeclaredResultType(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("string-length(?)", "function(xs:string?) as xs:integer")]
    [Arguments("contains(?, 'a')", "function(xs:string?) as xs:boolean")]
    [Arguments("count#1", "function(item()*) as xs:integer")]
    [Arguments("nosuch#1", "function(*)")]
    [Arguments("count#5", "function(*)")]
    [Arguments("function($a as xs:integer, $b) as xs:string { 'x' }", "function(xs:integer, item()*) as xs:string")]
    [Arguments("function($a as xs:integer) { 1 }", "function(xs:integer) as xs:integer")]
    [Arguments("function() as empty-sequence() { () }", "function() as empty-sequence()")]
    public async Task Infer_FunctionItems_GetFunctionTypes(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("string-length(1)", 14, 1)]
    [Arguments("string-length($d)", 14, 2)]
    [Arguments("contains('a', 1)", 14, 1)]
    [Arguments("abs('a')", 4, 3)]
    [Arguments("index-of((1), ())", 14, 2)]
    [Arguments("node-name(1)", 10, 1)]
    [Arguments("1 + string-length(true())", 18, 6)]
    [Arguments("function-arity(if (true()) then dateTime#2 else 1)", 15, 34)]
    [Arguments("function-arity(if (true()) then $sf else 'a')", 15, 29)]
    [Arguments("filter((1, 2), function($x) as xs:string { 'a' })", 15, 33)]
    [Arguments("filter((1, 2), function($x) as empty-sequence() { () })", 15, 39)]
    [Arguments("filter((1, 2), function($x) as xs:boolean* { () })", 15, 34)]
    public async Task Infer_ArgumentThatCannotConvert_RaisesXpty0004AtTheArgument(
        string expression,
        int offset,
        int length
    )
    {
        ArgumentNullException.ThrowIfNull(expression);
        var inferrer = Inferrer();
        var syntax = Parse(expression);

        var exception = Assert.Throws<XPathException>(() => inferrer.Infer(syntax));

        await Assert.That(exception!.Diagnostic.Code).IsEqualTo("XPTY0004");
        await Assert.That(exception.Diagnostic.Offset).IsEqualTo(offset);
        await Assert.That(exception.Diagnostic.Length).IsEqualTo(length);
    }

    [Test]
    [Arguments("function-arity(if (true()) then count#1 else $fn)")]
    [Arguments("filter((1, 2), function($x) { true() })")]
    [Arguments("filter((1, 2), function($x) as xs:boolean { true() })")]
    [Arguments("string-length(if (true()) then 'a' else ())")]
    [Arguments("for-each((1, 2), function($x) as empty-sequence() { () })")]
    [Arguments("for-each((1, 2), function($x) as xs:string? { () })")]
    [Arguments("function-arity(map{})")]
    [Arguments("function-arity([1])")]
    [Arguments("function-arity(count#1)")]
    public void Infer_ArgumentWhoseEveryAlternativeRelatesToTheParameter_IsAccepted(string expression) =>
        Inferrer().Infer(Parse(expression));

    [Test]
    [Arguments("map{'a': 1}", "map(xs:string, xs:integer)")]
    [Arguments("map{'a': 1, 'b': 'x'}", "map(xs:string, (xs:integer|xs:string))")]
    [Arguments("map{1: 1, 'a': 1}", "map(xs:anyAtomicType, xs:integer)")]
    [Arguments("map{'a': (1, 2)}", "map(xs:string, xs:integer+)")]
    [Arguments("map{'a': ()}", "map(xs:string, empty-sequence())")]
    [Arguments("map{}", "map(*)")]
    [Arguments("map{$n: 1}", "map(xs:anyAtomicType, xs:integer)")]
    [Arguments("[1, 'a']", "array((xs:integer|xs:string))")]
    [Arguments("[(1, 2)]", "array(xs:integer+)")]
    [Arguments("[1, ()]", "array(xs:integer?)")]
    [Arguments("[]", "array(*)")]
    [Arguments("array{1 to 3}", "array(xs:integer)")]
    [Arguments("array{()}", "array(*)")]
    [Arguments("array{}", "array(*)")]
    public async Task Infer_MapAndArrayConstructors_GiveMapAndArrayTypes(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("map{(): 1}", 4)]
    public async Task Infer_MapKeyThatIsEmpty_RaisesXpty0004AtTheKey(string expression, int offset)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var inferrer = Inferrer();
        var syntax = Parse(expression);

        var exception = Assert.Throws<XPathException>(() => inferrer.Infer(syntax));

        await Assert.That(exception!.Diagnostic.Code).IsEqualTo("XPTY0004");
        await Assert.That(exception.Diagnostic.Offset).IsEqualTo(offset);
        await Assert.That(exception.Diagnostic.Length).IsGreaterThan(0);
    }

    [Test]
    [Arguments("$mm?a", "xs:integer?")]
    [Arguments("$mm?*", "xs:integer*")]
    [Arguments("$mm?('a', 'b')", "xs:integer*")]
    [Arguments("$arr?1", "xs:integer?")]
    [Arguments("$arr?*", "xs:integer*")]
    [Arguments("$arr?(1)", "xs:integer*")]
    [Arguments("$fn?x", "item()*")]
    [Arguments("$u?a", "item()*")]
    [Arguments("$mm?1", "xs:integer?")]
    [Arguments("?a", "item()*")]
    [Arguments("()?a", "empty-sequence()")]
    [Arguments("map{'a': 1}?a", "xs:integer?")]
    [Arguments("[1, 'a']?1", "(xs:integer|xs:string)?")]
    [Arguments("(map{'a': 1}, [2])?*", "xs:integer*")]
    public async Task Infer_Lookup_GivesTheValueOrMemberType(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("1?a")]
    [Arguments("$s?a")]
    [Arguments("$arr?a")]
    [Arguments("$arr?('a')")]
    public async Task Infer_LookupOnAnOperandThatCannotBeAMapOrArray_RaisesXpty0004(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var inferrer = Inferrer();
        var syntax = Parse(expression);

        var exception = Assert.Throws<XPathException>(() => inferrer.Infer(syntax));

        await Assert.That(exception!.Diagnostic.Code).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("'a' => string-length()", "xs:integer")]
    [Arguments("'a' => concat('b')", "xs:string")]
    [Arguments("'a' => no-such-function()", "item()*")]
    [Arguments("1 => $sf()", "xs:string")]
    [Arguments("1 => $fn()", "item()*")]
    [Arguments("1 => ($sf)()", "xs:string")]
    [Arguments("$sf(1)", "xs:string")]
    [Arguments("$fn(1)", "item()*")]
    [Arguments("$fn(?)", "function(*)")]
    [Arguments("$u(1)", "item()*")]
    [Arguments("$arr(1)", "xs:integer")]
    [Arguments("$mm('a')", "xs:integer?")]
    [Arguments("(count#1)($s)", "xs:integer")]
    [Arguments("(function($a) as xs:string { 'x' })(1)", "xs:string")]
    [Arguments("$u(1) => count()", "xs:integer")]
    public async Task Infer_ArrowAndDynamicCall_GiveTheResultOfTheFunction(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("1 => string-length()", 0, 1)]
    [Arguments("$sf('a')", 4, 3)]
    public async Task Infer_ArrowAndDynamicCallThatCannotSucceed_RaiseXpty0004(
        string expression,
        int offset,
        int length
    )
    {
        ArgumentNullException.ThrowIfNull(expression);
        var inferrer = Inferrer();
        var syntax = Parse(expression);

        var exception = Assert.Throws<XPathException>(() => inferrer.Infer(syntax));

        await Assert.That(exception!.Diagnostic.Code).IsEqualTo("XPTY0004");
        await Assert.That(exception.Diagnostic.Offset).IsEqualTo(offset);
        await Assert.That(exception.Diagnostic.Length).IsEqualTo(length);
    }

    [Test]
    [Arguments("1 => $sf(2)")]
    [Arguments("$sf()")]
    [Arguments("$sf(1, 2)")]
    [Arguments("$arr(1, 2)")]
    [Arguments("$mm()")]
    [Arguments("(1)(2)")]
    [Arguments("'a'(2)")]
    [Arguments("()(2)")]
    [Arguments("$d(2)")]
    [Arguments("1 => $d()")]
    public async Task Infer_CallOfSomethingThatIsNoFunctionOfThatArity_RaisesXpty0004AtTheCall(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var inferrer = Inferrer();
        var syntax = Parse(expression);

        var exception = Assert.Throws<XPathException>(() => inferrer.Infer(syntax));

        await Assert.That(exception!.Diagnostic.Code).IsEqualTo("XPTY0004");
        await Assert.That(exception.Diagnostic.Offset).IsEqualTo(syntax.Location.Offset);
    }

    [Test]
    public async Task Infer_RecordsTheTypesOfTheCallAndItsArguments()
    {
        var inferrer = Inferrer();
        var syntax = (FunctionCall)Parse("string-length('a')");

        _ = inferrer.Infer(syntax);

        await Assert.That(inferrer.TypeOf(syntax.Arguments[0])!.ToString()).IsEqualTo("xs:string");
        await Assert.That(inferrer.TypeOf(syntax)!.ToString()).IsEqualTo("xs:integer");
    }

    [Test]
    public async Task Infer_ArgumentPlaceholder_IsSkippedAndTheOtherArgumentsAreChecked()
    {
        var inferrer = Inferrer();
        var syntax = Parse("contains(?, 1)");

        var exception = Assert.Throws<XPathException>(() => inferrer.Infer(syntax));

        await Assert.That(exception!.Diagnostic.Code).IsEqualTo("XPTY0004");
        await Assert.That(exception.Diagnostic.Offset).IsEqualTo(12);
    }

    [Test]
    public async Task Compile_FunctionArgumentThatCannotConvert_FailsOnlyWithTheOptionOn()
    {
        var off = XPathStaticContext.Default.ToBuilder().Build();
        var on = XPathStaticContext.Default.ToBuilder().WithStaticTyping().Build();

        var accepted = XPathExpression.TryCompile("string-length(1)", off);
        var rejected = XPathExpression.TryCompile("string-length(1)", on);

        await Assert.That(accepted.Expression).IsNotNull();
        await Assert.That(rejected.Expression).IsNull();
        await Assert.That(rejected.Diagnostic.Code).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Compile_ValidFunctionCalls_StillCompileWithTheOptionOn()
    {
        var on = XPathStaticContext.Default.ToBuilder().WithStaticTyping().Build();

        var result = XPathExpression.TryCompile("string-length('a') + count((1, 2))", on);

        await Assert.That(result.Expression).IsNotNull();
    }

    [Test]
    public async Task Compile_WithAStaticBaseUri_KeepsTheDeclaredResultTypeOfParseXmlFragment()
    {
        var context = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V30)
            .WithBaseUri(new Uri("http://example.com/base/"))
            .WithStaticTyping()
            .Build();

        var result = XPathExpression.TryCompile("parse-xml-fragment('<a/>')/..", context, XPathEngine.AllSlots);

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Diagnostic.Code).IsEqualTo("XPST0005");
    }
}
