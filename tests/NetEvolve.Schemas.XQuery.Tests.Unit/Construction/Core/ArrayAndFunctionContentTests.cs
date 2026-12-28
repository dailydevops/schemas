namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Core;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>Array and function items in the content of node constructors (XQuery 3.1, sections 3.9.1.3 and 3.9.3).</summary>
public class ArrayAndFunctionContentTests
{
    // Element and document content: an array is flattened, a map or function item raises XQTY0105.
    [Test]
    [Arguments("string(<a>{[1, 2, 3]}</a>)", "1 2 3")]
    [Arguments("string(<a>{[1, [2, 3]]}</a>)", "1 2 3")]
    [Arguments("string(<a>{[(1, 2), 3]}</a>)", "1 2 3")]
    [Arguments("string(<a>{[]}</a>)", "")]
    [Arguments("string(<a>{(1, [], 2)}</a>)", "1 2")]
    [Arguments("string(<a>{(<b>x</b>, 1, [2, 3], 'z')}</a>)", "x1 2 3 z")]
    [Arguments("string(<a>{[<b>x</b>, <b>y</b>]}</a>)", "xy")]
    [Arguments("count(<a>{[<b/>, <b/>]}</a>/b)", "2")]
    [Arguments("string(element a { [1, 2, 3] })", "1 2 3")]
    [Arguments("string(element a { [1, [2, 3]] })", "1 2 3")]
    [Arguments("string(element a { [] })", "")]
    [Arguments("string(element a { (<b>x</b>, 1, [2, 3], 'z') })", "x1 2 3 z")]
    [Arguments("string(document { [1, 2, 3] })", "1 2 3")]
    [Arguments("string(document { [1, [2, 3]] })", "1 2 3")]
    [Arguments("string(document { [] })", "")]
    [Arguments("string(document { (<b>x</b>, 1, [2, 3], 'z') })", "x1 2 3 z")]
    public async Task Run31_ArrayInElementOrDocumentContent_IsFlattened(string query, string expected)
    {
        var (value, code) = RunAt(query, XQueryVersion.V31);

        _ = await Assert.That(code).IsEqualTo(string.Empty);
        _ = await Assert.That(value).IsEqualTo(expected);
    }

    [Test]
    [Arguments("<a>{map{}}</a>")]
    [Arguments("<a>{map{'k': 1}}</a>")]
    [Arguments("<a>{function() { 1 }}</a>")]
    [Arguments("<a>{(1, function() { 1 })}</a>")]
    [Arguments("<a>{[function() { 1 }]}</a>")]
    [Arguments("<a>{[1, [map{}]]}</a>")]
    [Arguments("<a>{fn:abs#1}</a>")]
    [Arguments("element a { map{} }")]
    [Arguments("element a { function() { 1 } }")]
    [Arguments("element a { (1, [map{}]) }")]
    [Arguments("document { map{} }")]
    [Arguments("document { function() { 1 } }")]
    [Arguments("document { [1, [function() { 1 }]] }")]
    public async Task Run31_MapOrFunctionInElementOrDocumentContent_RaisesXQTY0105(string query)
    {
        var (_, code) = RunAt(query, XQueryVersion.V31);

        _ = await Assert.That(code).IsEqualTo("XQTY0105");
    }

    [Test]
    [Arguments("<a>{function() { 1 }}</a>")]
    [Arguments("<a>{(1, fn:abs#1)}</a>")]
    [Arguments("element a { function() { 1 } }")]
    [Arguments("document { function() { 1 } }")]
    public async Task Run30_FunctionItemInElementOrDocumentContent_RaisesXQTY0105(string query)
    {
        // XQTY0105 has no owner before 3.1; the check applies from 3.0 on, where function items exist.
        var (_, code) = RunAt(query, XQueryVersion.V30);

        _ = await Assert.That(code).IsEqualTo("XQTY0105");
    }

    // Attribute value templates and the computed attribute, text, comment and processing instruction constructors atomize.
    [Test]
    [Arguments("string(<a b=\"{[1, 2, 3]}\"/>/@b)", "1 2 3")]
    [Arguments("string(<a b=\"{[1, [2, 3]]}\"/>/@b)", "1 2 3")]
    [Arguments("string(<a b=\"{[]}\"/>/@b)", "")]
    [Arguments("string(<a b=\"x{(1, [2, 3])}y\"/>/@b)", "x1 2 3y")]
    [Arguments("string(attribute b { [1, 2, 3] })", "1 2 3")]
    [Arguments("string(attribute b { [1, [2, 3]] })", "1 2 3")]
    [Arguments("string(attribute b { [] })", "")]
    [Arguments("string(text { [1, 2, 3] })", "1 2 3")]
    [Arguments("string(text { [1, [2, 3]] })", "1 2 3")]
    [Arguments("count(text { [] })", "0")]
    [Arguments("string(comment { [1, 2, 3] })", "1 2 3")]
    [Arguments("string(comment { [] })", "")]
    [Arguments("string(processing-instruction p { [1, 2, 3] })", "1 2 3")]
    [Arguments("string(processing-instruction p { [] })", "")]
    [Arguments("string(<a>{[1, 2]}</a>) || string(<b>{[3]}</b>)", "1 23")]
    public async Task Run31_ArrayInAtomizedContent_IsAtomizedByMember(string query, string expected)
    {
        var (value, code) = RunAt(query, XQueryVersion.V31);

        _ = await Assert.That(code).IsEqualTo(string.Empty);
        _ = await Assert.That(value).IsEqualTo(expected);
    }

    [Test]
    [Arguments("<a b=\"{map{}}\"/>")]
    [Arguments("<a b=\"{function() { 1 }}\"/>")]
    [Arguments("attribute b { map{} }")]
    [Arguments("attribute b { function() { 1 } }")]
    [Arguments("attribute b { [map{}] }")]
    [Arguments("text { map{} }")]
    [Arguments("text { function() { 1 } }")]
    [Arguments("comment { map{} }")]
    [Arguments("comment { function() { 1 } }")]
    [Arguments("processing-instruction p { map{} }")]
    [Arguments("processing-instruction p { function() { 1 } }")]
    public async Task Run31_MapOrFunctionInAtomizedContent_RaisesFOTY0013(string query)
    {
        // These constructors atomize their content, and atomizing a function item is FOTY0013 (XPath 3.1, section 2.4.2);
        // XQTY0105 is raised for the content sequence of an element or document constructor only.
        var (_, code) = RunAt(query, XQueryVersion.V31);

        _ = await Assert.That(code).IsEqualTo("FOTY0013");
    }

    // Under 1.0 and 3.0 the array syntax stays a syntax error, and the content rules are unchanged.
    [Test]
    [Arguments("<a>{[1, 2]}</a>", XQueryVersion.V10)]
    [Arguments("<a>{[1, 2]}</a>", XQueryVersion.V30)]
    [Arguments("element a { [1, 2] }", XQueryVersion.V10)]
    [Arguments("element a { [1, 2] }", XQueryVersion.V30)]
    [Arguments("document { [1, 2] }", XQueryVersion.V30)]
    public async Task RunAt_ArrayInContentBeforeV31_RaisesXPST0003(string query, XQueryVersion level)
    {
        var (_, code) = RunAt(query, level);

        _ = await Assert.That(code).IsEqualTo("XPST0003");
    }

    [Test]
    [Arguments(XQueryVersion.V10)]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task RunAt_AtomicAndNodeContent_IsUnchangedAtEveryLevel(XQueryVersion level)
    {
        var (value, code) = RunAt("string(<a>{(<b>x</b>, 1, 2, 'z')}</a>)", level);

        _ = await Assert.That(code).IsEqualTo(string.Empty);
        _ = await Assert.That(value).IsEqualTo("x1 2 z");
    }

    private static (string Value, string Code) RunAt(string query, XQueryVersion level)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: level);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }
}
