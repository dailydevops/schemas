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
/// <c>fn:generate-id</c> and <c>fn:has-children</c> on JNodes (XPath 4.0; qt4cg/qtspecs commit f0c99407, 2026-12-15), on synthetic maps and arrays.
/// </summary>
public class JNodeIdentityFunctionTests
{
    private static string Run(string query)
    {
        if (!XPathParser.TryParse(query.AsSpan(), XPathVersion.V40, out var syntax, out var diagnostic))
        {
            throw new InvalidOperationException($"'{query}' does not parse: {diagnostic.Code}");
        }

        var builder = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V40)
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .WithNamespace("map", "http://www.w3.org/2005/xpath-functions/map")
            .WithNamespace("array", "http://www.w3.org/2005/xpath-functions/array")
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema");
        if (
            !ExpressionCompiler.TryCompile(
                syntax!,
                query,
                builder.Build(),
                XPathEngine.CreateRegistry(XPathEngine.AllSlots),
                out var compiled,
                out diagnostic
            )
        )
        {
            throw new InvalidOperationException($"'{query}' does not compile: {diagnostic.Code}");
        }

        using var context = new XPathEvaluationContext();
        return Delta3Harness.Show(compiled!.Evaluate(context));
    }

    private static string Code(string query)
    {
        try
        {
            _ = Run(query);
            return string.Empty;
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }

    [Test]
    // The ids of JNodes are ASCII letters and digits that start with a letter.
    [Arguments("jtree([]) => generate-id() => matches('^[A-Za-z][A-Za-z0-9]*$')", "true")]
    [Arguments("jtree({}) => generate-id() => matches('^[A-Za-z][A-Za-z0-9]*$')", "true")]
    [Arguments("jtree({'abc\"d':2})/* => generate-id() => matches('^[A-Za-z][A-Za-z0-9]*$')", "true")]
    [Arguments("jtree([ 1, 2 ])/* ! generate-id() => string-join() => matches('^[A-Za-z0-9]+$')", "true")]
    // The ids of different JNodes differ.
    [Arguments("jtree({'a':1, 'b':2})/* =!> generate-id() => distinct-values() => count()", "2")]
    [Arguments("jtree([1, 2, 3])/* =!> generate-id() => distinct-values() => count()", "3")]
    [Arguments("jtree({2025:2, xs:gYear('2025'):2})/* =!> generate-id() => distinct-values() => count()", "2")]
    [Arguments("let $t := jtree({'a':1, 'b':{'a':2}}) return generate-id($t/a) ne generate-id($t/b/a)", "true")]
    [Arguments(
        "let $d := jtree({ 'b': ({ 'c': 1 }, { 'c': 2 }) }) return generate-id($d/b/*[1]/c) ne generate-id($d/b/*[2]/c)",
        "true"
    )]
    // The ids of two trees differ, also for equal content.
    [Arguments(
        "let $in := {'a':1, 'b':2}, $in2 := map:put($in, 'c', 3) return generate-id(jtree($in)/a) eq generate-id(jtree($in2)/a)",
        "false"
    )]
    [Arguments("generate-id(jtree({'a':1})) eq generate-id(jtree({'a':1}))", "false")]
    // The same node has the same id, however it is reached.
    [Arguments(
        "let $t := jtree({'a':1, 'b':2}) return generate-id($t/b) eq generate-id($t/a/following-sibling::*[1])",
        "true"
    )]
    [Arguments(
        "let $in := jtree({'a':1, 'b':2, 'c': [1, 2, 3, {'d':4}]}) return generate-id($in) eq generate-id(root($in//d))",
        "true"
    )]
    [Arguments(
        "let $in := jtree({'a':1, 'b':2, 'c': [1, 2, 3, {'b':4}]}) return generate-id($in/b) ne generate-id($in/c//b)",
        "true"
    )]
    // The id of a JNode never equals the id of an XNode.
    [Arguments("generate-id(jtree([])) eq generate-id(parse-xml('<r/>'))", "false")]
    // The context item, and the empty sequence.
    [Arguments("jtree({'a':1})/a ! generate-id() => matches('^[A-Za-z][A-Za-z0-9]*$')", "true")]
    [Arguments("jtree({'a':1})/a ! (generate-id() eq generate-id(.))", "true")]
    [Arguments("generate-id(())", "")]
    public async Task GenerateId_OnJNodes(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    // A JNode has children when its value is an array with a member, a map with an entry, or a sequence of two or more items.
    [Arguments("jtree([ 1, 2, 3 ]) => has-children()", "true")]
    [Arguments("jtree([]) => has-children()", "false")]
    [Arguments("jtree([23]) => has-children()", "true")]
    [Arguments("jtree([23, ()])/*[2] => has-children()", "false")]
    [Arguments("jtree([23, [6,7,8]])/*[2] => has-children()", "true")]
    [Arguments("{'a':1, 'b':2} => jtree() => has-children()", "true")]
    [Arguments("jtree({}) => has-children()", "false")]
    [Arguments("{'a':1, 'b':2}/b => has-children()", "false")]
    [Arguments("{'a':1, 'b':[2]}/b => has-children()", "true")]
    [Arguments("{'a':1, 'b':(4,5,6)}/b => has-children()", "true")]
    // The context item.
    [Arguments("jtree([ 1 ]) ! has-children()", "true")]
    [Arguments("jtree([ 1 ])/* ! has-children()", "false")]
    // An XNode keeps its behavior.
    [Arguments("parse-xml('<r><c/></r>')/r => has-children()", "true")]
    [Arguments("parse-xml('<r/>')/r => has-children()", "false")]
    public async Task HasChildren_OnJNodes(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    // The node of the item axis has an id of its own, and an empty context value is the empty sequence.
    [Arguments("let $t := jtree([ 1 ]) return generate-id($t/item::*) ne generate-id($t/*)", "true")]
    [Arguments("() ! generate-id()", "")]
    [Arguments("() ! has-children()", "")]
    public async Task IdentityFunctions_OnTheItemAxisAndAnEmptyContext(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("1 ! generate-id()", "XPTY0004")]
    [Arguments("1 ! has-children()", "XPTY0004")]
    [Arguments("generate-id()", "XPDY0002")]
    [Arguments("has-children()", "XPDY0002")]
    [Arguments("generate-id((1, 2)[1])", "XPTY0004")]
    [Arguments("has-children(map { })", "XPTY0004")]
    public async Task IdentityFunctions_Errors(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query)).IsEqualTo(expected);
    }
}
