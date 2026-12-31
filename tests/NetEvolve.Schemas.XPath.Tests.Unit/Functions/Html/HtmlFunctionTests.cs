namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Html;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

/// <summary><c>fn:parse-html</c> and <c>fn:html-doc</c> (Functions and Operators 4.0, draft).</summary>
public class HtmlFunctionTests
{
    private const string Uri = "http://example.com/dir/t.html";

    // The pre-order dump of the content of body: <name@depth> for an element (depth 1 is a child of body), "text", and <!--comment-->.
    private const string Dump =
        "string-join(//*:body/descendant::node() ! (if (. instance of element()) then '<' || local-name() || '@' || (count(ancestor::*) - 1) || '>' else if (. instance of comment()) then '<!--' || . || '-->' else '\"' || . || '\"'), ' ')";

    private static string Run(string expression, DocumentsHarness.FakeResolver? resolver = null) =>
        DocumentsHarness.Run(expression, resolver, version: XPathVersion.V40);

    private static string Literal(string html)
    {
        ArgumentNullException.ThrowIfNull(html);

        return "'" + html.Replace("'", "''", StringComparison.Ordinal) + "'";
    }

    // The dump of the body of the document that a string parses to; the document type declaration is given, so the parse is clean.
    private static string BodyOf(string html) =>
        Run(
            $"parse-html({Literal("<!DOCTYPE html>" + html)}) ! ({Dump.Replace("//*:body", "*:html/*:body", StringComparison.Ordinal)})"
        );

    [Test]
    [Arguments("parse-html")]
    [Arguments("html-doc")]
    public async Task Functions_AreUnknownBeforeXPath40(string name, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(DocumentsHarness.Run($"{name}('a')", version: XPathVersion.V31)).IsEqualTo("error:XPST0017");
    }

    [Test]
    [Arguments("parse-html(())")]
    [Arguments("html-doc(())")]
    [Arguments("html-doc((), map{})")]
    public async Task EmptyInput_IsTheEmptySequence(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments("parse-html('')")]
    [Arguments("parse-html(xs:hexBinary(''))")]
    [Arguments("parse-html(xs:base64Binary(''))")]
    [Arguments("parse-html('<!DOCTYPE html>', map{'fail-on-error': true()})")]
    public async Task EmptyDocument_HasTheImpliedStructure(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var actual = Run(
            $"{expression} ! (count(/*) || ':' || name(/*) || ':' || string-join(/*/*/local-name(), ',') || ':' || namespace-uri(/*))"
        );

        await Assert.That(actual).IsEqualTo("1:html:head,body:http://www.w3.org/1999/xhtml");
    }

    [Test]
    public async Task Elements_AllLiveInTheXhtmlNamespace(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var actual = Run(
            "parse-html('<p>Hello <b>web</b>!</p>') ! string(every(//*, fn { namespace-uri() = 'http://www.w3.org/1999/xhtml' }))"
        );

        await Assert.That(actual).IsEqualTo("true");
    }

    // The expected trees are those of the HTML parsing algorithm as a browser builds them.
    [Test]
    [Arguments("<p>a", "<p@1> \"a\"")]
    [Arguments("<p>a<p>b", "<p@1> \"a\" <p@1> \"b\"")]
    [Arguments("<ul><li>a<li>b</ul>", "<ul@1> <li@2> \"a\" <li@2> \"b\"")]
    [Arguments("<br>x<img src=a>", "<br@1> \"x\" <img@1>")]
    [Arguments("<b>1<p>2</b>3</p>", "<b@1> \"1\" <p@1> <b@2> \"2\" \"3\"")]
    [Arguments("<table><tr><td>a<td>b</table>", "<table@1> <tbody@2> <tr@3> <td@4> \"a\" <td@4> \"b\"")]
    [Arguments("<table>x<tr><td>y</table>", "\"x\" <table@1> <tbody@2> <tr@3> <td@4> \"y\"")]
    [Arguments(
        "x<script>if (a<b) x=\"</p>\"</script><p>after",
        "\"x\" <script@1> \"if (a<b) x=\"</p>\"\" <p@1> \"after\""
    )]
    [Arguments("<textarea>\n<p>x</textarea>", "<textarea@1> \"<p>x\"")]
    [Arguments("<!--x--><p>y", "<p@1> \"y\"")]
    [Arguments("<p>a</p></body></html>b", "<p@1> \"a\" \"b\"")]
    [Arguments("<h1>a<h2>b", "<h1@1> \"a\" <h2@1> \"b\"")]
    [Arguments("<a>1<a>2", "<a@1> \"1\" <a@1> \"2\"")]
    [Arguments("<p><table><tr><td>x</table>", "<p@1> <table@1> <tbody@2> <tr@3> <td@4> \"x\"")]
    [Arguments("<select><option>a<option>b</select>", "<select@1> <option@2> \"a\" <option@2> \"b\"")]
    [Arguments("x<template><p>Smile</template>", "\"x\" <template@1> <p@2> \"Smile\"")]
    [Arguments("<dl><dt>a<dd>b<dt>c</dl>", "<dl@1> <dt@2> \"a\" <dd@2> \"b\" <dt@2> \"c\"")]
    [Arguments("<div><span>1</div>2", "<div@1> <span@2> \"1\" \"2\"")]
    [Arguments(
        "<table><td>1<td>2<tr><td>3</table>",
        "<table@1> <tbody@2> <tr@3> <td@4> \"1\" <td@4> \"2\" <tr@3> <td@4> \"3\""
    )]
    [Arguments("<b><i>1</b>2</i>3", "<b@1> <i@2> \"1\" <i@1> \"2\" \"3\"")]
    [Arguments("<p>a<div>b</div>", "<p@1> \"a\" <div@1> \"b\"")]
    [Arguments("<form><form>x</form>", "<form@1> \"x\"")]
    [Arguments("<ol><li><ol><li>a</ol><li>b</ol>", "<ol@1> <li@2> <ol@3> <li@4> \"a\" <li@2> \"b\"")]
    [Arguments("<table><caption>c<tr><td>d</table>", "<table@1> <caption@2> \"c\" <tbody@2> <tr@3> <td@4> \"d\"")]
    [Arguments("<button><button>x", "<button@1> <button@1> \"x\"")]
    [Arguments("<p>a<hr>b", "<p@1> \"a\" <hr@1> \"b\"")]
    [Arguments("<em>a<div>b</em>c</div>", "<em@1> \"a\" <div@1> <em@2> \"b\" \"c\"")]
    [Arguments("x<!-- a -- b -->y", "\"x\" <!-- a - - b --> \"y\"")]
    [Arguments("<ruby>a<rt>b<rp>c</ruby>", "<ruby@1> \"a\" <rt@2> \"b\" <rp@2> \"c\"")]
    [Arguments(
        "<table><tr><td><table><tr><td>in</table>out</table>",
        "<table@1> <tbody@2> <tr@3> <td@4> <table@5> <tbody@6> <tr@7> <td@8> \"in\" \"out\""
    )]
    [Arguments("<noscript><p>x</noscript>", "<p@1> \"x\"")]
    [Arguments("<img/><br/>x</br>", "<img@1> <br@1> \"x\" <br@1>")]
    [Arguments("<p>a</br>b", "<p@1> \"a\" <br@2> \"b\"")]
    [Arguments("<select><i>a</i><option>b</select>", "<select@1> <i@2> \"a\" <option@2> \"b\"")]
    [Arguments("<svg><desc></p>x</desc></svg>", "<svg@1> <desc@2> <p@3> \"x\"")]
    [Arguments("<math><mi>x</mi><p>y</p></math>", "<math@1> <mi@2> \"x\" <p@1> \"y\"")]
    [Arguments("<p><select><pre>x", "<p@1> <select@2> <pre@3> \"x\"")]
    [Arguments("<a href=x>1<table><tr><td>2</table>", "<a@1> \"1\" <table@2> <tbody@3> <tr@4> <td@5> \"2\"")]
    [Arguments("<b>1<table><tr><td>2</td></tr></table>3", "<b@1> \"1\" <table@2> <tbody@3> <tr@4> <td@5> \"2\" \"3\"")]
    [Arguments("<nobr>1<nobr>2", "<nobr@1> \"1\" <nobr@1> \"2\"")]
    [Arguments("<ul><li>a<ul><li>b</ul><li>c</ul>", "<ul@1> <li@2> \"a\" <ul@3> <li@4> \"b\" <li@2> \"c\"")]
    [Arguments(
        "<svg><foreignObject><dd>a<dd>b</foreignObject></svg>",
        "<svg@1> <foreignObject@2> <dd@3> \"a\" <dd@3> \"b\""
    )]
    public async Task Tree_FollowsTheHtmlParsingAlgorithm(
        string html,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BodyOf(html)).IsEqualTo(expected);
    }

    private const string FullDump =
        "string-join(*:html/descendant::node() ! (if (. instance of element()) then '<' || local-name() || '@' || (count(ancestor::*) - 1) || (if (namespace-uri() = 'http://www.w3.org/2000/svg') then '/svg' else if (namespace-uri() = 'http://www.w3.org/1998/Math/MathML') then '/math' else '') || (if (@*) then '[' || string-join(@* ! (name() || '=' || .), ',') || ']' else '') || '>' else if (. instance of comment()) then '<!--' || . || '-->' else '\"' || . || '\"'), ' ')";

    [Test]
    [MethodDataSource(typeof(HtmlBrowserCases), nameof(HtmlBrowserCases.All))]
    public async Task Tree_MatchesTheTreeOfABrowser(string html, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"parse-html({Literal("<!DOCTYPE html>" + html)}) ! {FullDump}")).IsEqualTo(expected);
    }

    [Test]
    [MethodDataSource(typeof(HtmlBrowserCases), nameof(HtmlBrowserCases.Raw))]
    public async Task Tree_WithoutADocumentType_MatchesTheTreeOfABrowser(
        string html,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"parse-html({Literal(html)}) ! {FullDump}")).IsEqualTo(expected);
    }

    [Test]
    [Arguments("<title>t</title", "<head@0> <title@1> \"t</title\" <body@0>")]
    [Arguments("<textarea>q</textarea", "<head@0> <body@0> <textarea@1> \"q</textarea\"")]
    [Arguments("<!--c-", "<head@0> <body@0>")]
    [Arguments("<!--c--", "<head@0> <body@0>")]
    [Arguments("<!--c--!", "<head@0> <body@0>")]
    public async Task InputThatEndsInsideARawTextOrAComment_KeepsOnlyWhatIsData(
        string html,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"parse-html({Literal(html)}) ! {FullDump}")).IsEqualTo(expected);
    }

    private static string Hex(string latin1) => Convert.ToHexString(System.Text.Encoding.Latin1.GetBytes(latin1));

    private static string BodyDump(string octets) =>
        Run(
            $"parse-html(xs:hexBinary('{octets}'), map{{'encoding': 'UTF-8'}}) ! string-join(*:html/*:body/descendant::node() ! (if (. instance of element()) then '<' || local-name() || '@' || (count(ancestor::*) - 1) || (if (namespace-uri() = 'http://www.w3.org/2000/svg') then '/svg' else '') || '>' else '\"' || . || '\"'), ' ')"
        );

    [Test]
    public async Task NulCharacters_AreIgnoredInHtmlContentAndReplacedInForeignContent(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BodyDump(Hex("<p>a\0b"))).IsEqualTo("<p@1> \"ab\"");
        await Assert.That(BodyDump(Hex("<table>\0<tr><td>"))).IsEqualTo("<table@1> <tbody@2> <tr@3> <td@4>");
        await Assert.That(BodyDump(Hex("<select>\0<option>"))).IsEqualTo("<select@1> <option@2>");
        await Assert.That(BodyDump(Hex("<svg>a\0b"))).IsEqualTo("<svg@1/svg> \"a\uFFFDb\"");
    }

    [Test]
    [Arguments("<meta charset=utf-16><p>\u00C3\u00A4", "ä")]
    [Arguments("<meta charset=x-unknown><p>\u00C3\u00A4", "ä")]
    [Arguments("<meta name=a><meta charset=windows-1251><p>\u00E4", "д")]
    [Arguments("<META CHARSET = \"windows-1251\"><p>\u00E4", "д")]
    [Arguments("<meta http-equiv=Content-Type content=\"text/html; charset='windows-1251'\"><p>\u00E4", "д")]
    [Arguments("<meta charset=windows-1251;x><p>\u00E4", "д")]
    [Arguments("<meta charset><p>\u00C3\u00A4", "ä")]
    [Arguments("<meta charset= ><p>\u00C3\u00A4", "ä")]
    [Arguments("<meta charset=\"windows-1251", "")]
    [Arguments("<meta charset", "")]
    [Arguments("<p>\u00E4", "\uFFFD")]
    public async Task Prescan_FindsTheDeclaredEncoding(
        string text,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var actual = Run($"parse-html(xs:hexBinary('{Hex(text)}')) ! string(//*:p)");

        await Assert.That(actual).IsEqualTo(expected);
    }

    [Test]
    [Arguments("UTF-16LE")]
    [Arguments("utf-16be")]
    [Arguments("UCS-2")]
    [Arguments("cp1252")]
    [Arguments("l1")]
    [Arguments("ascii")]
    [Arguments("x-cp1251")]
    [Arguments("utf8")]
    public async Task EncodingLabels_OfTheEncodingStandard_AreKnown(string label, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var actual = Run($"parse-html(xs:hexBinary('3C703E'), map{{'encoding': '{label}'}}) ! exists(//*:body)");

        await Assert.That(actual).IsEqualTo("true");
    }

    [Test]
    public async Task Writer_KeepsSupplementaryCharacters_AndWhitespaceInAttributeValues(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var emoji = Run(
            $"parse-html({Literal("<p>&#x1F600;</p>")}) ! string-to-codepoints(string(//*:p)) => string-join(',')"
        );
        var attribute = Run(
            $"parse-html({Literal("<p a=\"x&#9;y&#10;z&#13;w\">")}) ! string-to-codepoints(string(//*:p/@a)) => string-join(',')"
        );
        var name = Run(
            $"parse-html({Literal("<p\U0001F600 a\U0001F600=1>")}) ! (local-name(//*:body/*) || '|' || local-name(//*:body/*/@*))"
        );
        var duplicate = Run($"parse-html({Literal("<p a:b=1 a:b=2>")}) ! count(//*:p/@*)");
        var comment = Run($"parse-html({Literal("<!-- a --->")}) ! string((//comment())[1])");

        await Assert.That(emoji).IsEqualTo("128512");
        await Assert.That(attribute).IsEqualTo("120,9,121,10,122,13,119");
        await Assert.That(name).IsEqualTo("p\U0001F600|a\U0001F600");
        await Assert.That(duplicate).IsEqualTo("1");
        await Assert.That(comment).IsEqualTo(" a - ");
    }

    [Test]
    public async Task EveryTokenInEveryContext_IsATreeOrFODC0011(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string[] contexts =
        [
            "<table>",
            "<table><caption>",
            "<table><colgroup>",
            "<table><tbody>",
            "<table><tr>",
            "<table><tr><td>",
            "<select>",
            "<select><option>",
            "<select><optgroup><option>",
            "<table><tr><td><select>",
            "<template>",
            "<template><tr>",
            "<svg>",
            "<math><mi>",
            "<a><b>",
            "<ruby>",
            "<p>",
            "<form>",
            "<table><form>",
        ];
        string[] names =
        [
            "table",
            "tr",
            "td",
            "th",
            "tbody",
            "thead",
            "caption",
            "colgroup",
            "col",
            "select",
            "option",
            "optgroup",
            "template",
            "form",
            "input",
            "div",
            "p",
            "a",
            "b",
            "body",
            "html",
            "head",
            "li",
            "dd",
            "br",
            "hr",
            "svg",
            "textarea",
            "script",
            "ruby",
            "rt",
            "frameset",
            "frame",
            "title",
            "button",
            "applet",
        ];
        foreach (var context in contexts)
        {
            foreach (var name in names)
            {
                foreach (var token in new[] { $"<{name}>", $"</{name}>" })
                {
                    var actual = Run(
                        $"parse-html({Literal("<!DOCTYPE html>" + context + token + "x")}, map{{'fail-on-error': true()}}) ! 'ok'"
                    );

                    await Assert.That(actual is "ok" or "error:FODC0011").IsTrue().Because(context + token);
                }
            }
        }
    }

    [Test]
    [Arguments("<p>&amp; &lt; &copy &eacute; &#65; &#x42; &#128; &notit; &bogus;</p>", "& < © é A B € ¬it; &bogus;")]
    [Arguments("<p>&#0; &#xD800; &#x110000;</p>", "\uFFFD \uFFFD \uFFFD")]
    [Arguments("<p>&amp</p>", "&")]
    [Arguments("<p>a&nbsp;b</p>", "a\u00A0b")]
    public async Task CharacterReferences_AreDecoded(string html, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"parse-html({Literal("<!DOCTYPE html>" + html)}) ! string(//*:p)")).IsEqualTo(expected);
    }

    [Test]
    public async Task CharacterReference_InAnAttributeValue_WithoutSemicolonBeforeAnEqualsSign_IsKept(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var actual = Run($"parse-html({Literal("<a href=\"?a=1&copy=2&amp;c\">x</a>")}) ! string(//*:a/@href)");

        await Assert.That(actual).IsEqualTo("?a=1&copy=2&c");
    }

    [Test]
    [Arguments("<title>a<b>c&amp;d</title>", "//*:head/*:title", "a<b>c&d")]
    [Arguments("<style>a>b{}</style>", "//*:head/*:style", "a>b{}")]
    [Arguments("<plaintext>a</plaintext><b>", "//*:body/*:plaintext", "a</plaintext><b>")]
    [Arguments("<title>x", "//*:head/*:title", "x")]
    public async Task RawTextAndEscapableRawText_AreNotMarkup(
        string html,
        string path,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"parse-html({Literal(html)}) ! string({path})")).IsEqualTo(expected);
    }

    [Test]
    public async Task Attributes_AreLowercasedAndTheFirstOfADuplicateWins(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var actual = Run(
            $"parse-html({Literal("<div id=a id=b CLASS=C data-x='1' hidden xmlns:foo=bar xmlns=baz>x</div>")}) ! (//*:div/@* ! (name() || '=' || .)) => string-join(',')"
        );

        await Assert.That(actual).IsEqualTo("id=a,class=C,data-x=1,hidden=");
    }

    [Test]
    [Arguments("<p@click=1>x</p@click=1>", "pU000040clickU00003D1")]
    [Arguments("<a:b>x</a:b>", "aU00003Ab")]
    public async Task Names_ThatXmlCannotHold_AreEscaped(string html, string name, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"parse-html({Literal(html)}) ! name(//*:body/*)")).IsEqualTo(name);
    }

    [Test]
    public async Task AttributeNames_ThatXmlCannotHold_AreEscaped(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var actual = Run($"parse-html({Literal("<div @click=1 :x=2>")}) ! (//*:div/@* ! name()) => string-join(',')");

        await Assert.That(actual).IsEqualTo("U000040click,U00003Ax");
    }

    [Test]
    public async Task Comments_NeverHoldTwoHyphensInARow(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run($"parse-html({Literal("<!--a--b--><p>")}) ! string((//comment())[1])"))
            .IsEqualTo("a- -b");
    }

    [Test]
    public async Task CommentsOutsideTheRootElement_AreKept_AndTheDoctypeIsNot(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var actual = Run(
            $"parse-html({Literal("<!--a--><!DOCTYPE html><!--b--><html></html><!--c-->")}) ! string-join(node() ! (if (. instance of comment()) then 'c:' || . else 'e'), ',')"
        );

        await Assert.That(actual).IsEqualTo("c:a,c:b,e,c:c");
    }

    [Test]
    public async Task CharactersThatXmlCannotHold_BecomeReplacementCharacters(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var actual = Run(
            "parse-html(xs:hexBinary('3C703E61010C623C2F703E')) ! string-to-codepoints(string(//*:p)) => string-join(',')"
        );

        await Assert.That(actual).IsEqualTo("97,65533,65533,98");
    }

    [Test]
    public async Task Svg_ElementsAndAttributes_AreInTheirOwnNamespaceWithCase(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var actual = Run(
            $"parse-html({Literal("<svg viewbox=\"0 0 1 1\"><circle r=1 /><foreignObject><p>x</p></foreignObject></svg><p>y</p>")}) ! "
                + "(//*:body/* ! (local-name() || ':' || (if (namespace-uri() = 'http://www.w3.org/2000/svg') then 'svg' else 'html'))) => string-join(',')"
        );
        var attribute = Run($"parse-html({Literal("<svg viewbox=\"0 0 1 1\"></svg>")}) ! name(//*:svg/@*)");
        var inner = Run(
            $"parse-html({Literal("<svg><foreignObject><p>x</p></foreignObject><circle/></svg>")}) ! (//*:svg/* ! (local-name() || ':' || namespace-uri(*[1]) )) => string-join(',')"
        );

        await Assert.That(actual).IsEqualTo("svg:svg,p:html");
        await Assert.That(attribute).IsEqualTo("viewBox");
        await Assert.That(inner).IsEqualTo("foreignObject:http://www.w3.org/1999/xhtml,circle:");
    }

    [Test]
    public async Task MathMl_ElementsAreInTheirOwnNamespace(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var actual = Run($"parse-html({Literal("<math><mi>x</mi></math>")}) ! namespace-uri(//*:mi)");

        await Assert.That(actual).IsEqualTo("http://www.w3.org/1998/Math/MathML");
    }

    [Test]
    [Arguments("<p>Text</p>", "error:FODC0011")]
    [Arguments("<!DOCTYPE html><html><body><p>Hello web!</q></body></html>", "error:FODC0011")]
    [Arguments("<!DOCTYPE html><p>a</p>", "ok")]
    [Arguments("<!DOCTYPE html><p>a&bogus;b</p>", "error:FODC0011")]
    [Arguments("<!DOCTYPE html><p>a&amp;b&#65;</p>", "ok")]
    [Arguments("<!DOCTYPE html><p>a&#0;</p>", "error:FODC0011")]
    [Arguments("<!DOCTYPE html><p>a</p></div>", "error:FODC0011")]
    [Arguments("<!DOCTYPE html><div", "error:FODC0011")]
    [Arguments("<!DOCTYPE html><a:tag>x</a:tag>", "error:FODC0011")]
    [Arguments("<!DOCTYPE html><title>t</title><p>x</p>", "ok")]
    [Arguments("<!DOCTYPE html><table><tr><td>x</table>", "ok")]
    [Arguments("<!DOCTYPE html><b>1<p>2</b>3</p>", "error:FODC0011")]
    public async Task FailOnError_RaisesFODC0011ForAParseError(
        string html,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var actual = Run($"parse-html({Literal(html)}, map{{'fail-on-error': true()}}) ! 'ok'");

        await Assert.That(actual).IsEqualTo(expected);
    }

    [Test]
    [Arguments("<p>Text</p>")]
    [Arguments("<!DOCTYPE html><p>a</q>")]
    public async Task WithoutFailOnError_AParseErrorIsRecovered(string html, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"parse-html({Literal(html)}, map{{'fail-on-error': false()}}) ! 'ok'")).IsEqualTo("ok");
        await Assert.That(Run($"parse-html({Literal(html)}) ! 'ok'")).IsEqualTo("ok");
    }

    [Test]
    [Arguments("map{'include-template-content': true()}")]
    [Arguments("map{'exclude-template-content': true()}")]
    [Arguments("map{'encoding': true()}")]
    [Arguments("map{'fail-on-error': 'yes'}")]
    [Arguments("map{'html-version': 5}")]
    [Arguments("map{'method': 'html'}")]
    public async Task Options_UnknownOrOfTheWrongType_AreXPTY0004(string options, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"parse-html('', {options})")).IsEqualTo("error:XPTY0004");
    }

    [Test]
    public async Task Options_WithAKeyInAnotherNamespace_AreIgnored(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var actual = Run(
            "parse-html('<p/>', map{QName('http://example.com/', 'html-version'): 'LS'}) ! name(//*:body/*)"
        );

        await Assert.That(actual).IsEqualTo("p");
    }

    [Test]
    public async Task Encoding_OfAString_IsIgnored_AndTheEmptyOptionIsAbsent(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run("parse-html('<p>ä</p>', map{'encoding': 'windows-1251'}) ! string(//*:p)"))
            .IsEqualTo("ä");
        await Assert.That(Run("parse-html('<p>ä</p>', map{'encoding': ()}) ! string(//*:p)")).IsEqualTo("ä");
    }

    [Test]
    public async Task String_StartingWithAByteOrderMark_DropsIt(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var actual = Run(
            "parse-html(codepoints-to-string(65279) || '<!DOCTYPE html><p>a</p>', map{'fail-on-error': true()}) ! string(//*:p)"
        );

        await Assert.That(actual).IsEqualTo("a");
    }

    [Test]
    [Arguments("xs:hexBinary('3C703EC3A43C2F703E')", "map{}", "ä")]
    [Arguments("xs:hexBinary('3C703EC3A43C2F703E')", "map{'encoding': 'UTF-8'}", "ä")]
    [Arguments("xs:hexBinary('3C703EC3A43C2F703E')", "map{'encoding': ()}", "ä")]
    [Arguments("xs:hexBinary('EFBBBF3C703EC3A43C2F703E')", "map{}", "ä")]
    [Arguments("xs:hexBinary('3C703EE43C2F703E')", "map{'encoding': 'iso-8859-1'}", "ä")]
    [Arguments("xs:hexBinary('3C703EE43C2F703E')", "map{'encoding': 'LATIN1'}", "ä")]
    [Arguments("xs:hexBinary('3C703E803C2F703E')", "map{'encoding': 'windows-1252'}", "€")]
    [Arguments("xs:hexBinary('3C703EE43C2F703E')", "map{'encoding': 'windows-1251'}", "д")]
    [Arguments("xs:hexBinary('3C703EE43C2F703E')", "map{'encoding': 'us-ascii'}", "ä")]
    [Arguments("xs:hexBinary('FFFE3C0070003E00E4003C002F0070003E00')", "map{}", "ä")]
    [Arguments("xs:hexBinary('FEFF003C0070003E00E4003C002F0070003E')", "map{}", "ä")]
    [Arguments("xs:base64Binary('PHA+w6Q8L3A+')", "map{}", "ä")]
    [Arguments(
        "xs:hexBinary('3C6D657461206368617273657420203D77696E646F77732D31323531223E3C703EE43C2F703E')",
        "map{}",
        "д"
    )]
    [Arguments(
        "xs:hexBinary('3C6D65746120687474702D65717569763D22436F6E74656E742D547970652220636F6E74656E743D22746578742F68746D6C3B20636861727365743D77696E646F77732D31323531223E3C703EE43C2F703E')",
        "map{}",
        "д"
    )]
    public async Task Binary_IsDecodedByTheDeterminedEncoding(
        string value,
        string options,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var actual = Run($"parse-html({value}, {options}) ! string(//*:p)");

        await Assert.That(actual).IsEqualTo(expected);
    }

    [Test]
    [Arguments("map{'encoding': 'x-unknown'}")]
    [Arguments("map{'encoding': 'shift_jis'}")]
    public async Task Binary_WithAnEncodingThatIsNotSupported_RaisesFODC0011(
        string options,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"parse-html(xs:hexBinary('3C703E'), {options})")).IsEqualTo("error:FODC0011");
    }

    [Test]
    public async Task Binary_AByteOrderMarkWinsOverTheEncodingOption(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Determining the character encoding (WHATWG 13.2.3.2) tries the byte order mark first, so the instruction of the user comes after it.
        var actual = Run(
            "parse-html(xs:hexBinary('EFBBBF3C703EC3A43C2F703E'), map{'encoding': 'windows-1251'}) ! string(//*:p)"
        );

        await Assert.That(actual).IsEqualTo("ä");
    }

    [Test]
    [Arguments(200, "tree")]
    [Arguments(5000, "error:FODC0011")]
    [Arguments(50000, "error:FODC0011")]
    public async Task Nesting_IsBounded_AndNeverAStackOverflow(
        int depth,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var actual = Run(
            $"parse-html(string-join((1 to {depth}) ! '<div>')) ! (if (exists(//*:div)) then 'tree' else 'none')"
        );

        await Assert.That(actual).IsEqualTo(expected);
    }

    // Each of these made the work grow with the square of the input before the parser kept a text in a builder and a name in a set.
    [Test]
    [Timeout(60_000)]
    public async Task LargeInputs_AreParsedInLinearTime(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var text = Run("parse-html(string-join((1 to 200000) ! 'a ')) ! string-length(//*:body)");
        var attributes = Run(
            "parse-html('<div ' || string-join((1 to 50000) ! ('a' || .), ' ') || '>') ! count(//*:div/@*)"
        );
        var fewAttributes = Run(
            "parse-html('<div ' || string-join((1 to 200) ! ('a' || .), ' ') || '>') ! count(//*:div/@*)"
        );
        var fostered = Run("parse-html(string-join((1 to 20000) ! '<table>x</table>')) ! count(//*:body/text())");

        await Assert.That(text).IsEqualTo("400000");
        // The tree refuses an element with more attributes than its limit; the parse itself finished in linear time before that.
        await Assert.That(attributes).IsEqualTo("error:FODC0011");
        await Assert.That(fewAttributes).IsEqualTo("200");
        await Assert.That(fostered).IsEqualTo("20000");
    }

    [Test]
    public async Task HtmlDoc_ParsesTheResource(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DocumentsHarness.FakeResolver().Add(
            Uri,
            "<!DOCTYPE html><html><head><title>T</title></head><body><p>Hi</p></body></html>"
        );

        await Assert.That(Run($"html-doc('{Uri}') ! string(//*:title)", resolver)).IsEqualTo("T");
        await Assert.That(Run($"html-doc('{Uri}', ()) ! string(//*:p)", resolver)).IsEqualTo("Hi");
        await Assert
            .That(Run($"html-doc('{Uri}', map{{'fail-on-error': true()}}) ! string(//*:p)", resolver))
            .IsEqualTo("Hi");
    }

    [Test]
    public async Task HtmlDoc_DecodesTheOctetsWithTheEncodingOption(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DocumentsHarness.FakeResolver().Add(
            Uri,
            new byte[] { 0x3C, 0x70, 0x3E, 0xE4, 0x3C, 0x2F, 0x70, 0x3E }
        );

        await Assert
            .That(Run($"html-doc('{Uri}', map{{'encoding': 'windows-1251'}}) ! string(//*:p)", resolver))
            .IsEqualTo("д");
    }

    [Test]
    public async Task HtmlDoc_ErrorsOfTheOptionsAndTheContent(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, "<html><body><a:tag>x</a:tag></body></html>");

        await Assert
            .That(Run($"html-doc('{Uri}', map{{'include-template-content': true()}})", resolver))
            .IsEqualTo("error:XPTY0004");
        await Assert
            .That(Run($"html-doc('{Uri}', map{{'fail-on-error': true()}})", resolver))
            .IsEqualTo("error:FODC0011");
        await Assert.That(Run($"html-doc('{Uri}') ! string(//*:body)", resolver)).IsEqualTo("x");
    }

    [Test]
    public async Task HtmlDoc_WithoutResolver_RaisesFOUT1170(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"html-doc('{Uri}')")).IsEqualTo("error:FOUT1170");
    }

    [Test]
    public async Task HtmlDoc_DeniedResource_RaisesFOUT1170(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DocumentsHarness.FakeResolver().Deny(Uri);

        await Assert.That(Run($"html-doc('{Uri}')", resolver)).IsEqualTo("error:FOUT1170");
    }

    [Test]
    public async Task HtmlDoc_NeverFetchesAResourceThatTheContentNames(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DocumentsHarness.FakeResolver().Add(
            Uri,
            "<!DOCTYPE html><html><head><link rel=stylesheet href=a.css><script src=http://example.com/a.js></script></head><body><img src=http://example.com/i.png><iframe src=http://example.com/f.html></iframe></body></html>"
        );

        await Assert.That(Run($"html-doc('{Uri}') ! count(//*:iframe)", resolver)).IsEqualTo("1");
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }
}
