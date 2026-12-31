namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Update;

using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

/// <summary><c>fn:update</c> (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407).</summary>
public class UpdateFunctionTests
{
    [Test]
    [Arguments("update({'t': 'x', 'draft': true()}, fn { .//draft }, {'delete': ()})", """{"t":"x"}""")]
    [Arguments(
        "update(['a', 'd', 'b'], fn { *[. = 'd'] }, {'delete': (), 'insert-after': ['f']})",
        """["a","f","b"]"""
    )]
    [Arguments(
        "update({'price': 39}, fn { .//price }, {'rename': 'cost', 'replace-value': fn { . * 2 }})",
        """{"cost":78}"""
    )]
    [Arguments("update({'a': 1, 'b': 2}, fn { * }, {'rename': fn { upper-case(jkey()) }})", """{"A":1,"B":2}""")]
    [Arguments("update(['a b'], fn { * }, {'replace': ['a', 'b']})", """["a","b"]""")]
    [Arguments("update(['a b'], fn { * }, {'replace-value': ['a', 'b']})", """[["a","b"]]""")]
    [Arguments("update({'n': 1}, fn { .//n }, {'replace': {'f': 2, 'l': 3}})", """{"f":2,"l":3}""")]
    [Arguments("update({'n': {'n': {'n': 1}}}, fn { .//n }, {'rename': 'd'})", """{"d":{"d":{"d":1}}}""")]
    [Arguments(
        "update([1, 2], fn { *[1] }, {'replace': update(jtree({'b': [3]})/b, fn { * }, {'replace-value': 4})})",
        "[[4],2]"
    )]
    public async Task Update_MapsAndArrays(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Json(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(
        "<item><price cur='EUR'>39</price></item>",
        "*/price",
        "{'replace-value': fn { . * 2 }, 'insert-after': parse-xml('<currency>EUR</currency>')}",
        "<item><price cur=\"EUR\">78</price><currency>EUR</currency></item>"
    )]
    [Arguments("<b draft='true'><t>x</t></b>", ".//@draft", "{'delete': ()}", "<b><t>x</t></b>")]
    [Arguments(
        "<b><book id='1'><t/></book></b>",
        ".//book",
        "{'replace-value': 'Y'}",
        "<b><book id=\"1\">Y</book></b>"
    )]
    [Arguments("<e days=''/>", ".//@days", "{'replace-value': ('Mon', 'Tue')}", "<e days=\"Mon Tue\"/>")]
    [Arguments("<n><last/></n>", ".//last", "{'insert-before': parse-xml('<first/>')}", "<n><first/><last/></n>")]
    [Arguments("<p><p/></p>", ".//p", "{'rename': QName('', 's')}", "<s><s/></s>")]
    [Arguments("<a b='1'/>", ".//@b", "{'rename': QName('urn:x', 'x:b')}", "<a xmlns:x=\"urn:x\" x:b=\"1\"/>")]
    [Arguments(
        "<p:a xmlns:p='u1'><p:b/></p:a>",
        ".//*:b",
        "{'rename': QName('u2', 'p:b')}",
        "<p:a xmlns:p=\"u1\"><p:b xmlns:p=\"u2\"/></p:a>"
    )]
    [Arguments("<a><d/><n/></a>", "*/(d | n)", "{'replace': fn { if (self::d) { parse-xml('<f/>') } }}", "<a><f/></a>")]
    [Arguments(
        "<g xmlns:p='u'><p:l/></g>",
        "g",
        "{'rename': QName('v', 'm')}",
        "<m xmlns:p=\"u\" xmlns=\"v\"><p:l xmlns=\"\"/></m>"
    )]
    [Arguments(
        "<r><a xmlns='u'><p:b xmlns='' xmlns:p='q'/></a><c/></r>",
        "*/c",
        "{'delete': ()}",
        "<r><a xmlns=\"u\"><p:b xmlns:p=\"q\" xmlns=\"\"/></a></r>"
    )]
    [Arguments("<a>x<b/>y</a>", ".//b", "{'delete': ()}", "<a>xy</a>")]
    [Arguments("<a><b>t</b></a>", ".//text()", "{'replace-value': ''}", "<a><b/></a>")]
    public async Task Update_XmlNodes(
        string xml,
        string select,
        string actions,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(xml);
        var query = $"serialize(update(parse-xml(\"{xml}\"), fn {{ {select} }}, {actions}))";

        await Assert.That(Text(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(
        "update(parse-xml('<a><?pi v?></a>'), fn { .//processing-instruction() }, {'replace-value': ' y'})//processing-instruction() ! string()",
        " y"
    )]
    [Arguments(
        "update(parse-xml('<a xmlns:p=\"u\"><b/></a>'), fn { .//b }, {'replace': parse-xml('<c/>')})//c => in-scope-prefixes() => sort() => string-join(' ')",
        "p xml"
    )]
    [Arguments(
        "update(parse-xml('<a><b xml:id=\"x\"/></a>'), fn { .//@xml:id }, {'replace-value': 'y'}) ! id('y') ! name()",
        "b"
    )]
    [Arguments(
        "update(parse-xml('<a xml:base=\"sub/\"><b/></a>', {'base-uri': 'http://example.com/doc.xml'})/a, fn { b }, {'rename': QName('', 'c')})/c => base-uri() => string()",
        "http://example.com/sub/"
    )]
    [Arguments(
        "serialize(update(jtree(parse-xml('<a><b/></a>')), fn { .//b }, {'delete': ()}) ! jvalue())",
        "<a><b/></a>"
    )]
    public async Task Update_NodeProperties(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Text(query)).IsEqualTo(expected);
    }

    [Test]
    public async Task Update_LeavesTheSuppliedTreeUnchanged(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string Query =
            "let $d := parse-xml('<a><b/></a>') return (serialize(update($d, fn { .//b }, {'delete': ()})), serialize($d))";

        await Assert.That(Text(Query)).IsEqualTo("<a/>|<a><b/></a>");
    }

    [Test]
    public async Task Update_JNodeKeepsItsKey(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string Query =
            "let $b := jtree({'book': {'year': 1987}})/book return update($b, fn { ./year }, {'replace-value': 1988}) ! (jkey(), jvalue()?year)";

        await Assert.That(Text(Query)).IsEqualTo("book|1988");
    }

    [Test]
    public async Task Update_DeeplyNestedSelection_DoesNotRecurse(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var xml = new StringBuilder().Insert(0, "<a>", 200).Append("<b/>");
        for (var i = 0; i < 200; i++)
        {
            _ = xml.Append("</a>");
        }

        var query = $"count(update(parse-xml('{xml}'), fn {{ .//* }}, {{'rename': QName('', 'c')}})//c)";

        await Assert.That(Text(query)).IsEqualTo("201");
    }

    [Test]
    [Arguments("update({'a': 1}, fn { . }, {'delete': ()})", "FOUP0003")]
    [Arguments("update(parse-xml('<a><b/></a>')/a/b, fn { .. }, {'delete': ()})", "FOUP0003")]
    [Arguments("update({'x': parse-xml('<e><b/></e>')/e}, fn { ?x/b }, {'delete': ()})", "FOUP0003")]
    [Arguments("update({'a': 1}, fn { 1 }, {'delete': ()})", "XPTY0004")]
    [Arguments("update(1, fn { . }, {'delete': ()})", "XPTY0004")]
    [Arguments("update({'a': 1}, fn { .//a }, {'remove': ()})", "XPTY0004")]
    [Arguments("update({'a': 1}, fn { .//a }, {'rename': ['b']})", "XPTY0004")]
    [Arguments("update({'a': 1}, fn { () }, {})", "FOUP0004")]
    [Arguments("update({'a': 1}, fn { () }, {'delete': (), 'rename': 'b'})", "FOUP0004")]
    [Arguments("update({'a': 1}, fn { .//a }, {'delete': 1})", "FOUP0004")]
    [Arguments("update({'a': 1, 'b': 2}, fn { .//b }, {'rename': 'a'})", "FOUP0004")]
    [Arguments("update([1], fn { * }, {'replace': jtree((8, 9))/*})", "FOUP0004")]
    [Arguments("update([1], fn { * }, {'rename': 2})", "FOUP0004")]
    [Arguments("update({'a': 1}, fn { .//a }, {'rename': fn { . }})", "XPTY0004")]
    [Arguments(
        "update(parse-xml('<a><?pi v?></a>'), fn { .//processing-instruction() }, {'rename': QName('', 'XML')})",
        "FOUP0004"
    )]
    [Arguments("update(parse-xml('<a><b/></a>'), fn { .//b }, {'replace': (1, 2)})", "FOUP0004")]
    [Arguments("update(parse-xml('<a b=\"1\" c=\"2\"/>'), fn { .//@c }, {'rename': QName('', 'b')})", "FOUP0004")]
    [Arguments("update(parse-xml('<a><!--c--></a>'), fn { .//comment() }, {'replace-value': 'x--'})", "FOUP0004")]
    [Arguments(
        "update(parse-xml('<a><?pi v?></a>'), fn { .//processing-instruction() }, {'rename': QName('u', 'x:t')})",
        "FOUP0004"
    )]
    [Arguments("update(parse-xml('<a><b/></a>'), fn { .//b }, {'rename': QName('urn:x', 'xml:c')})", "FOUP0004")]
    [Arguments("update((), fn { . }, {'delete': ()})", "XPTY0004")]
    [Arguments("update({'a': 1}, fn { .//a }, parse-xml('<a/>'))", "XPTY0004")]
    [Arguments("update({'a': 1}, fn { .//a }, {1: 'x'})", "XPTY0004")]
    [Arguments("update(parse-xml('<a/>'), fn { 1 }, {'delete': ()})", "XPTY0004")]
    [Arguments("update(parse-xml('<a/>'), fn { jtree({'k': 1}) }, {'delete': ()})", "FOUP0003")]
    [Arguments("update(parse-xml('<a/>'), fn { . }, {'delete': ()})", "FOUP0003")]
    [Arguments(
        "update(parse-xml('<a><b/></a>'), fn { .//b }, {'insert-after': parse-xml('<c x=\"1\"/>')/c/@x})",
        "FOUP0004"
    )]
    [Arguments("update(parse-xml('<a><b/></a>'), fn { .//b }, {'rename': 'c'})", "XPTY0004")]
    [Arguments("update(parse-xml('<a><!--c--></a>'), fn { .//comment() }, {'rename': QName('', 'c')})", "FOUP0004")]
    [Arguments(
        "update(parse-xml('<a><?pi v?></a>'), fn { .//processing-instruction() }, {'replace-value': 'x?>y'})",
        "FOUP0004"
    )]
    [Arguments("update([1], fn { * }, {'insert-after': parse-xml('<c/>')/c})", "FOUP0004")]
    public async Task Update_Errors(string query, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var failure = Assert.Throws<XPathException>(() => _ = Text(query));

        await Assert.That(failure.Diagnostic.Code).IsEqualTo(code);
    }

    [Test]
    [Arguments("update([1], fn { * }, {'insert-after': jtree([7, 8])})", """[1,7,8]""")]
    public async Task Update_JNodeContributions(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Json(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("<a><b/></a>", "<a><b/></a>")]
    [Arguments("<a x='1'><b y='2'/></a>", "<a x=\"1\"><b y=\"2\"/></a>")]
    public async Task Update_NothingSelected_CopiesTheTree(
        string xml,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(xml);

        var query = $"serialize(update(parse-xml(\"{xml}\"), fn {{ () }}, {{'delete': ()}}))";

        await Assert.That(Text(query)).IsEqualTo(expected);
    }

    [Test]
    public async Task Update_NothingSelected_ExceedsTheSequenceSize(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var context = new XPathEvaluationContext { Limits = XPathLimits.Default.WithMaxSequenceSize(3) };
        var expression = Compile("update(parse-xml('<a><b/><b/><b/><b/></a>'), fn { () }, {'delete': ()})");

        var failure = Assert.Throws<XPathException>(() => _ = expression.Evaluate(context));

        await Assert.That(failure.Diagnostic.Code).EndsWith(XPathLimitErrors.SequenceSizeExceeded.LocalName);
    }

    [Test]
    public async Task Update_ConstructedTreeExceedsTheSequenceSize(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var context = new XPathEvaluationContext { Limits = XPathLimits.Default.WithMaxSequenceSize(4) };
        var expression = Compile(
            "update(parse-xml('<a><b/><b/><b/><b/><b/></a>'), fn { (.//b)[1] }, {'rename': QName('', 'c')})"
        );

        var failure = Assert.Throws<XPathException>(() => _ = expression.Evaluate(context));

        await Assert.That(failure.Diagnostic.Code).EndsWith(XPathLimitErrors.SequenceSizeExceeded.LocalName);
    }

    [Test]
    public async Task Update_ConstructedTreeExceedsTheWorkBudget(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var context = new XPathEvaluationContext { WorkBudget = new XPathWorkBudget(22) };
        var expression = Compile(
            "update(parse-xml('<a><b/><b/><b/><b/><b/></a>'), fn { (.//b)[1] }, {'rename': QName('', 'c')})"
        );

        var failure = Assert.Throws<XPathException>(() => _ = expression.Evaluate(context));

        await Assert.That(failure.Diagnostic.Code).EndsWith(XPathLimitErrors.WorkBudgetExceeded.LocalName);
    }

    [Test]
    public async Task Update_SequenceValuedMember_KeepsItsItems(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string Query = "update({'a': (1, 2)}, fn { .//a }, {'rename': 'b'}) ! jvalue()?b";

        await Assert.That(Text(Query)).IsEqualTo("1|2");
    }

    [Test]
    public async Task Update_ChargesTheWorkBudget(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var context = new XPathEvaluationContext { WorkBudget = new XPathWorkBudget(5) };
        var expression = Compile("update([1, 2, 3, 4, 5, 6, 7, 8], fn { * }, {'delete': ()})");

        var failure = Assert.Throws<XPathException>(() => _ = expression.Evaluate(context));

        await Assert.That(failure.Diagnostic.Code).EndsWith(XPathLimitErrors.WorkBudgetExceeded.LocalName);
    }

    [Test]
    public async Task Update_NothingSelected_ChargesTheWorkBudget(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var context = new XPathEvaluationContext { WorkBudget = new XPathWorkBudget(5) };
        var expression = Compile("update(parse-xml('<a><b/><b/><b/><b/><b/><b/></a>'), fn { () }, {'delete': ()})");

        var failure = Assert.Throws<XPathException>(() => _ = expression.Evaluate(context));

        await Assert.That(failure.Diagnostic.Code).EndsWith(XPathLimitErrors.WorkBudgetExceeded.LocalName);
    }

    [Test]
    public async Task Registry_ResolvesInXPath40Only(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Delta3Harness.TryResolve("update", 3, out _, XPathVersion.V31)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve("update", 3, out _, XPathVersion.V40)).IsTrue();
    }

    private static string Json(string query) => Text($"serialize({query}, {{'method': 'json'}})");

    private static string Text(string query)
    {
        using var context = new XPathEvaluationContext();
        return Delta3Harness.Show(Compile(query).Evaluate(context));
    }

    private static CompiledExpression Compile(string query)
    {
        _ = XPathParser.TryParse(query.AsSpan(), XPathVersion.V40, out var syntax, out var diagnostic);
        CompiledExpression? compiled = null;
        if (syntax is not null)
        {
            _ = ExpressionCompiler.TryCompile(
                syntax,
                query,
                XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V40).Build(),
                XPathEngine.CreateRegistry(XPathEngine.AllSlots),
                out compiled,
                out diagnostic
            );
        }

        return compiled ?? throw new InvalidOperationException($"'{query}' does not compile: {diagnostic.Code}");
    }
}
