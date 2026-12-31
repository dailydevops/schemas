namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Nodes;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// <c>fn:jtree</c>, <c>fn:jvalue</c>, and <c>fn:jkey</c> (Functions and Operators 4.0; qt4cg/qtspecs commit f0c99407, 2026-12-15): each
/// is visible in XPath 4.0 only. Atomization, coercion, and the node functions of a JNode belong to later slices of #3011; the errors
/// recorded here are the defined behavior until then.
/// </summary>
public class JNodeFunctionTests
{
    private const string FnNamespace = "http://www.w3.org/2005/xpath-functions";

    private static bool TryResolve(string local, int arity, XPathVersion version) =>
        FunctionCatalog.Default.Registry.TryResolve(
            XPathStaticContext.Default.ToBuilder().WithVersion(version).Build(),
            new XPathQName(FnNamespace, local),
            arity,
            XPathHostRequirements.None,
            out _
        );

    private static string Run(string query)
    {
        var compiled = MapFixture.TryCompile(query, out var diagnostic, XPathVersion.V40)
            ?? throw new InvalidOperationException($"'{query}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();
        return Delta3Harness.Show(compiled.Evaluate(context));
    }

    [Test]
    [Arguments("jtree", 1, 1)]
    [Arguments("jvalue", 0, 1)]
    [Arguments("jkey", 0, 1)]
    public async Task Registry_ResolvesEachArity_InXPath40Only(
        string local,
        int minArity,
        int maxArity,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        for (var arity = 0; arity <= 3; arity++)
        {
            var expected = arity >= minArity && arity <= maxArity;
            await Assert.That(TryResolve(local, arity, XPathVersion.V20)).IsFalse();
            await Assert.That(TryResolve(local, arity, XPathVersion.V30)).IsFalse();
            await Assert.That(TryResolve(local, arity, XPathVersion.V31)).IsFalse();
            await Assert.That(TryResolve(local, arity, XPathVersion.V40)).IsEqualTo(expected);
        }
    }

    [Test]
    [Arguments("jtree(1)")]
    [Arguments("jvalue(1)")]
    [Arguments("jkey(())")]
    public async Task Compile_InXPath31_ReturnsXpst0017_AndInXPath40Succeeds(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V31)).IsEqualTo("XPST0017");
        await Assert.That(MapFixture.Code(query, XPathVersion.V40)).IsEqualTo(string.Empty);
    }

    [Test]
    // fn:jtree always returns one root JNode, whatever the input.
    [Arguments("count(jtree(()))", "1")]
    [Arguments("count(jtree(1))", "1")]
    [Arguments("count(jtree((1, 2, 3)))", "1")]
    [Arguments("count((jtree(1), jtree(2)))", "2")]
    // fn:jvalue returns the value that the root wraps, with the empty sequence and several items kept.
    [Arguments("jvalue(jtree(5))", "5")]
    [Arguments("count(jvalue(jtree(())))", "0")]
    [Arguments("jvalue(jtree((1, 2, 3)))", "1|2|3")]
    [Arguments("array:size(jvalue(jtree([ 1, 2, 3 ])))", "3")]
    [Arguments("map:size(jvalue(jtree(map { 'a': 1, 'b': 2 })))", "2")]
    [Arguments("jvalue(jtree(5)) + 1", "6")]
    // Any other item comes back unchanged; the empty sequence stays empty.
    [Arguments("jvalue('x')", "x")]
    [Arguments("jvalue(5)", "5")]
    [Arguments("count(jvalue(()))", "0")]
    // The value of a JNode may itself hold JNodes; jvalue removes one level only.
    [Arguments("jvalue(jvalue(jtree(jtree(5))))", "5")]
    [Arguments("count(jvalue(jtree(jtree(5))))", "1")]
    // The context item is the default argument.
    [Arguments("jtree(7) ! jvalue()", "7")]
    [Arguments("jtree(7) ! jvalue(.)", "7")]
    [Arguments("'y' ! jvalue()", "y")]
    // The root has no key.
    [Arguments("count(jkey(()))", "0")]
    // An empty context value is the empty argument, not an absent one.
    [Arguments("count(() -> jkey())", "0")]
    [Arguments("count(() -> jvalue())", "0")]
    [Arguments("count(jkey(jtree(1)))", "0")]
    [Arguments("count(jtree(7) ! jkey())", "0")]
    // A JNode is an item that is not atomic.
    [Arguments("jtree(1) instance of item()", "true")]
    [Arguments("jtree(1) instance of xs:anyAtomicType", "false")]
    [Arguments("jtree(1) instance of xs:integer", "false")]
    [Arguments("jtree(1) instance of map(*)", "false")]
    [Arguments("jtree(1) instance of array(*)", "false")]
    [Arguments("jtree(1) instance of function(*)", "false")]
    // As for every node, the effective boolean value of a JNode tests its existence, not its value.
    [Arguments("boolean(jtree(()))", "true")]
    [Arguments("boolean(jtree(false()))", "true")]
    [Arguments("if (jtree(0)) then 'yes' else 'no'", "yes")]
    [Arguments("boolean(jvalue(jtree(0)))", "false")]
    public async Task Evaluate_ReturnsTheValue(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    // The arity of fn:jtree is exactly one.
    [Arguments("jtree()", "XPST0017")]
    [Arguments("jtree(1, 2)", "XPST0017")]
    // fn:jkey takes a JNode or the empty sequence.
    [Arguments("jkey(1)", "XPTY0004")]
    [Arguments("jkey('a')", "XPTY0004")]
    [Arguments("jkey([ 1 ])", "XPTY0004")]
    [Arguments("jkey((jtree(1), jtree(2)))", "XPTY0004")]
    [Arguments("5 ! jkey()", "XPTY0004")]
    // fn:jvalue takes at most one item.
    [Arguments("jvalue((1, 2))", "XPTY0004")]
    // The context item is absent.
    [Arguments("jkey()", "XPDY0002")]
    [Arguments("jvalue()", "XPDY0002")]
    // A context value of several items is no argument.
    [Arguments("(1, 2) -> jkey()", "XPTY0004")]
    [Arguments("(1, 2) -> jvalue()", "XPTY0004")]
    public async Task Evaluate_RaisesTheError(string query, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V40)).IsEqualTo(code);
    }

    [Test]
    // Decision 4 of #3011: a JNode is no map key without wrapping, so a key that is a JNode is an error for now.
    [Arguments("map { jtree(1): 'v' }")]
    [Arguments("map:entry(jtree(1), 'v')")]
    [Arguments("map:put(map {}, jtree(1), 'v')")]
    [Arguments("map:get(map { 1: 'v' }, jtree(1))")]
    [Arguments("map:contains(map { 1: 'v' }, jtree(1))")]
    [Arguments("map:remove(map { 1: 'v' }, jtree(1))")]
    public async Task MapKey_OfAJNode_RaisesXpty0004(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V40)).IsEqualTo("XPTY0004");
    }

    [Test]
    // Decision 5 of #3011: SENR0001 under the XML, HTML, and text methods.
    [Arguments("serialize(jtree(1))")]
    [Arguments("serialize(jtree(1), map { 'method': 'xml' })")]
    [Arguments("serialize(jtree(1), map { 'method': 'html' })")]
    [Arguments("serialize(jtree(1), map { 'method': 'text' })")]
    [Arguments("serialize([ jtree(1) ], map { 'method': 'text' })")]
    public async Task Serialize_OfAJNodeAsMarkupOrText_RaisesSenr0001(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V40)).IsEqualTo("SENR0001");
    }

    [Test]
    // Decision 5 of #3011: a JNode is written as its value under the JSON and adaptive methods.
    [Arguments("serialize(jtree(1), map { 'method': 'json' })", "1")]
    [Arguments("serialize(jtree(()), map { 'method': 'json' })", "null")]
    [Arguments("serialize(jtree(map { 'a': 1 }), map { 'method': 'json' })", "{\"a\":1}")]
    [Arguments("serialize([ jtree([ 'x' ]) ], map { 'method': 'json' })", "[[\"x\"]]")]
    [Arguments("serialize(jtree(map { 'a': (1, 2) })/a[false()], map { 'method': 'json' })", "null")]
    [Arguments("serialize(jtree('x'), map { 'method': 'adaptive' })", "\"x\"")]
    [Arguments("serialize(jtree([ 1 ]), map { 'method': 'adaptive' })", "[1]")]
    [Arguments("serialize(jtree(()), map { 'method': 'adaptive' })", "()")]
    [Arguments("serialize(jtree((1, 2)), map { 'method': 'adaptive' })", "(1,2)")]
    [Arguments("serialize((1, jtree(2)), map { 'method': 'adaptive', 'item-separator': ';' })", "1;2")]
    public async Task Serialize_OfAJNode_WritesItsValue(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    public async Task Serialize_OfAJNodeWithTwoItemsAsJson_RaisesSere0023(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(MapFixture.Code("serialize(jtree((1, 2)), map { 'method': 'json' })", XPathVersion.V40))
            .IsEqualTo("SERE0023");
    }

    [Test]
    [Arguments("jkey(jtree(1))", "0")]
    [Arguments("jtree(1) ! jkey(.)", "0")]
    [Arguments("jvalue(jtree(()), 1)", "XPST0017")]
    public async Task Jkey_AndJvalue_WithTheContextItemOrTooManyArguments(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var code = MapFixture.Code(query, XPathVersion.V40);

        await Assert.That(code).IsEqualTo(expected == "0" ? string.Empty : expected);
    }
}
