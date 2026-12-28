namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Lookup;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// The lookup operators on a JNode (XPath 4.0, "Postfix Lookup Expressions"; qt4cg/qtspecs commit f0c99407): the JNode is replaced by
/// the items of its <c>jvalue</c>, and the unary <c>?KS</c> is <c>.?KS</c>.
/// </summary>
public class JNodeLookupTests
{
    // MapFixture has no static typing switch, so the statics are built here.
    private static string Run(string query, bool staticTyping = false)
    {
        var builder = XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V40);
        var statics = (staticTyping ? builder.WithStaticTyping() : builder).Build();
        _ = XPathParser.TryParse(query.AsSpan(), XPathVersion.V40, out var syntax, out _);
        _ = ExpressionCompiler.TryCompile(
            syntax!,
            query,
            statics,
            XPathEngine.CreateRegistry(XPathEngine.AllSlots),
            out var compiled,
            out var diagnostic
        );
        if (compiled is null)
        {
            throw new InvalidOperationException($"'{query}' does not compile: {diagnostic.Code}");
        }

        using var context = new XPathEvaluationContext();
        return Delta3Harness.Show(compiled.Evaluate(context));
    }

    [Test]
    [Arguments("jtree(map { 'a': 1 })?a", "1")]
    [Arguments("jtree([ 10, 20 ])?2", "20")]
    [Arguments("jtree(map { 'a': 1, 'b': 2 })?*", "1|2")]
    [Arguments("jtree([ 10, 20 ])?(2, 1)", "20|10")]
    // The unary lookup reads the context item, which is a JNode here.
    [Arguments("jtree(map { 'a': 1 }) ! ?a", "1")]
    [Arguments("count(jtree([ map { 'a': 1 }, map { 'a': 2 } ])/*[?a = 2])", "1")]
    // A jvalue of several items or none: each item is looked up.
    [Arguments("jtree((map { 'a': 1 }, map { 'a': 2 }))?a", "1|2")]
    [Arguments("count(jtree(())?a)", "0")]
    // A JNode inside a jvalue is unwrapped again.
    [Arguments("jtree(jtree(map { 'a': 1 }))?a", "1")]
    [Arguments("(jtree([ 5 ]), map { 1: 6 })?1", "5|6")]
    [Arguments("(jtree([ map { 'a': 1 } ])/child::*)?a", "1")]
    public async Task Lookup_OnAJNode_ReadsItsValue(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("jtree(1)?a")]
    [Arguments("jtree(1) ! ?*")]
    [Arguments("jtree([ 10 ])?a")]
    public async Task Lookup_OnAJNodeWithoutMapOrArray_RaisesXpty0004(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V40)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("jtree(map { 'a': 1 })?a")]
    [Arguments("jtree(map { 'a': 1 }) ! ?a")]
    [Arguments("let $j as jnode() := jtree(map { 'a': 1 }) return $j?a")]
    public async Task Lookup_OnAJNode_WithStaticTyping_IsAccepted(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query, staticTyping: true)).IsEqualTo("1");
    }
}
