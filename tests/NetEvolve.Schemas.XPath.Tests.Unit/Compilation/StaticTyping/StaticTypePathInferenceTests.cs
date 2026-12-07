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

/// <summary>Static type inference for paths, axes, filters, conditionals, bindings, and lookups (Formal Semantics, section 4).</summary>
public class StaticTypePathInferenceTests
{
    private static readonly XPathStaticContext Context = XPathStaticContext
        .Default.ToBuilder()
        .WithVariable(Name("s"), "xs:string*")
        .WithVariable(Name("i"), "xs:integer")
        .WithVariable(Name("a"), "element(a)*")
        .WithVariable(Name("n"), "node()*")
        .WithVariable(Name("el"), "element()")
        .WithVariable(Name("emp"), "empty-sequence()")
        .WithVariable(Name("m"), "map(xs:string, xs:integer)")
        .WithVariable(Name("arr"), "array(xs:integer)")
        .WithVariable(Name("anymap"), "map(*)")
        .WithVariable(Name("fn"), "function(*)")
        .WithVariable(Name("u"))
        .WithStaticTyping()
        .Build();

    private const int WholeExpression = -1;

    // The inferrer runs on the grammar of XPath 3.1; the compile entry point of this engine accepts XPath 2.0 only.
    private static readonly XPathStaticContext Context31 = Context.ToBuilder().WithVersion(XPathVersion.V31).Build();

    private static XPathQName Name(string local) => new(string.Empty, local);

    private static Expression Parse(string text) =>
        XPathParser.TryParse(text, XPathVersion.V31, 100, out var syntax, out _)
            ? syntax!
            : throw new InvalidOperationException(text);

    private static StaticTypeInferrer Inferrer() => new(StaticTypeEnvironment.Create(Context31));

    private static string Infer(string text) => Inferrer().Infer(Parse(text)).ToString();

    [Test]
    [Arguments("a", "element(a)*")]
    [Arguments("*", "element(*)*")]
    [Arguments("child::a", "element(a)*")]
    [Arguments("descendant::a", "element(a)*")]
    [Arguments("descendant-or-self::a", "element(a)*")]
    [Arguments("following-sibling::a", "element(a)*")]
    [Arguments("following::a", "element(a)*")]
    [Arguments("preceding-sibling::a", "element(a)*")]
    [Arguments("preceding::a", "element(a)*")]
    [Arguments("*:a", "element(*)*")]
    [Arguments("text()", "text()*")]
    [Arguments("comment()", "comment()*")]
    [Arguments("node()", "node()*")]
    [Arguments("element(a)", "element(a)*")]
    [Arguments("@x", "attribute(x)?")]
    [Arguments("@*", "attribute(*)*")]
    [Arguments("attribute::node()", "attribute(*)*")]
    [Arguments("namespace::*", "namespace-node()*")]
    [Arguments("namespace::node()", "namespace-node()*")]
    [Arguments("self::node()", "node()")]
    [Arguments("self::a", "element(a)?")]
    [Arguments(".", "item()")]
    [Arguments("..", "(element(*)|document-node())?")]
    [Arguments("parent::a", "element(a)?")]
    [Arguments("ancestor::a", "element(a)*")]
    [Arguments("ancestor::node()", "(element(*)|document-node())*")]
    [Arguments("ancestor-or-self::node()", "node()*")]
    public async Task Infer_AxisStepWithNodeTest_GivesTheItemTypeOfTheAxis(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("/", "document-node()")]
    [Arguments("/a", "element(a)*")]
    [Arguments("/a/b", "element(b)*")]
    [Arguments("//a", "element(a)*")]
    [Arguments("//@x", "attribute(x)*")]
    [Arguments("a/b", "element(b)*")]
    [Arguments("a//b", "element(b)*")]
    [Arguments("a/@x", "attribute(x)*")]
    [Arguments("a/..", "(element(*)|document-node())*")]
    [Arguments("$a/b", "element(b)*")]
    [Arguments("$a/self::a", "element(a)*")]
    [Arguments("$a/self::node()", "element(a)*")]
    [Arguments("$a/@x", "attribute(x)*")]
    [Arguments("$el/@x", "attribute(x)?")]
    [Arguments("$el/a", "element(a)*")]
    [Arguments("$el/self::node()", "element(*)")]
    [Arguments("$el/..", "(element(*)|document-node())?")]
    [Arguments("$n/a", "element(a)*")]
    [Arguments("$u/a", "element(a)*")]
    [Arguments("$a/1", "xs:integer*")]
    [Arguments("$el/1", "xs:integer")]
    [Arguments("$a/b/c", "element(c)*")]
    public async Task Infer_Path_MultipliesTheOccurrencesOfTheSteps(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("1/a")]
    [Arguments("(1, 2)/a")]
    [Arguments("$s/a")]
    [Arguments("$m/a")]
    [Arguments("$i/a/b")]
    public async Task Infer_StepOverANonNodeOperand_RaisesXpty0019(string expression) =>
        await AssertError(expression, "XPTY0019", 0, WholeExpression);

    [Test]
    [Arguments("$i[a]", 3, 1)]
    [Arguments("$s[@x]", 3, 2)]
    [Arguments("$i[/a]", 3, 2)]
    [Arguments("$i[/]", 3, 1)]
    [Arguments("1 ! a", 4, 1)]
    public async Task Infer_AxisStepOrRootWithANonNodeContextItem_RaisesXpty0020(
        string expression,
        int offset,
        int length
    ) => await AssertError(expression, "XPTY0020", offset, length);

    [Test]
    [Arguments("()/a")]
    [Arguments("$emp/a")]
    [Arguments("a/()")]
    [Arguments("()[1]")]
    [Arguments("$emp[1]")]
    [Arguments("() ! 1")]
    [Arguments("1 ! ()")]
    [Arguments("for $x in () return 1")]
    [Arguments("for $x in $s return $emp")]
    [Arguments("let $x := () return $x")]
    [Arguments("if (1) then () else ()")]
    public async Task Infer_ExpressionOfTheEmptySequenceType_RaisesXpst0005(string expression) =>
        await AssertError(expression, "XPST0005", 0);

    [Test]
    public async Task Infer_TheEmptySequenceItself_IsAccepted() =>
        await Assert.That(Infer("()")).IsEqualTo("empty-sequence()");

    [Test]
    [Arguments("$s[1]", "xs:string?")]
    [Arguments("$s[$i]", "xs:string?")]
    [Arguments("$s[1.5]", "xs:string?")]
    [Arguments("$s[. = 'a']", "xs:string*")]
    [Arguments("$s[last()]", "xs:string?")]
    [Arguments("$s[. = 'a'][1]", "xs:string?")]
    [Arguments("$s[1][. = 'a']", "xs:string?")]
    [Arguments("$el[1]", "element(*)?")]
    [Arguments("$el[. is $el]", "element(*)?")]
    [Arguments("1[1]", "xs:integer?")]
    [Arguments("(1, 2, 3)[. > 1]", "xs:integer*")]
    [Arguments("$a[.]", "element(a)*")]
    [Arguments("$a[@x = 'a']", "element(a)*")]
    [Arguments("$a/b[1]", "element(b)*")]
    [Arguments("a[1]", "element(a)?")]
    [Arguments("a[@x][2]", "element(a)?")]
    [Arguments("@x[. = 'a']", "attribute(x)?")]
    [Arguments("$a[$el]", "element(a)*")]
    public async Task Infer_Predicates_TypeTheFilterByTheirKind(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("$s[. + 1]")]
    [Arguments("$s[1 + 'a']")]
    [Arguments("a[1 + 'a']")]
    [Arguments("$a/b[1 + 'a']")]
    public async Task Infer_PredicateThatCannotBeTyped_RaisesXpty0004(string expression) =>
        await AssertError(expression, "XPTY0004");

    [Test]
    [Arguments("($a/b, .)", "item()+")]
    [Arguments("($a[.], .)", "item()+")]
    public async Task Infer_ContextItem_IsRestoredAfterAStepOrPredicate(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("if (1) then 1 else 'a'", "(xs:integer|xs:string)")]
    [Arguments("if (1) then 1 else ()", "xs:integer?")]
    [Arguments("if (1) then () else 1", "xs:integer?")]
    [Arguments("if (1) then $s else 1", "(xs:string|xs:integer)*")]
    [Arguments("if ($s) then $a else $n", "node()*")]
    [Arguments("if (1) then 1 else 2", "xs:integer")]
    [Arguments("if ($a/b) then $a/b else $a", "(element(b)|element(a))*")]
    public async Task Infer_Conditional_IsTheUnionOfTheBranches(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("if (1) then 1 + 'a' else 1")]
    [Arguments("if (1) then 1 else 1 + 'a'")]
    [Arguments("if (1 + 'a') then 1 else 1")]
    public async Task Infer_ConditionalWithATypeError_RaisesXpty0004(string expression) =>
        await AssertError(expression, "XPTY0004");

    [Test]
    [Arguments("for $x in $s return $x", "xs:string*")]
    [Arguments("for $x in 1 return $x", "xs:integer")]
    [Arguments("for $x in (1, 2) return 'a'", "xs:string+")]
    [Arguments("for $x in $s return $x || 'a'", "xs:string*")]
    [Arguments("for $x in 1, $y in $s return $y", "xs:string*")]
    [Arguments("for $x in 1, $y in $x return $y", "xs:integer")]
    [Arguments("for $x in $s return for $x in 1 return $x", "xs:integer*")]
    [Arguments("for $s in 1 return $s", "xs:integer")]
    [Arguments("for $x in $a return $x/b", "element(b)*")]
    [Arguments("for $x in $s[1] return $x", "xs:string?")]
    [Arguments("(for $x in 1 return $x, $x)", "item()+")]
    [Arguments("for $p:x in 1 return 1", "xs:integer")]
    public async Task Infer_For_BindsTheItemTypeAndMultipliesTheOccurrences(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("for $x in $s return $x + 1")]
    [Arguments("for $x in 1 return $x + 'a'")]
    [Arguments("for $x in 1, $y in 'a' return $x + $y")]
    public async Task Infer_ForWithATypeError_RaisesXpty0004(string expression) =>
        await AssertError(expression, "XPTY0004");

    [Test]
    [Arguments("let $x := 1 return $x", "xs:integer")]
    [Arguments("let $x := $s return $x", "xs:string*")]
    [Arguments("let $x := 1, $y := $x + 1 return $y", "xs:integer")]
    [Arguments("let $x := 1 return let $x := 'a' return $x", "xs:string")]
    [Arguments("(let $x := 1 return $x, $x)", "item()+")]
    [Arguments("let $x := $a return $x/b", "element(b)*")]
    [Arguments("let $x := 1 return $s[$x]", "xs:string?")]
    public async Task Infer_Let_BindsTheTypeOfTheSource(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("let $x := 'a' return $x + 1")]
    [Arguments("let $x := 1 + 'a' return $x")]
    public async Task Infer_LetWithATypeError_RaisesXpty0004(string expression) =>
        await AssertError(expression, "XPTY0004");

    [Test]
    [Arguments("some $x in $s satisfies $x = 'a'", "xs:boolean")]
    [Arguments("every $x in $s satisfies $x = 'a'", "xs:boolean")]
    [Arguments("some $x in 1, $y in $x satisfies $y = 1", "xs:boolean")]
    [Arguments("some $x in () satisfies $x", "xs:boolean")]
    [Arguments("some $x in () satisfies $x/a", "xs:boolean")]
    public async Task Infer_Quantified_IsBoolean(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("some $x in 1 satisfies $x + 'a'")]
    [Arguments("every $x in $s satisfies $x * 2")]
    public async Task Infer_QuantifiedWithATypeError_RaisesXpty0004(string expression) =>
        await AssertError(expression, "XPTY0004");

    [Test]
    [Arguments("function($x as xs:integer) as xs:string { 'a' }", "function(xs:integer) as xs:string")]
    [Arguments("function($x as xs:integer) { $x + 1 }", "function(xs:integer) as xs:integer")]
    [Arguments("function($x) { $x }", "function(item()*) as item()*")]
    [Arguments("function($x as xs:integer, $y as xs:string*) { $y }", "function(xs:integer, xs:string*) as xs:string*")]
    [Arguments("function() { 1 }", "function() as xs:integer")]
    [Arguments("function($i as xs:string) { $i }", "function(xs:string) as xs:string")]
    public async Task Infer_InlineFunction_BindsTheParametersAndGivesAFunctionType(
        string expression,
        string expected
    ) => await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("function($x as xs:string) { $x + 1 }")]
    [Arguments("function($x as xs:integer) { $x + 'a' }")]
    public async Task Infer_InlineFunctionWithATypeErrorInTheBody_RaisesXpty0004(string expression) =>
        await AssertError(expression, "XPTY0004");

    [Test]
    [Arguments("$s ! (. || 'x')", "xs:string*")]
    [Arguments("1 ! (. + 1)", "xs:integer")]
    [Arguments("$s ! 1", "xs:integer*")]
    [Arguments("$el ! @x", "attribute(x)?")]
    [Arguments("$a ! b", "element(b)*")]
    [Arguments("$a ! (@x, @y)", "(attribute(x)|attribute(y))*")]
    [Arguments("$s[1] ! 1", "xs:integer?")]
    public async Task Infer_SimpleMap_UsesTheItemTypeOfTheLeftOperandAsTheContextItem(
        string expression,
        string expected
    ) => await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    public async Task Infer_SimpleMapOverStrings_ChecksTheBodyAgainstTheContextItem() =>
        await AssertError("$s ! (. + 1)", "XPTY0004");

    [Test]
    [Arguments("$m?a", "xs:integer?")]
    [Arguments("$m?*", "xs:integer*")]
    [Arguments("$m?('a', 'b')", "xs:integer*")]
    [Arguments("$arr?1", "xs:integer?")]
    [Arguments("$arr?*", "xs:integer*")]
    [Arguments("$anymap?a", "item()*")]
    [Arguments("$fn?a", "item()*")]
    [Arguments("$u?a", "item()*")]
    [Arguments("?a", "item()*")]
    [Arguments("$m ! ?a", "xs:integer?")]
    [Arguments("()?a", "empty-sequence()")]
    public async Task Infer_Lookup_UsesTheValueTypeOfTheMapOrArray(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("$i?a")]
    [Arguments("$s?a")]
    [Arguments("$el?a")]
    [Arguments("$m?(1 + 'a')")]
    [Arguments("(1, 2)?*")]
    public async Task Infer_LookupOnANonMapOperandOrWithATypeErrorInTheKey_RaisesXpty0004(string expression) =>
        await AssertError(expression, "XPTY0004");

    [Test]
    public async Task TypeOf_StepsAndPredicates_AreRecordedInTheSideTable()
    {
        var inferrer = Inferrer();
        var syntax = (PathExpression)Parse("a/b[1]");

        _ = inferrer.Infer(syntax);

        await Assert.That(inferrer.TypeOf(syntax.Steps[0])!.ToString()).IsEqualTo("element(a)*");
        await Assert.That(inferrer.TypeOf(syntax.Steps[1])!.ToString()).IsEqualTo("element(b)?");
        await Assert.That(inferrer.TypeOf(syntax)!.ToString()).IsEqualTo("element(b)*");
    }

    [Test]
    [Arguments("a/b[1]")]
    [Arguments("$a/@x")]
    [Arguments("for $x in 1 return $x + 1")]
    [Arguments("for $x in $s return ()")]
    [Arguments("for $x in $s return (())")]
    [Arguments("some $x in $s satisfies $x = 'a'")]
    [Arguments("if ($i) then 1 else 'a'")]
    [Arguments("/a//b[@c = 'd']/text()")]
    public async Task Compile_WithTheOptionOn_AcceptsValidPaths(string expression) =>
        await Assert.That(XPathExpression.TryCompile(expression, Context).Success).IsTrue();

    [Test]
    [Arguments("$a/self::b")]
    [Arguments("$a/self::text()")]
    [Arguments("$a/@x/self::*")]
    [Arguments("$a/@x/descendant-or-self::*")]
    [Arguments("$a/text()/descendant-or-self::a")]
    [Arguments("/attribute::*")]
    [Arguments("/parent::*")]
    [Arguments("/..")]
    [Arguments("$a/parent::text()")]
    public async Task Infer_AxisStepThatCannotReachAnyNode_RaisesXpst0005(string expression) =>
        await AssertError(expression, "XPST0005");

    [Test]
    [Arguments("$a/self::a", "element(a)*")]
    [Arguments("$n/self::a", "element(a)*")]
    [Arguments("$a/@x/self::node()", "attribute(x)*")]
    [Arguments("$a/@x/descendant-or-self::node()", "node()*")]
    [Arguments("$a/attribute::*", "attribute(*)*")]
    [Arguments("$a/..", "(element(*)|document-node())*")]
    public async Task Infer_AxisStepThatCanReachANode_IsAccepted(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("$s/a", "XPTY0019")]
    [Arguments("$i[a]", "XPTY0020")]
    [Arguments("()/a", "XPST0005")]
    [Arguments("for $x in $s return $emp", "XPST0005")]
    [Arguments("for $x in $s return $x + 1", "XPTY0004")]
    [Arguments("($i to 10)/count()", "XPST0017")]
    public async Task Compile_WithTheOptionOn_RaisesTheStaticTypeErrorAtCompileTime(string expression, string code)
    {
        var result = XPathExpression.TryCompile(expression, Context);

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Diagnostic.Code).IsEqualTo(code);
    }

    [Test]
    [Arguments("$s/a")]
    [Arguments("$i[a]")]
    [Arguments("for $x in $s return $x + 1")]
    public async Task Compile_WithTheOptionOff_RunsNoTypingPass(string expression)
    {
        var off = Context.ToBuilder().WithStaticTyping(false).Build();

        await Assert.That(XPathExpression.TryCompile(expression, off).Success).IsTrue();
    }

    private static async Task AssertError(string expression, string code, int? offset = null, int? length = null)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var inferrer = Inferrer();
        var syntax = Parse(expression);

        var exception = Assert.Throws<XPathException>(() => inferrer.Infer(syntax));

        await Assert.That(exception!.Diagnostic.Code).IsEqualTo(code);
        if (offset is { } expectedOffset)
        {
            await Assert.That(exception.Diagnostic.Offset).IsEqualTo(expectedOffset);
        }

        if (length is { } expectedLength)
        {
            await Assert
                .That(exception.Diagnostic.Length)
                .IsEqualTo(expectedLength == WholeExpression ? expression.Length : expectedLength);
        }
    }
}
