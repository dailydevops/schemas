namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Nodes;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

/// <summary>
/// The node functions on JNodes (<c>fn:root</c>, <c>fn:innermost</c>, <c>fn:outermost</c>, <c>fn:transitive-closure</c>) and
/// <c>array:members</c> and <c>array:of-members</c> (XPath 4.0; qt4cg/qtspecs commit f0c99407, 2026-12-15), on synthetic maps and arrays.
/// </summary>
public class JNodeNodeFunctionTests
{
    private const string Tree = "let $t := jtree(map { 'a': map { 'b': map { 'c': 1 } }, 'd': 2 }) return ";

    private static (CompiledExpression? Compiled, XPathDiagnostic Diagnostic) Compile(
        string query,
        XPathVersion version
    )
    {
        if (!XPathParser.TryParse(query.AsSpan(), version, out var syntax, out var diagnostic))
        {
            return (null, diagnostic);
        }

        var builder = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .WithNamespace("map", "http://www.w3.org/2005/xpath-functions/map")
            .WithNamespace("array", "http://www.w3.org/2005/xpath-functions/array")
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema");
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

    private static string Run(string query)
    {
        var (compiled, diagnostic) = Compile(query, XPathVersion.V40);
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
    // The root of a JNode is the parentless JNode of its tree; the root of a root is itself.
    [Arguments(Tree + "root($t/a/b/c) is $t", "true")]
    [Arguments(Tree + "root($t) is $t", "true")]
    [Arguments(Tree + "$t/a/b/c ! (root() is $t)", "true")]
    [Arguments(Tree + "root($t/a/b) ! jkey()", "")]
    [Arguments(Tree + "count(root(()))", "0")]
    [Arguments("count(() -> root())", "0")]
    [Arguments(Tree + "root(jtree([ 1 ])/*) ! jvalue(.) ! array:size(.)", "1")]
    // The item axis node belongs to the tree of its origin.
    [Arguments("let $t := jtree([ 1 ]) return root($t/item::*) is $t", "true")]
    // Two trees have two roots.
    [Arguments("let $x := jtree(map { 'a': 1 }), $y := jtree(map { 'a': 1 }) return root($x/a) is root($y/a)", "false")]
    public async Task Root_OfAJNode(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    // An XNode keeps its behavior.
    [Arguments("root(parse-xml('<r><c/></r>')/r/c) instance of document-node()", "true")]
    public async Task Root_OfAnXNode(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("root(1)", "XPTY0004")]
    [Arguments("root(map { })", "XPTY0004")]
    [Arguments("1 ! root()", "XPTY0004")]
    [Arguments("root()", "XPDY0002")]
    public async Task Root_Errors(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query)).IsEqualTo(expected);
    }

    [Test]
    // No JNode of the argument has a descendant in the argument; the result is in document order without duplicates.
    [Arguments(Tree + "innermost(($t, $t/a, $t/a/b, $t/d)) ! string(jkey(.))", "b|d")]
    [Arguments(Tree + "innermost(($t/d, $t/a/b/c, $t/a, $t/d, $t/a/b/c)) ! string(jkey(.))", "c|d")]
    [Arguments(Tree + "count(innermost($t))", "1")]
    [Arguments(Tree + "count(innermost(()))", "0")]
    // No JNode of the argument has an ancestor in the argument.
    [Arguments(Tree + "outermost(($t/a/b/c, $t/a, $t/d, $t/a/b)) ! string(jkey(.))", "a|d")]
    [Arguments(Tree + "outermost(($t, $t/a, $t/d)) ! (. is $t)", "true")]
    [Arguments(Tree + "outermost(($t/d, $t/a, $t/d)) ! string(jkey(.))", "a|d")]
    // The nodes of the item axis are descendants of their origin.
    [Arguments("let $t := jtree([ 1 ]) return count(outermost(($t/item::*, $t)))", "1")]
    [Arguments("let $t := jtree([ 1 ]) return count(innermost(($t/item::*, $t)))", "1")]
    // XNodes come before JNodes.
    [Arguments(
        "innermost((jtree(map { 'a': 1 })/a, parse-xml('<r/>')/r)) ! (if (. instance of xnode()) then 'x' else 'j')",
        "x|j"
    )]
    [Arguments(
        "outermost((jtree(map { 'a': 1 })/a, parse-xml('<r/>')/r)) ! (if (. instance of xnode()) then 'x' else 'j')",
        "x|j"
    )]
    public async Task InnermostAndOutermost_OnJNodes(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("innermost(1)", "XPTY0004")]
    [Arguments("outermost((jtree([ 1 ]), 1))", "XPTY0004")]
    [Arguments("outermost(map { })", "XPTY0004")]
    public async Task InnermostAndOutermost_Errors(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query)).IsEqualTo(expected);
    }

    [Test]
    // The nodes reached by applying the step one or more times, in document order; the start is left out unless a step reaches it.
    [Arguments(Tree + "transitive-closure($t/a, fn($n) { $n/* }) ! string(jkey(.))", "b|c")]
    [Arguments(Tree + "transitive-closure($t, fn($n) { $n/* }) ! string(jkey(.))", "a|b|c|d")]
    [Arguments(Tree + "count(transitive-closure($t/d, fn($n) { $n/* }))", "0")]
    // A cycle ends: the start node is reached again, and appears once (a, the root, b, c, and d).
    [Arguments(Tree + "count(transitive-closure($t/a/b, fn($n) { $n/.., $n/* }))", "5")]
    [Arguments(Tree + "count(transitive-closure($t/a/b, fn($n) { $n/.. }))", "2")]
    [Arguments(Tree + "count(transitive-closure((), fn($n) { $n }))", "0")]
    public async Task TransitiveClosure_OnJNodes(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(Tree + "transitive-closure($t/a, fn($n) { 1 })", "XPTY0004")]
    [Arguments(Tree + "transitive-closure($t/a, fn($n) { map { } })", "XPTY0004")]
    [Arguments("transitive-closure(1, fn($n) { $n })", "XPTY0004")]
    public async Task TransitiveClosure_Errors(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query)).IsEqualTo(expected);
    }

    [Test]
    // fn:path of a JNode is an error for now (decision 4 of #3011).
    [Arguments("path(jtree([ 1 ])/*)", "XPTY0004")]
    public async Task Path_OfAJNodeIsAnError(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query)).IsEqualTo(expected);
    }

    [Test]
    // One JNode for each member, as jtree($array)/child::*: the key is the position, the value the member.
    [Arguments("array:members([ 1, (2, 3), () ]) ! jkey(.)", "1|2|3")]
    [Arguments("array:members([ 1, (2, 3), () ]) ! count(jvalue(.))", "1|2|0")]
    [Arguments("array:members([ 'a', 'b' ]) ! jvalue(.)", "a|b")]
    [Arguments(
        "array:members([ [ 1 ], map { } ]) ! (if (jvalue(.) instance of array(*)) then 'array' else 'map')",
        "array|map"
    )]
    [Arguments("count(array:members([ ]))", "0")]
    [Arguments("array:members([ 1, 2 ]) instance of jnode()+", "true")]
    // The members are children of one new root, in document order.
    [Arguments("let $m := array:members([ 1, 2 ]) return ($m[1] << $m[2], root($m[1]) is root($m[2]))", "true|true")]
    [Arguments("let $m := array:members([ 1, 2 ]) return $m[1]/.. ! jvalue(.) ! array:size(.)", "2")]
    // Each call builds a new tree.
    [Arguments("array:members([ 1 ]) is array:members([ 1 ])", "false")]
    // Equivalent to jtree($array)/child::*.
    [Arguments(
        "let $a := [ 1, 2, 3 ] return deep-equal(array:members($a) ! jvalue(.), jtree($a)/child::* ! jvalue(.))",
        "true"
    )]
    public async Task Members_ProducesTheChildren(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("array:members(1)", "XPTY0004")]
    [Arguments("array:members(map { 'a': 1 })", "XPTY0004")]
    [Arguments("array:members(())", "XPTY0004")]
    [Arguments("array:members(([ 1 ], [ 2 ]))", "XPTY0004")]
    [Arguments("array:members(jtree([ 1 ]))", "")]
    [Arguments("array:members(jtree(map { }))", "XPTY0004")]
    public async Task Members_Errors(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query)).IsEqualTo(expected);
    }

    [Test]
    // One member for each JNode: its value, whatever it is.
    [Arguments("array:size(array:of-members(()))", "0")]
    [Arguments("array:of-members(array:members([ 1, (2, 3), () ])) ! array:size(.)", "3")]
    [Arguments("array:of-members(array:members([ 1, (2, 3), () ]))?2", "2|3")]
    [Arguments("count(array:of-members(array:members([ 1, (2, 3), () ]))?3)", "0")]
    [Arguments("array:of-members(jtree(map { 'a': 1, 'b': (2, 3) })/*) ? *", "1|2|3")]
    [Arguments("array:size(array:of-members(jtree(map { 'a': [ 1 ], 'b': map { } })/*))", "2")]
    [Arguments("array:of-members(jtree([ 'x', 'y' ])/child::*) ! array:size(.)", "2")]
    // The order of the argument is kept, and a duplicate is kept.
    [Arguments("let $t := jtree([ 1, 2 ]) return array:of-members(($t/*[2], $t/*[1], $t/*[2]))?*", "2|1|2")]
    public async Task OfMembers_BuildsTheArray(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("array:of-members((1, 2))", "XPTY0004")]
    [Arguments("array:of-members(map { })", "XPTY0004")]
    [Arguments("array:of-members((jtree([ 1 ]), 'x'))", "XPTY0004")]
    [Arguments("array:of-members(parse-xml('<r/>')/r)", "XPTY0004")]
    public async Task OfMembers_Errors(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query)).IsEqualTo(expected);
    }

    [Test]
    // Each child of the parent, in document order, the node itself among them; the root and the node of the item axis have no siblings.
    [Arguments("let $t := jtree([ 'p', 'q', 'r' ]) return siblings($t/*[2]) ! jvalue(.)", "p|q|r")]
    [Arguments("let $t := jtree(map { 'a': 1, 'b': 2 }) return siblings($t/b) ! jkey(.)", "a|b")]
    [Arguments("let $t := jtree(map { 'a': 1, 'b': 2 }) return $t/b ! count(siblings())", "2")]
    [Arguments("let $t := jtree([ 'p', 'q', 'r' ]) return siblings($t/*[3]) ! jkey(.)", "1|2|3")]
    [Arguments("count(siblings(jtree([ 1 ])))", "1")]
    [Arguments("let $t := jtree([ 1, 2 ]) return count(siblings($t/item::*))", "1")]
    [Arguments("let $t := jtree([ 1, 2 ]) return siblings($t/*[1]) ! (. is $t/*[1] or . is $t/*[2])", "true|true")]
    [Arguments("count(siblings(()))", "0")]
    [Arguments("count(() -> siblings())", "0")]
    // XNodes: the children of the parent; an attribute and a document node stand alone.
    [Arguments("siblings(parse-xml('<p><a/><b/><c/></p>')/p/b) ! name()", "a|b|c")]
    [Arguments("count(siblings(parse-xml('<p x=\"1\"><a/></p>')/p/@x))", "1")]
    [Arguments("count(siblings(parse-xml('<p/>')))", "1")]
    [Arguments("count(siblings(parse-xml('<p/>')/p))", "1")]
    [Arguments("parse-xml('<p><a/><b/></p>')/p/a ! count(siblings())", "2")]
    public async Task Siblings_OnGenericNodes(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("siblings(1)", "XPTY0004")]
    [Arguments("1 ! siblings()", "XPTY0004")]
    [Arguments("siblings()", "XPDY0002")]
    [Arguments("siblings((jtree([ 1 ]), jtree([ 2 ])))", "XPTY0004")]
    [Arguments("siblings(map { })", "XPTY0004")]
    public async Task Siblings_Errors(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query)).IsEqualTo(expected);
    }

    [Test]
    // Document order without duplicates; the XNodes come before the JNodes, and two roots are two nodes.
    [Arguments("count(distinct-ordered-nodes(()))", "0")]
    [Arguments(
        "let $t := jtree([ 1, 2, 3 ]) return distinct-ordered-nodes(($t/*[3], $t/*[1], $t/*[3])) ! jvalue(.)",
        "1|3"
    )]
    [Arguments(
        "let $d := parse-xml('<p><a/><b/></p>') return distinct-ordered-nodes(($d/p/b, $d/p/a, $d/p/b)) ! name()",
        "a|b"
    )]
    [Arguments(
        "distinct-ordered-nodes((jtree([ 1 ])/*, parse-xml('<r/>')/r)) ! (if (. instance of xnode()) then 'x' else 'j')",
        "x|j"
    )]
    [Arguments("count(distinct-ordered-nodes((jtree([ 1 ]), jtree([ 1 ]))))", "2")]
    [Arguments(
        "let $t := jtree([ 1, 2 ]) return distinct-ordered-nodes(($t/*[2], $t, $t/item::*)) ! (. is $t)",
        "true|false|false"
    )]
    public async Task DistinctOrderedNodes_OnGenericNodes(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("distinct-ordered-nodes(42)", "XPTY0004")]
    [Arguments("distinct-ordered-nodes((jtree([ 1 ]), 42))", "XPTY0004")]
    [Arguments("distinct-ordered-nodes(map { })", "XPTY0004")]
    public async Task DistinctOrderedNodes_Errors(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query)).IsEqualTo(expected);
    }

    [Test]
    // The functions are XPath 4.0 only; the node functions keep their XPath 3.1 behavior.
    [Arguments("array:members([ 1 ])", XPathVersion.V31, "XPST0017")]
    [Arguments("array:of-members(())", XPathVersion.V31, "XPST0017")]
    [Arguments("root(1)", XPathVersion.V31, "XPTY0004")]
    [Arguments("innermost(1)", XPathVersion.V31, "XPTY0004")]
    [Arguments("siblings(())", XPathVersion.V31, "XPST0017")]
    [Arguments("distinct-ordered-nodes(())", XPathVersion.V31, "XPST0017")]
    public async Task Versions_AreGated(
        string query,
        XPathVersion version,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query, version)).IsEqualTo(expected);
    }
}
