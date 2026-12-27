namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Atomization;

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
/// Atomization, coercion, <c>fn:string</c>, <c>fn:deep-equal</c>, and casts of JNodes (XPath 4.0; qt4cg/qtspecs commit f0c99407,
/// 2026-12-15), on synthetic maps and arrays.
/// </summary>
public class JNodeValueTests
{
    private const string FnNamespace = "http://www.w3.org/2005/xpath-functions";

    private static (CompiledExpression? Compiled, XPathDiagnostic Diagnostic) Compile(
        string query,
        XPathVersion version,
        string? defaultElementNamespace = null
    )
    {
        if (!XPathParser.TryParse(query.AsSpan(), version, out var syntax, out var diagnostic))
        {
            return (null, diagnostic);
        }

        var builder = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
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
    // Atomization of a JNode is the atomization of its value.
    [Arguments("jtree(map { 'a': 1 })/a + 1", "2")]
    [Arguments("-jtree(map { 'a': 1 })/a", "-1")]
    [Arguments("jtree(map { 'a': 'x' })/a eq 'x'", "true")]
    [Arguments("jtree(map { 'a': 1, 'b': 2 })/a = 1", "true")]
    [Arguments("jtree(map { 'a': 1, 'b': 2 })/* = 2", "true")]
    [Arguments("jtree(map { 'a': 1, 'b': 2 })/* = 3", "false")]
    [Arguments("data(jtree(map { 'a': (1, 2) })/a)", "1|2")]
    [Arguments("data(jtree(map { 'a': () })/a)", "")]
    [Arguments("data(jtree([ 1, [ 2, 3 ] ])/*)", "1|2|3")]
    [Arguments("sum(jtree(map { 'a': 3, 'b': 4 })/*)", "7")]
    [Arguments("string-join(jtree(map { 'a': 'x', 'b': 'y' })/* ! data(.), '-')", "x-y")]
    [Arguments("jtree(map { 'a': 1 })/a[. = 1] ! jkey()", "a")]
    public async Task Atomization_UsesTheValue(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    // A map has no atomized value; an arithmetic operand of two items is a type error.
    [Arguments("data(jtree(map { 'a': map { } })/a)", "FOTY0013")]
    [Arguments("jtree(map { 'a': (1, 2) })/a + 1", "XPTY0004")]
    [Arguments("jtree(map { 'a': 1 })/a + 1", "")]
    public async Task Atomization_Errors(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("string(jtree(map { 'a': 1 })/a)", "1")]
    [Arguments("string(jtree(map { 'a': 'x' })/a)", "x")]
    [Arguments("string(jtree(map { 'a': () })/a)", "")]
    [Arguments("jtree(map { 'a': true() })/a ! string()", "true")]
    [Arguments("jtree(map { 'a': 12 })/a ! string(.)", "12")]
    public async Task String_IsTheStringOfTheValue(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("string(jtree(map { 'a': map { } })/a)", "FOTY0014")]
    [Arguments("string(jtree([ 1 ]))", "FOTY0014")]
    [Arguments("string(jtree(map { 'a': (1, 2) })/a)", "XPTY0004")]
    public async Task String_Errors(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query)).IsEqualTo(expected);
    }

    [Test]
    // Only the values count: the key and the parent are ignored.
    [Arguments("deep-equal(jtree(map { 'a': 1 })/a, jtree(map { 'b': 1 })/b)", "true")]
    [Arguments("deep-equal(jtree(map { 'a': 1 })/a, jtree(map { 'a': 2 })/a)", "false")]
    [Arguments("deep-equal(jtree(map { 'a': 1 })/a, 1)", "false")]
    [Arguments("deep-equal(1, jtree(map { 'a': 1 })/a)", "false")]
    [Arguments("deep-equal(jtree(map { 'a': map { 'x': 1 } })/a, jtree(map { 'b': map { 'x': 1 } })/b)", "true")]
    [Arguments("deep-equal(jtree([ 1, 2 ])/*, jtree([ 1, 2 ])/*)", "true")]
    [Arguments("deep-equal(jtree([ 1, 2 ])/*, jtree([ 2, 1 ])/*)", "false")]
    [Arguments("deep-equal(jtree(map { 'a': (1, 2) })/a/*, (1, 2) ! jtree(.))", "true")]
    [Arguments("deep-equal(jtree(map { 'a': 1 }), jtree(map { 'z': 1 }))", "false")]
    [Arguments("deep-equal(jtree(map { 'a': 1 }), jtree(map { 'a': 1 }))", "true")]
    public async Task DeepEqual_ComparesTheValues(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    // A JNode that does not match the required type is replaced by the items of its value (Coercion Rules).
    [Arguments("sum(jtree([ map { 'x': 1 }, map { 'x': 1, 'y': 2 } ])/* ! map:size(.))", "3")]
    [Arguments("(fn($m as map(*)) { map:size($m) })(jtree([ map { 'a': 1 } ])/*)", "1")]
    [Arguments("jtree(map { 'a': [ 1, 2 ] })/a ! array:size(.)", "2")]
    [Arguments("jtree(map { 'a': map { 'k': 1 } })/a ! map:keys(.)", "k")]
    [Arguments("(fn($i as xs:integer) { $i + 1 })(jtree([ 4 ])/*)", "5")]
    [Arguments("(fn($i as xs:integer+) { count($i) })(jtree(map { 'a': (1, 2, 3) })/a)", "3")]
    [Arguments("(fn($s as xs:string?) { string-length($s) })(jtree(map { 'a': () })/a)", "0")]
    // A JNode that matches keeps its identity.
    [Arguments("(fn($n as jnode()) { jkey($n) })(jtree(map { 'a': 1 })/a)", "a")]
    [Arguments("(fn($n as node()) { jkey($n) })(jtree(map { 'a': 1 })/a)", "a")]
    // Only the items of the value that fail the type are replaced one level deep.
    [Arguments("(fn($n as item()*) { count($n) })(jtree(map { 'a': (1, 2) })/a)", "1")]
    public async Task Coercion_ReplacesTheJNode(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    // The replacement of a JNode does not hide a count or a type that is wrong.
    [Arguments("(fn($m as map(*)) { map:size($m) })(jtree(map { 'a': (map { }, map { }) })/a)", "XPTY0004")]
    [Arguments("(fn($m as map(*)) { map:size($m) })(jtree(map { 'a': 1 })/a)", "XPTY0004")]
    [Arguments("(fn($i as xs:integer) { $i })(jtree(map { 'a': () })/a)", "XPTY0004")]
    [Arguments("(fn($i as xs:integer) { $i })(jtree(map { 'a': 'x' })/a)", "XPTY0004")]
    public async Task Coercion_Errors(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("xs:integer(jtree(map { 'a': '5' })/a)", "5")]
    [Arguments("jtree(map { 'a': '5' })/a cast as xs:integer", "5")]
    [Arguments("jtree(map { 'a': '5' })/a castable as xs:integer", "true")]
    [Arguments("jtree(map { 'a': 'x' })/a castable as xs:integer", "false")]
    [Arguments("jtree(map { 'a': 5 })/a cast as xs:string", "5")]
    [Arguments("jtree(map { 'a': 5 })/a instance of jnode(a, xs:integer)", "true")]
    [Arguments("boolean(jtree(map { 'a': 0 })/a)", "true")]
    public async Task Casts_UseTheAtomizedValue(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    // XPath 3.1 has no JNode, so the grammar and the coercion are unchanged there.
    [Arguments("string(map { 'a': 1 })", "FOTY0014")]
    public async Task Version31_IsUnchanged(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query, XPathVersion.V31)).IsEqualTo(expected);
    }
}
