namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation;

using System;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Characterization of the compiler over a broad corpus: for each expression the compile outcome (the diagnostic with code, offset,
/// length, and message) and, when it compiles, the rendered result or error of its evaluation. The expected values were recorded on
/// the compiler before its allocation pass and must not change with it.
/// </summary>
public class CompileCorpusCharacterizationTests
{
    private const string Document =
        "<inv xmlns:p=\"urn:p\">"
        + "<line id=\"1\"><item><tax><code>S</code></tax><qty>7</qty></item></line>"
        + "<line id=\"2\"><item><tax><code>Z</code></tax><qty>3</qty></item></line>"
        + "<line id=\"3\"><sub><line id=\"4\"><item><tax><code>S</code></tax></item></line></sub></line>"
        + "<n>5</n><!--c--><?pi t?><p:z>1</p:z>"
        + "</inv>";

    private static readonly XPathQName X = new(string.Empty, "x");
    private static readonly XPathQName Y = new(string.Empty, "y");

    private static XPathStaticContext Statics() =>
        ApiFixture.Builder().WithNamespace("p", "urn:p").WithVariable(X).WithVariable(Y).Build();

    internal static string Outcome(string expression)
    {
        var first = XPathExpression.TryCompile(expression, Statics());
        var second = XPathExpression.TryCompile(expression.AsSpan(), Statics());
        if (!first.Success)
        {
            var d = first.Diagnostic;
            var text = string.Create(
                CultureInfo.InvariantCulture,
                $"static:{d.Code}@{d.Offset}+{d.Length}:{d.Message}"
            );
            return second.Success || second.Diagnostic.Message != d.Message || second.Diagnostic.Offset != d.Offset
                ? "INCONSISTENT " + text
                : text;
        }

        if (!second.Success || second.Expression!.Source != first.Expression!.Source)
        {
            return "INCONSISTENT";
        }

        using var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load(Document)));
        context.Variables.Set(X, XdmItem.FromInteger(2));
        context.Variables.Set(Y, XdmItem.FromString("a"));
        try
        {
            var value = first.Expression.Evaluate(context);
            var again = second.Expression.Evaluate(context);
            var rendered = ApiFixture.Render(value);
            return rendered == ApiFixture.Render(again)
                ? string.Create(CultureInfo.InvariantCulture, $"ok:{value.Count}:{rendered}")
                : "INCONSISTENT " + rendered;
        }
        catch (XPathException failure)
        {
            var d = failure.Diagnostic;
            return string.Create(CultureInfo.InvariantCulture, $"error:{d.Code}@{d.Offset}+{d.Length}");
        }
    }

    [Test]
    [Arguments("/inv/line", "ok:3:S7|Z3|S")]
    [Arguments("/inv/line[2]/item/qty", "ok:1:3")]
    [Arguments("/inv/line[@id = '2']/item/tax/code", "ok:1:Z")]
    [Arguments("//line[item/tax/code = 'S']/@id", "ok:2:1|4")]
    [Arguments("//line[item/qty > 5]", "ok:1:S7")]
    [Arguments("//code", "ok:3:S|Z|S")]
    [Arguments("//@id", "ok:4:1|2|3|4")]
    [Arguments("//line//code", "ok:3:S|Z|S")]
    [Arguments("/inv//code[. = 'Z']", "ok:1:Z")]
    [Arguments("/inv/n", "ok:1:5")]
    [Arguments("/inv/n + 1", "ok:1:6")]
    [Arguments("/inv/n * 2 - 1", "ok:1:9")]
    [Arguments("/inv/n div 2", "ok:1:2.5")]
    [Arguments("/inv/n idiv 2", "ok:1:2")]
    [Arguments("/inv/n mod 3", "ok:1:2")]
    [Arguments("-/inv/n", "ok:1:-5")]
    [Arguments("count(//line)", "ok:1:4")]
    [Arguments("count(/inv/line) > 0", "ok:1:true")]
    [Arguments("sum(//qty)", "ok:1:10")]
    [Arguments("sum(//line/item/qty) > 5", "ok:1:true")]
    [Arguments("string-length(/inv/n) <= 20", "ok:1:true")]
    [Arguments("string(/inv/line[1]/item/tax/code)", "ok:1:S")]
    [Arguments("upper-case(//code[1])", "error:XPTY0004@-1+0")]
    [Arguments("lower-case('ABC')", "ok:1:abc")]
    [Arguments("translate('abcdef', 'abc', 'ABC')", "ok:1:ABCdef")]
    [Arguments("concat(//code[1], '-', //code[2])", "error:XPTY0004@-1+0")]
    [Arguments("contains(//code[1], 'S')", "error:XPTY0004@-1+0")]
    [Arguments("substring('abcdef', 2, 3)", "ok:1:bcd")]
    [Arguments("normalize-space('  a   b ')", "ok:1:a b")]
    [Arguments("not(//line[@id = '9'])", "ok:1:true")]
    [Arguments("boolean(//line)", "ok:1:true")]
    [Arguments("true() and false()", "ok:1:false")]
    [Arguments("true() or false()", "ok:1:true")]
    [Arguments("1 = 1", "ok:1:true")]
    [Arguments("1 != 2", "ok:1:true")]
    [Arguments("1 < 2", "ok:1:true")]
    [Arguments("2 <= 2", "ok:1:true")]
    [Arguments("3 > 2", "ok:1:true")]
    [Arguments("3 >= 4", "ok:1:false")]
    [Arguments("'a' = 'a'", "ok:1:true")]
    [Arguments("'a' lt 'b'", "ok:1:true")]
    [Arguments("1 eq 1", "ok:1:true")]
    [Arguments("1 ne 1", "ok:1:false")]
    [Arguments("(1, 2, 3)", "ok:3:1|2|3")]
    [Arguments("(1 to 5)", "ok:5:1|2|3|4|5")]
    [Arguments("1 to 3", "ok:3:1|2|3")]
    [Arguments("for $i in (1, 2, 3) return $i * 2", "ok:3:2|4|6")]
    [Arguments("for $l in //line return string($l/@id)", "ok:4:1|2|3|4")]
    [Arguments(
        "let $x := 3 return $x",
        "static:XPST0003@4+1:The expression is not valid according to the XPath grammar."
    )]
    [Arguments("some $l in //line satisfies $l/@id = '2'", "ok:1:true")]
    [Arguments("every $l in //line satisfies $l/item", "ok:1:false")]
    [Arguments("if (//line) then 'y' else 'n'", "ok:1:y")]
    [Arguments("if (//zzz) then 1 else 2", "ok:1:2")]
    [Arguments("//line | //sub", "ok:5:S7|Z3|S|S|S")]
    [Arguments("//line union //sub", "ok:5:S7|Z3|S|S|S")]
    [Arguments("//line intersect //line[@id = '1']", "ok:1:S7")]
    [Arguments("//line except //line[@id = '1']", "ok:3:Z3|S|S")]
    [Arguments("/inv/line[1]/following-sibling::line", "ok:2:Z3|S")]
    [Arguments("/inv/line[2]/preceding-sibling::line", "ok:1:S7")]
    [Arguments("//code/ancestor::line", "ok:4:S7|Z3|S|S")]
    [Arguments("//code/parent::tax", "ok:3:S|Z|S")]
    [Arguments("//line[@id = '1']/descendant-or-self::*", "ok:5:S7|S7|S|S|7")]
    [Arguments("/inv/line[last()]", "ok:1:S")]
    [Arguments("/inv/line[position() = 2]", "ok:1:Z3")]
    [Arguments("/inv/line[position() > 1 and position() < 3]", "ok:1:Z3")]
    [Arguments("/inv/line[position() >= 1 and position() <= 2]/@id", "ok:2:1|2")]
    [Arguments("(//line)[2]", "ok:1:Z3")]
    [Arguments("(//line)[last()]/@id", "ok:1:4")]
    [Arguments("//line[1]", "ok:2:S7|S")]
    [Arguments("//line[item][1]", "ok:2:S7|S")]
    [Arguments("//*[self::code]", "ok:3:S|Z|S")]
    [Arguments("//*", "ok:19:S7Z3S51|S7|S7|S|S|7|Z3|Z3|Z|Z|3|S|S|S|S|S|S|5|1")]
    [Arguments("//node()", "ok:28:S7Z3S51|S7|S7|S|S|S|7|7|Z3|Z3|Z|Z|Z|3|3|S|S|S|S|S|S|S|5|5|c|t|1|1")]
    [Arguments("//text()", "ok:7:S|7|Z|3|S|5|1")]
    [Arguments("//comment()", "ok:1:c")]
    [Arguments("//processing-instruction()", "ok:1:t")]
    [Arguments("/", "ok:1:S7Z3S51")]
    [Arguments("/inv/*", "ok:5:S7|Z3|S|5|1")]
    [Arguments("/inv/@*", "ok:0:")]
    [Arguments("//line/@*", "ok:4:1|2|3|4")]
    [Arguments(".", "ok:1:S7Z3S51")]
    [Arguments("..", "ok:0:")]
    [Arguments("//line/..", "ok:2:S7Z3S51|S")]
    [Arguments("//line/.", "ok:4:S7|Z3|S|S")]
    [Arguments("self::node()", "ok:1:S7Z3S51")]
    [Arguments("child::inv", "ok:1:S7Z3S51")]
    [Arguments("/child::inv/child::line", "ok:3:S7|Z3|S")]
    [Arguments("/inv/line/@id/string()", "ok:3:1|2|3")]
    [Arguments("/inv/line/string(@id)", "ok:3:1|2|3")]
    [Arguments("/inv/line/(item | sub)", "ok:3:S7|Z3|S")]
    [Arguments("//(line | sub)", "ok:5:S7|Z3|S|S|S")]
    [Arguments("//line/(item | sub)/*", "ok:6:S|7|Z|3|S|S")]
    [Arguments("//@id | //code", "ok:7:1|S|2|Z|3|4|S")]
    [Arguments("/descendant::line[@id = '4']", "ok:1:S")]
    [Arguments("/inv/descendant::code", "ok:3:S|Z|S")]
    [Arguments("/inv/line[item/tax/code = ('S', 'Z')]", "ok:2:S7|Z3")]
    [Arguments("/inv/line[@id = (1, 4)]", "ok:1:S7")]
    [Arguments("/inv/line[@id = $x]", "ok:1:Z3")]
    [Arguments("/inv/line[$x]", "ok:1:Z3")]
    [Arguments("$x + 1", "ok:1:3")]
    [Arguments("$y", "ok:1:a")]
    [Arguments("$undeclared", "static:XPST0008@1+10:A name is not defined in the static context.")]
    [Arguments(
        "unknown-function(1)",
        "static:XPST0017@0+19:No function matches the name and number of arguments: unknown-function#1."
    )]
    [Arguments("fn:count(//line)", "ok:1:4")]
    [Arguments("xs:integer('5')", "ok:1:5")]
    [Arguments("xs:date('2020-01-01')", "ok:1:Date")]
    [Arguments("'5' cast as xs:integer", "ok:1:5")]
    [Arguments("5 castable as xs:string", "ok:1:true")]
    [Arguments("5 instance of xs:integer", "ok:1:true")]
    [Arguments("//line instance of element()+", "ok:1:true")]
    [Arguments("5 treat as xs:integer", "ok:1:5")]
    [Arguments("//line/item/qty/number(.)", "ok:2:7|3")]
    [Arguments("number('x')", "ok:1:NaN")]
    [Arguments("round(2.5)", "ok:1:XsDecimal")]
    [Arguments("floor(2.5)", "ok:1:XsDecimal")]
    [Arguments("ceiling(2.1)", "ok:1:XsDecimal")]
    [Arguments("abs(-3)", "ok:1:3")]
    [Arguments("max((1, 5, 3))", "ok:1:5")]
    [Arguments("min((1, 5, 3))", "ok:1:1")]
    [Arguments("avg((1, 2, 3))", "ok:1:XsDecimal")]
    [Arguments("distinct-values((1, 1, 2))", "ok:2:1|2")]
    [Arguments("reverse((1, 2, 3))", "ok:3:3|2|1")]
    [Arguments("subsequence((1, 2, 3, 4), 2, 2)", "ok:2:2|3")]
    [Arguments("exists(//line)", "ok:1:true")]
    [Arguments("empty(//zzz)", "ok:1:true")]
    [Arguments("name(/inv)", "ok:1:inv")]
    [Arguments("local-name(/inv/line[1])", "ok:1:line")]
    [Arguments("namespace-uri(/inv)", "ok:1:AnyUri")]
    [Arguments("id('x')", "ok:0:")]
    [Arguments("position()", "ok:1:1")]
    [Arguments("last()", "ok:1:1")]
    [Arguments("position() = 1", "ok:1:true")]
    [Arguments("string-join(//code, ',')", "ok:1:S,Z,S")]
    [Arguments("tokenize('a,b', ',')", "ok:2:a|b")]
    [Arguments("matches('abc', 'b')", "ok:1:true")]
    [Arguments("replace('abc', 'b', 'x')", "ok:1:axc")]
    [Arguments("1 + ", "static:XPST0003@4+0:The expression is not valid according to the XPath grammar.")]
    [Arguments("/inv/line[", "static:XPST0003@10+0:The expression is not valid according to the XPath grammar.")]
    [Arguments("/inv/", "static:XPST0003@5+0:The expression is not valid according to the XPath grammar.")]
    [Arguments("//", "static:XPST0003@2+0:The expression is not valid according to the XPath grammar.")]
    [Arguments("1 +* 2", "static:XPST0003@5+1:The expression is not valid according to the XPath grammar.")]
    [Arguments("(1, 2", "static:XPST0003@5+0:The expression is not valid according to the XPath grammar.")]
    [Arguments("'unterminated", "static:XPST0003@0+13:The expression is not valid according to the XPath grammar.")]
    [Arguments("1 2", "static:XPST0003@2+1:The expression is not valid according to the XPath grammar.")]
    [Arguments("foo bar", "static:XPST0003@4+3:The expression is not valid according to the XPath grammar.")]
    [Arguments("a/b/", "static:XPST0003@4+0:The expression is not valid according to the XPath grammar.")]
    [Arguments("@", "static:XPST0003@1+0:The expression is not valid according to the XPath grammar.")]
    [Arguments("/inv/line[@id =]", "static:XPST0003@15+1:The expression is not valid according to the XPath grammar.")]
    [Arguments("@@id", "static:XPST0003@1+1:The expression is not valid according to the XPath grammar.")]
    [Arguments("$", "static:XPST0003@1+0:The expression is not valid according to the XPath grammar.")]
    [Arguments(
        "for $i in return 1",
        "static:XPST0003@17+1:The expression is not valid according to the XPath grammar."
    )]
    [Arguments("if (1) then 2", "static:XPST0003@13+0:The expression is not valid according to the XPath grammar.")]
    [Arguments("/inv/line[item/tax[code = 'S']]", "ok:1:S7")]
    [Arguments("/inv/line[item[qty > 5][tax]]", "ok:1:S7")]
    [Arguments("//line[not(item)]", "ok:1:S")]
    [Arguments("//line[count(item) = 1]", "ok:3:S7|Z3|S")]
    [Arguments("//line[sub/line[item/tax/code = 'S']]", "ok:1:S")]
    [Arguments("//line[.//line[@id = '4']]", "ok:1:S")]
    [Arguments("//line[ancestor::line]", "ok:1:S")]
    [Arguments("//line[@id = '3']//line[item]", "ok:1:S")]
    [Arguments("/inv/line[item/tax/code = 'Z']/item/qty", "ok:1:3")]
    [Arguments("/inv/line/item/qty[. > 5]", "ok:1:7")]
    [Arguments("/inv/line/item[qty > 5]/tax[code = 'S']", "ok:1:S")]
    [Arguments("/inv/line[1]/item | /inv/line[2]/item", "ok:2:S7|Z3")]
    [Arguments("(/inv/line/@id)[2]", "ok:1:2")]
    [Arguments("1.5 + 2.5", "ok:1:XsDecimal")]
    [Arguments("1e2 + 1", "ok:1:101")]
    [Arguments(".5", "ok:1:XsDecimal")]
    [Arguments("'it''s'", "ok:1:it's")]
    [Arguments("\"say \"\"hi\"\"\"", "ok:1:say \"hi\"")]
    [Arguments("10 div 0", "error:FOAR0001@-1+0")]
    [Arguments("1 idiv 0", "error:FOAR0001@-1+0")]
    [Arguments("xs:integer('x')", "error:FORG0001@-1+0")]
    [Arguments("//line[@id = '1']/item/qty * 2", "ok:1:14")]
    [Arguments("//line[number(@id) = position()]", "ok:3:S7|Z3|S")]
    [Arguments("/inv/line[item/qty > 5]/item/tax/code", "ok:1:S")]
    [Arguments("/inv/line[position() > 10 and position() < 20]/qty", "ok:0:")]
    [Arguments("/inv/ID != ''", "ok:1:false")]
    [Arguments("count(/inv/line) > 0", "ok:1:true")]
    [Arguments("sum(/inv/line/item/qty) > 0", "ok:1:true")]
    [Arguments("/inv/line/item/qty[@currency = 'EUR']", "ok:0:")]
    [Arguments("string-length(/inv/n) <= 20", "ok:1:true")]
    [Arguments("a/b", "ok:0:")]
    [Arguments("a//b", "ok:0:")]
    [Arguments("//a[1]", "ok:0:")]
    [Arguments("//a[@b = 1]", "ok:0:")]
    [Arguments("//@b", "ok:0:")]
    [Arguments("//(a | b)", "ok:0:")]
    [Arguments("a/(b | c)", "ok:0:")]
    [Arguments("//node()[1]", "ok:20:S7Z3S51|S7|S7|S|S|S|7|Z3|Z|Z|Z|3|S|S|S|S|S|S|5|1")]
    [Arguments(
        "//namespace::*",
        "ok:19:urn:p|urn:p|urn:p|urn:p|urn:p|urn:p|urn:p|urn:p|urn:p|urn:p|urn:p|urn:p|urn:p|urn:p|urn:p|urn:p|urn:p|urn:p|urn:p"
    )]
    [Arguments("/inv/line/namespace::*", "ok:3:urn:p|urn:p|urn:p")]
    [Arguments("foo:bar", "static:XPST0081@0+7:A namespace prefix cannot be expanded to a namespace URI.")]
    [Arguments("foo:*", "static:XPST0081@0+5:A namespace prefix cannot be expanded to a namespace URI.")]
    [Arguments("*:line", "ok:0:")]
    [Arguments("//*:line", "ok:4:S7|Z3|S|S")]
    [Arguments("element(line)", "ok:0:")]
    [Arguments("//element(line)", "ok:4:S7|Z3|S|S")]
    [Arguments("//element(*, xs:untyped)", "ok:19:S7Z3S51|S7|S7|S|S|7|Z3|Z3|Z|Z|3|S|S|S|S|S|S|5|1")]
    [Arguments("//attribute(id)", "ok:4:1|2|3|4")]
    [Arguments("//document-node()", "ok:0:")]
    [Arguments("schema-element(foo)", "static:XPST0008@0+19:A name is not defined in the static context.")]
    [Arguments("//line/text()", "ok:0:")]
    [Arguments("//line[@id = '2']/item/tax/code/text()", "ok:1:Z")]
    [Arguments("//p:z", "ok:1:1")]
    [Arguments("/inv/p:z", "ok:1:1")]
    [Arguments("//p:*", "ok:1:1")]
    [Arguments("//Q{urn:p}z", "static:XPST0003@3+1:The expression is not valid according to the XPath grammar.")]
    [Arguments("/inv/p:z + 1", "ok:1:2")]
    [Arguments("//q:z", "static:XPST0081@2+3:A namespace prefix cannot be expanded to a namespace URI.")]
    [Arguments("xs:string(//code[1])", "error:XPTY0004@-1+0")]
    public async Task Compile_Corpus_KeepsTheRecordedOutcome(string expression, string expected) =>
        await Assert.That(Outcome(expression)).IsEqualTo(expected);

    // Many distinct names pass through the compiler, so a name that a cache keeps for an earlier expression is never confused with another.
    [Test]
    public async Task Compile_ManyDistinctNames_ResolveToTheirOwnElement()
    {
        const int count = 700;
        var xml = new StringBuilder("<r>");
        for (var i = 0; i < count; i++)
        {
            _ = xml.Append(CultureInfo.InvariantCulture, $"<n{i}>{i}</n{i}>");
        }

        _ = xml.Append(
            "<aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa>long</aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa>"
        );
        _ = xml.Append("<é-ü.x>u</é-ü.x><N1>upper</N1></r>");
        using var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(ApiFixture.Load(xml.ToString())));

        for (var round = 0; round < 3; round++)
        {
            for (var i = 0; i < count; i++)
            {
                var expression = XPathExpression.Compile(
                    string.Create(CultureInfo.InvariantCulture, $"string(/r/n{i})")
                );
                await Assert
                    .That(ApiFixture.Render(expression.Evaluate(context)))
                    .IsEqualTo(i.ToString(CultureInfo.InvariantCulture));
            }
        }

        var longName = XPathExpression.Compile(
            "string(/r/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa)"
        );
        await Assert.That(ApiFixture.Render(longName.Evaluate(context))).IsEqualTo("long");
        await Assert
            .That(ApiFixture.Render(XPathExpression.Compile("string(/r/é-ü.x)").Evaluate(context)))
            .IsEqualTo("u");
        await Assert
            .That(ApiFixture.Render(XPathExpression.Compile("string(/r/N1)").Evaluate(context)))
            .IsEqualTo("upper");
        await Assert.That(ApiFixture.Render(XPathExpression.Compile("string(/r/n1)").Evaluate(context))).IsEqualTo("1");
    }
}
