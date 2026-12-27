namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Paths;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

/// <summary>
/// Axes, selectors, and the path operator over JNodes (XPath 4.0; qt4cg/qtspecs commit f0c99407, 2026-12-15), on synthetic maps and
/// arrays. The assertions read the nodes through <c>jkey()</c> and <c>jvalue()</c>.
/// </summary>
public class JNodePathTests
{
    private const string FnNamespace = "http://www.w3.org/2005/xpath-functions";

    // A map with a nested map, a nested array, and a value of two items.
    private const string M = "map { 'a': 1, 'b': map { 'c': 2, 'd': [ 10, 20 ] }, 'e': (3, 4) }";

    private static (CompiledExpression? Compiled, XPathDiagnostic Diagnostic) Compile(
        string query,
        XPathVersion version,
        string? defaultElementNamespace = null,
        bool staticTyping = false
    )
    {
        if (!XPathParser.TryParse(query.AsSpan(), version, out var syntax, out var diagnostic))
        {
            return (null, diagnostic);
        }

        var builder = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithStaticTyping(staticTyping)
            .WithNamespace("fn", FnNamespace)
            .WithNamespace("map", "http://www.w3.org/2005/xpath-functions/map")
            .WithNamespace("array", "http://www.w3.org/2005/xpath-functions/array")
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithNamespace("p", "urn:p");
        if (defaultElementNamespace is not null)
        {
            builder = builder.WithDefaultElementNamespace(defaultElementNamespace);
        }

        _ = ExpressionCompiler.TryCompile(
            syntax!,
            query,
            builder.Build(),
            XPathEngine.CreateRegistry(XPathEngine.AllSlots),
            out var compiled,
            out diagnostic
        );
        return (compiled, diagnostic);
    }

    private static string Run(string query, string? defaultElementNamespace = null)
    {
        var (compiled, diagnostic) = Compile(query, XPathVersion.V40, defaultElementNamespace);
        if (compiled is null)
        {
            throw new InvalidOperationException($"'{query}' does not compile: {diagnostic.Code}");
        }

        using var context = new XPathEvaluationContext();
        return Delta3Harness.Show(compiled.Evaluate(context));
    }

    private static string Code(string query, XPathVersion version = XPathVersion.V40)
    {
        var (compiled, diagnostic) = Compile(query, version);
        if (compiled is null)
        {
            return diagnostic.QName.LocalName;
        }

        using var context = new XPathEvaluationContext();
        try
        {
            _ = compiled.Evaluate(context);
            return string.Empty;
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }

    [Test]
    // The child axis: one node for each entry of a map in map order, each member of an array, each item of a sequence.
    [Arguments("jtree(" + M + ")/* ! jkey()", "a|b|e")]
    [Arguments("jtree(" + M + ")/child::b/* ! jkey()", "c|d")]
    [Arguments(M + "/b/d/* ! jvalue()", "10|20")]
    [Arguments(M + "/e/* ! jvalue()", "3|4")]
    [Arguments(M + "/e/* ! jkey()", "1|2")]
    // A leaf has no children.
    [Arguments("count(" + M + "/a/*)", "0")]
    // node() matches every JNode, a name test only the key of that name.
    [Arguments(M + "/node() ! jkey()", "a|b|e")]
    [Arguments(M + "/child::a ! jvalue()", "1")]
    [Arguments("count(" + M + "/zzz)", "0")]
    // The context item that is a map or an array needs no jtree when it is the left operand.
    [Arguments("[ 5, 6, 7 ]/* ! jvalue()", "5|6|7")]
    // Positions count in the order of the axis.
    [Arguments(M + "/*[2] ! jkey()", "b")]
    [Arguments(M + "/*[last()] ! jkey()", "e")]
    [Arguments(M + "/*[jvalue(.) instance of xs:integer] ! jkey()", "a")]
    public async Task Child_SelectsTheChildren(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("jtree(" + M + ")/b/c/.. ! jkey()", "b")]
    [Arguments("count(" + M + "/b/d/1/ancestor::node())", "3")]
    [Arguments("count(" + M + "/b/d/1/ancestor-or-self::node())", "4")]
    [Arguments("count(jtree(" + M + ")/descendant::node())", "9")]
    [Arguments("count(jtree(" + M + ")/descendant-or-self::node())", "10")]
    [Arguments("count(jtree(" + M + ")//node())", "9")]
    [Arguments("jtree(" + M + ")//c ! jvalue()", "2")]
    [Arguments(M + "/b/self::b ! jkey()", "b")]
    [Arguments(M + "/b/following-sibling::* ! jkey()", "e")]
    [Arguments(M + "/e/preceding-sibling::* ! jkey()", "a|b")]
    // A reverse axis counts positions from the nearest node, and delivers document order.
    [Arguments(M + "/e/preceding-sibling::*[1] ! jkey()", "b")]
    [Arguments(M + "/a/following::* ! jkey()", "b|c|d|1|2|e|1|2")]
    [Arguments(M + "/e/preceding::* ! jkey()", "a|b|c|d|1|2")]
    [Arguments(M + "/b/c/following-sibling-or-self::* ! jkey()", "c|d")]
    [Arguments(M + "/b/d/preceding-sibling-or-self::* ! jkey()", "c|d")]
    public async Task OtherAxes_WalkTheTree(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    // The examples of "Selectors for JNodes".
    [Arguments("jtree(map { 'a': 2, 'c': 3 })/child::{ 'c', 'a', 'c' } ! jkey()", "a|c")]
    [Arguments("jtree([ 5, 6, 7, 8 ])/child::{ 1 to 3 } ! jvalue()", "5|6|7")]
    [Arguments("jtree([ 5, 6, 7, 8 ])/child::{ 3, 2, 1 } ! jvalue()", "5|6|7")]
    [Arguments("jtree([ 5, 6, 7, 8 ])/child::{ 3 } ! jvalue()", "7")]
    [Arguments("count(jtree([ 5, 6, 7, 8 ])/child::code)", "0")]
    // A selector value that selects nothing is ignored.
    [Arguments("count(jtree([ 5, 6 ])/child::{ 0, 9, 'x' })", "0")]
    [Arguments("jtree(" + M + ")/child::{ 'a', 'nothing' } ! jkey()", "a")]
    // The selector interpretation: a step that is not navigational selects children by key.
    [Arguments(M + "/b/'c' ! jvalue()", "2")]
    [Arguments(M + "/b/d/2 ! jvalue()", "20")]
    [Arguments(M + "/b/d/(2, 1, 2) ! jvalue()", "10|20")]
    [Arguments(M + "/b/d/(1 + 1) ! jvalue()", "20")]
    [Arguments(M + "/b/('c', 'd') ! jkey()", "c|d")]
    [Arguments("[ 5, 6, 7 ]/(1 to 2) ! jvalue()", "5|6")]
    // After // the selector applies to every descendant-or-self node.
    [Arguments(M + "//2 ! jvalue()", "20|4")]
    // The item axis: one node for each item of a sequence, whether it has zero, one, or more.
    [Arguments("count(jtree([ (), 1, 5, 10 to 20 ])/*/item::*)", "13")]
    [Arguments("jtree([ (), 1, 5, 10 to 12 ])/*/item::* ! jvalue()", "1|5|10|11|12")]
    [Arguments("count(jtree([ (), 1, 5, 10 to 20 ])/*/child::*)", "11")]
    [Arguments("jtree([ (), 1, 5, 10 to 12 ])/*/item::* ! jkey()", "1|1|1|2|3")]
    public async Task Selectors_AndTheItemAxis(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    public async Task ItemAxis_OfTheNamesExample_SelectsTheItemsOfAnEmptyOneAndTwoItemValue(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string names =
            "let $names := [ map { 'first': 'Fanny', 'middle': (), 'last': 'Burney' },"
            + " map { 'first': 'Margaret', 'middle': 'Hilda', 'last': 'Thatcher' },"
            + " map { 'first': 'Charlotte', 'middle': ('Elizabeth', 'Diana'), 'last': 'Wales' } ] return ";

        await Assert.That(Run(names + "$names/*/middle/item::* ! jvalue()")).IsEqualTo("Hilda|Elizabeth|Diana");
        await Assert.That(Run(names + "$names/*/middle/child::* ! jvalue()")).IsEqualTo("Elizabeth|Diana");
    }

    [Test]
    // The item axis returns a node that is not a child, so it is a node of its own beside the member of the same key.
    [Arguments("let $r := jtree([ 5 ]) return count($r/item::* | $r/*)", "2")]
    [Arguments("let $r := jtree([ 5 ]) return ($r/item::* | $r/*) ! (. instance of jnode(*, array(*)))", "true|false")]
    [Arguments("let $r := jtree([ 5 ]) return ($r/* | $r/item::*) ! (. instance of jnode(*, array(*)))", "true|false")]
    [Arguments("let $r := jtree([ 5 ]) return $r/item::* << $r/*", "true")]
    [Arguments("let $r := jtree([ 5 ]) return $r/item::* is $r/*", "false")]
    // The following axis of an item node includes the children of its parent.
    [Arguments("let $r := jtree([ 5, 6 ]) return $r/item::*/following::* ! jkey()", "1|2")]
    // The descendants of an item node are its own members; the children of the parent are not.
    [Arguments("let $r := jtree([ 5, 6 ]) return count($r/item::*/descendant::*)", "2")]
    // A sequence of two or more items: the item axis is the child axis, and the nodes are the same nodes.
    [Arguments("let $r := jtree((1, 2)) return count($r/item::* | $r/*)", "2")]
    [Arguments("let $r := jtree((1, 2)) return $r/item::*[1] is $r/*[1]", "true")]
    public async Task ItemAxis_NodeIsNotAChildOfItsParent(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    // The same node is reached by two routes; a node has the identity of its place in the tree.
    [Arguments("let $r := jtree(" + M + ") return $r/b is $r/b", "true")]
    [Arguments("jtree(" + M + ")/a is jtree(" + M + ")/a", "false")]
    [Arguments("let $r := jtree(" + M + ") return $r/a << $r/b", "true")]
    [Arguments("let $r := jtree(" + M + ") return $r/b >> $r/a", "true")]
    [Arguments("let $r := jtree(" + M + ") return $r/b/c >> $r/b", "true")]
    [Arguments("let $r := jtree(" + M + ") return $r/b/c << $r/e", "true")]
    [Arguments("let $r := jtree(" + M + ") return count($r/b | $r/b)", "1")]
    [Arguments("let $r := jtree(" + M + ") return count($r/* intersect $r/b)", "1")]
    [Arguments("let $r := jtree(" + M + ") return ($r/* except $r/b) ! jkey()", "a|e")]
    [Arguments("let $r := jtree(" + M + ") return ($r/e | $r/a | $r/b) ! jkey()", "a|b|e")]
    [Arguments("let $r := jtree(" + M + ") return count($r//d/1 | $r/b/d/1)", "1")]
    // Two trees never interleave; their order is stable.
    [Arguments("let $x := jtree(1), $y := jtree(2) return ($x << $y) = ($y >> $x)", "true")]
    public async Task Identity_AndDocumentOrder(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    // The leading slash selects the root of the tree of the context item; a map or an array has its own new root.
    [Arguments("jtree(" + M + ")/b/d/1 ! (/*) ! jkey()", "a|b|e")]
    [Arguments("jtree(" + M + ")/b/d/1 ! count(/)", "1")]
    [Arguments("jtree(" + M + ")/b/d/1 ! (//c) ! jvalue()", "2")]
    [Arguments(M + " ! (/*) ! jkey()", "a|b|e")]
    [Arguments("[ 4, 5 ] ! (//2) ! jvalue()", "5")]
    // The path is a path of JNodes also when it is tested for existence.
    [Arguments("boolean(" + M + "/b)", "true")]
    [Arguments("boolean(" + M + "/zzz)", "false")]
    [Arguments("if (" + M + "/b/c) then 'yes' else 'no'", "yes")]
    [Arguments("count(" + M + "/*[b])", "0")]
    [Arguments("count(" + M + "/*[c])", "1")]
    [Arguments("count(" + M + "/*[d/1])", "1")]
    public async Task Path_StartsAtTheRoot_AndTestsExistence(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    // jnode(...) as a node test selects the JNodes that match the type; xnode() matches none.
    [Arguments(M + "/jnode('a') ! jvalue()", "1")]
    [Arguments("map { true(): 1, false(): 2, 'a': 3 }/jnode(true()) ! jvalue()", "1")]
    [Arguments("map { true(): 1, false(): 2, 'a': 3 }/jnode(false(), xs:integer) ! jvalue()", "2")]
    [Arguments("count(map { true(): 1, 'true': 2 }/jnode(true()))", "1")]
    [Arguments("map { #a: 1, 'a': 2, #p:b: 3 }/jnode(#a) ! jvalue()", "1")]
    [Arguments("map { #a: 1, 'a': 2, #p:b: 3 }/jnode(#Q{urn:p}b) ! jvalue()", "3")]
    [Arguments("map { #a: 1, 'a': 2 }/jnode(#c) ! jvalue()", "")]
    [Arguments(M + "/jnode(*, map(*)) ! jkey()", "b")]
    [Arguments(M + "/child::jnode(a, xs:integer) ! jvalue()", "1")]
    [Arguments(M + "/jnode() ! jkey()", "a|b|e")]
    [Arguments("count(" + M + "/xnode())", "0")]
    [Arguments("count(" + M + "/descendant-or-self::jnode(()))", "1")]
    [Arguments(M + "/descendant::jnode(*, xs:integer) ! jvalue()", "1|2|10|20|3|4")]
    public async Task KindTests_JNodeAndXNode(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    public async Task NameTest_Unprefixed_IsTheStringKey_WhateverTheDefaultElementNamespaceIs(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(M + "/b/c ! jvalue()", "urn:default")).IsEqualTo("2");
        await Assert.That(Run(M + "/child::a ! jvalue()", "urn:default")).IsEqualTo("1");
    }

    [Test]
    // A prefixed name, a braced name, and the namespace wildcards match a key that is an xs:QName; the NCName matches no QName.
    [Arguments("jtree(map { QName('urn:p', 'k'): 1, 'k': 2 })/p:k ! jvalue()", "1")]
    [Arguments("jtree(map { QName('urn:p', 'k'): 1, 'k': 2 })/Q{urn:p}k ! jvalue()", "1")]
    [Arguments("jtree(map { QName('urn:p', 'k'): 1, 'k': 2 })/*:k ! jvalue()", "1")]
    [Arguments("jtree(map { QName('urn:p', 'k'): 1, 'k': 2 })/p:* ! jvalue()", "1")]
    [Arguments("jtree(map { QName('urn:p', 'k'): 1, 'k': 2 })/k ! jvalue()", "2")]
    [Arguments("count(jtree(map { QName('urn:other', 'k'): 1 })/p:k)", "0")]
    // The key of an NCName selector is a string, so a number is not selected by a name.
    [Arguments("count(jtree(map { 1: 'x' })/k)", "0")]
    // Keys of other types are selected by a dynamic node test under atomic equality.
    [Arguments("jtree(map { 1: 'x', 'k': 'y' })/child::{ 1.0 } ! jvalue()", "x")]
    public async Task Selectors_ByNameAndQName(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    // The attribute and namespace axes are defined for XNodes only; the item axis for JNodes only.
    [Arguments("jtree(" + M + ")/@a", "XPTY0004")]
    [Arguments("jtree(" + M + ")/attribute::a", "XPTY0004")]
    [Arguments("jtree(" + M + ")/namespace::*", "XPTY0004")]
    // A step that is not navigational is evaluated with an absent focus for a JNode.
    [Arguments("jtree(" + M + ")/b/jvalue()", "XPDY0002")]
    [Arguments("jtree(" + M + ")/b/data()", "XPDY0002")]
    [Arguments("jtree(" + M + ")/b/(.)/c ! jvalue()", "")]
    // A step over a value that is neither a node nor a map or an array. The draft renames XPTY0019 and XPTY0020 to XPTY0004 for XPath 4.0; the
    // rename is a change of its own, so the codes stay as they are.
    [Arguments("1/a", "XPTY0019")]
    // A sequence of steps is navigational only when every operand is; with a number among them the whole is a selector, which runs without a focus.
    [Arguments("count(jtree(" + M + ")/(* , 1))", "XPDY0002")]
    public async Task Path_RaisesTheError(string query, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query)).IsEqualTo(code);
    }

    [Test]
    // Before XPath 4.0 a map or an array is no node, and the path keeps the error it had.
    [Arguments("map { 'a': 1 }/a", "XPTY0019")]
    [Arguments("[ 1 ]/a", "XPTY0019")]
    [Arguments("[ 1 ]/*", "XPTY0019")]
    [Arguments("map { 'a': 1 } ! a", "XPTY0020")]
    [Arguments("[ 1 ] ! (a/b)", "XPTY0020")]
    [Arguments("map { 'a': 1 } ! (/)", "XPTY0020")]
    public async Task Path_InXPath31_KeepsItsError(string query, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query, XPathVersion.V31)).IsEqualTo(code);
        await Assert.That(Code(query, XPathVersion.V40)).IsEqualTo(string.Empty);
    }

    [Test]
    // element() and element(N) are kind tests of XNodes: they select no JNode, though * selects every one.
    [Arguments("count(" + M + "/element())", "0")]
    [Arguments("count(" + M + "//element())", "0")]
    [Arguments("count(" + M + "/element(a))", "0")]
    [Arguments("count(" + M + "/element(*))", "0")]
    [Arguments("count(jtree(map { QName('urn:p', 'k'): 1 })/element(p:k))", "0")]
    [Arguments("count(" + M + "/text())", "0")]
    [Arguments("count(" + M + "/comment())", "0")]
    [Arguments("count(" + M + "/*)", "3")]
    // A union node test: any operand that accepts the key.
    [Arguments(M + "/child::(a | b) ! jkey()", "a|b")]
    [Arguments(M + "/child::(jnode('a') | b) ! jkey()", "a|b")]
    [Arguments(M + "/child::(a | text()) ! jkey()", "a")]
    [Arguments(M + "/child::(a | xnode()) ! jkey()", "a")]
    [Arguments(M + "/child::(element() | text()) ! jkey()", "")]
    [Arguments("jtree(map { QName('urn:p', 'k'): 1, 'k': 2 })/child::(p:k) ! jvalue()", "1")]
    public async Task KindTests_OfXNodes_SelectNoJNode_AndUnionTestsSelectByKey(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    // An axis step converts a map or an array that is an item of its context value to a root JNode, as by fn:jtree.
    [Arguments(M + " ! a ! jvalue()", "1")]
    [Arguments(M + " ! (b/c) ! jvalue()", "2")]
    [Arguments(M + " ! child::* ! jkey()", "a|b|e")]
    [Arguments("[ 5, 6 ] ! * ! jvalue()", "5|6")]
    [Arguments("count((" + M + ", " + M + ")[a])", "2")]
    [Arguments("count((" + M + ", map { 'z': 1 })[a])", "1")]
    [Arguments("count(" + M + " ! self::node())", "1")]
    public async Task AxisStep_ConvertsAMapOrAnArrayInTheContextValue(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    // The static type of a step over JNodes is not an element.
    [Arguments("jkey(jtree(" + M + ")/b) ! string(.)", "b")]
    [Arguments("jtree(" + M + ")/a instance of jnode()", "true")]
    [Arguments("jtree(" + M + ")/a instance of jnode(a, xs:integer)", "true")]
    [Arguments("jtree(" + M + ")/a instance of element()", "false")]
    [Arguments("jtree(" + M + ")/a instance of node()", "true")]
    [Arguments("jtree(" + M + ")/a instance of xnode()", "false")]
    [Arguments("((jtree(" + M + ")/a) treat as jnode()) ! jkey()", "a")]
    [Arguments(
        "let $f := function($n as jnode()) as xs:string { string(jkey($n)) } return $f(jtree(" + M + ")/a)",
        "a"
    )]
    [Arguments("let $f := function($n as node()*) as xs:integer { count($n) } return $f(jtree(" + M + ")/*)", "3")]
    public async Task StaticType_OfAStepOverJNodes_IsNotAnElement(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    // XNodes and JNodes in one operand: the XNodes come first, and a union works across the two.
    [Arguments("count((parse-xml('<x><y/></x>')/x, jtree(map { 'y': 1 }))/y)", "2")]
    [Arguments(
        "(parse-xml('<x><y/></x>')/x, jtree(map { 'y': 1 }))/y ! (if (. instance of jnode()) then 'j' else 'x')",
        "x|j"
    )]
    [Arguments("count(parse-xml('<x/>') | jtree(1))", "2")]
    [Arguments("count(parse-xml('<x/>') intersect jtree(1))", "0")]
    [Arguments("count(jtree(1) except parse-xml('<x/>'))", "1")]
    [Arguments("parse-xml('<x/>') << jtree(1)", "true")]
    [Arguments("parse-xml('<x/>') is jtree(1)", "false")]
    public async Task MixedXNodesAndJNodes(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("jtree(" + M + ")//@a", "XPTY0004")]
    [Arguments("jtree(" + M + ")/descendant-or-self::node()/@a", "XPTY0004")]
    [Arguments("jtree(" + M + ")/b/@*", "XPTY0004")]
    public async Task AttributeAxis_OnJNodes_IsATypeError(
        string query,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query)).IsEqualTo(code);
    }

    [Test]
    [Arguments("jtree(array { 1 to 2000 })/(1 to 2000)")]
    [Arguments("jtree(array { 1 to 2000 })/child::{ 1 to 2000 }")]
    public async Task Selector_ChargesTheWorkBudget(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var (compiled, _) = Compile(query, XPathVersion.V40);
        await Assert.That(compiled).IsNotNull();
        using var context = new XPathEvaluationContext();
        context.WorkBudget = new XPathWorkBudget(10_000);

        var raised = Assert.Throws<XPathException>(() => compiled!.Evaluate(context));

        await Assert.That(raised!.Diagnostic.Code).IsEqualTo(XPathLimitErrors.WorkBudgetExceeded.ToString());
    }

    [Test]
    // Expressions that are navigational keep the navigational interpretation for a JNode; the others select by key.
    [Arguments(M + "/b/(if (true()) then c else d) ! jkey()", "c")]
    [Arguments(M + "/b/(let $x := 1 return c) ! jkey()", "c")]
    [Arguments(M + "/b/(for $x in 1 return c) ! jkey()", "c")]
    [Arguments(M + "/b/(c otherwise d) ! jkey()", "c")]
    [Arguments(M + "/b/(c, d) ! jkey()", "c|d")]
    [Arguments(M + "/b/(c | d) ! jkey()", "c|d")]
    [Arguments(M + "/b/(*)[1] ! jkey()", "c")]
    [Arguments(M + "/b/(()) ! jkey()", "")]
    [Arguments(M + "/b/(c/..) ! jkey()", "b")]
    [Arguments(M + "/b/(/a) ! jkey()", "a")]
    [Arguments(M + "/b/(. , c) ! jkey()", "b|c")]
    [Arguments(M + "/b/(if (true()) then 'c' else 'd') ! jkey()", "c")]
    public async Task NavigationalExpressions_KeepTheNavigationalInterpretation(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("let $r := jtree(" + M + ") return $r/b/d/2/following-or-self::* ! jkey()", "2|e|1|2")]
    [Arguments("let $r := jtree(" + M + ") return $r/b/d/2/preceding-or-self::* ! jkey()", "a|c|1|2")]
    [Arguments("let $r := jtree(" + M + ") return $r/b/d/preceding-or-self::* ! jkey()", "a|c|d")]
    [Arguments("let $r := jtree([ 5, 6 ]) return $r/item::*/* ! jkey()", "1|2")]
    [Arguments("let $r := jtree([ 5, 6 ]) return count($r/item::*/preceding::*)", "0")]
    [Arguments("let $r := jtree([ 5, 6 ]) return count($r/*[1]/preceding-sibling::*)", "0")]
    [Arguments("let $r := jtree([ 5, 6 ]) return count($r/item::*/following-sibling::*)", "0")]
    [Arguments("let $r := jtree([ 5, 6 ]) return count($r/item::*/preceding-sibling-or-self::*)", "1")]
    [Arguments("let $r := jtree([ 5, 6 ]) return count($r/item::*/following-sibling-or-self::*)", "1")]
    [Arguments("let $r := jtree([ 5, 6 ]) return count($r/item::*/parent::*)", "1")]
    [Arguments("count(jtree(1)/parent::*)", "0")]
    [Arguments("count(jtree(1)/ancestor::*)", "0")]
    [Arguments("count(jtree(1)/self::*)", "1")]
    [Arguments("let $r := jtree([ 5, 6 ]) return count($r/*[2]/preceding::*)", "1")]
    public async Task RemainingAxes_OnJNodes(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("let $r := jtree(" + M + ") return $r/a precedes $r/b", "true")]
    [Arguments("let $r := jtree(" + M + ") return $r/a precedes $r/a", "false")]
    [Arguments("let $r := jtree(" + M + ") return $r/a follows $r/a", "false")]
    [Arguments("let $r := jtree(" + M + ") return $r/b follows $r/a", "true")]
    [Arguments("let $r := jtree(" + M + ") return empty($r/a << $r/zzz)", "true")]
    [Arguments("let $r := jtree(" + M + ") return $r/a >> parse-xml('<x/>')", "true")]
    [Arguments("parse-xml('<x/>') >> jtree(1)", "false")]
    public async Task NodeComparison_OverJNodes(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("jtree(1) is 5", "XPTY0004")]
    [Arguments("5 << jtree(1)", "XPTY0004")]
    [Arguments("(jtree(1), jtree(2)) is jtree(1)", "XPTY0004")]
    [Arguments("jtree(1) union 5", "XPTY0004")]
    [Arguments("(5, jtree(1)) except jtree(1)", "XPTY0004")]
    public async Task GNodeOperators_RejectOtherItems(string query, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query)).IsEqualTo(code);
    }

    // Static typing must not infer XNodes for a step that may start at a JNode (#3159). Only compiled: the lookup operator on a
    // JNode is evaluated by #3147.
    [Test]
    [Arguments("(jtree([ map { 'a': 1 } ])/child::*)?a")]
    [Arguments("(jtree([ map { 'a': 1 } ])/*)?a")]
    [Arguments("(jtree(map { 'a': map { 'b': 1 } })/a)?b")]
    [Arguments("(jtree([ map { 'a': 1 } ])/descendant::node())?a")]
    [Arguments("(jtree([ map { 'a': 1 } ])//*[?a])?a")]
    [Arguments("(jtree([ map { 'a': 1 } ])/child::*/self::node())?a")]
    [Arguments("(jtree([ map { 'a': 1 } ])/child::*/a/parent::*)?a")]
    [Arguments("(jtree([ map { 'a': 1 } ])/child::*/a/ancestor::node())?a")]
    [Arguments("jtree([ map { 'a': 1 } ])/child::* ! (/)?a")]
    [Arguments("jtree([ map { 'a': 1 } ])/child::* ! (/child::*)?a")]
    public async Task Compile_StaticTyping_StepFromJNode_IsNotTypedAsXNodes(string query)
    {
        var (compiled, diagnostic) = Compile(query, XPathVersion.V40, staticTyping: true);

        await Assert.That(diagnostic.QName.LocalName).IsNullOrEmpty();
        await Assert.That(compiled).IsNotNull();
    }

    // A path step turns a map or an array into the root of a tree of JNodes, so static typing must accept it as a step source.
    [Test]
    [Arguments("[ 1 ]/child::* ! jvalue()", "1")]
    [Arguments("map { 'a': 1 }/a ! jvalue()", "1")]
    [Arguments("map { 'a': 1 } ! a ! jvalue()", "1")]
    [Arguments("[ 1 ] ! child::* ! jvalue()", "1")]
    [Arguments("map { 'a': map { 'b': 2 } }/a/b ! jvalue()", "2")]
    [Arguments("map { 'a': 1 }/(/a) ! jvalue()", "1")]
    [Arguments("(map { 'a': 1 }, [ 2 ])/child::* ! jvalue()", "1|2")]
    [Arguments("count([ 1 ] ! (/))", "1")]
    public async Task Evaluate_StepFromAMapOrAnArray_IsTheSameWithStaticTyping(string query, string expected)
    {
        foreach (var staticTyping in new[] { false, true })
        {
            var (compiled, diagnostic) = Compile(query, XPathVersion.V40, staticTyping: staticTyping);
            await Assert.That(diagnostic.QName.LocalName).IsNullOrEmpty();

            using var context = new XPathEvaluationContext();
            await Assert.That(Delta3Harness.Show(compiled!.Evaluate(context))).IsEqualTo(expected);
        }
    }
}
