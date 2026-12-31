namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Html;

using System;
using System.Collections.Generic;

/// <summary>
/// Generated tag-soup inputs with the trees that the HTML parser of Chromium builds for them (DOMParser, text/html, scripting disabled), in the
/// dump format of <see cref="HtmlFunctionTests"/>: the whole document below the root, <c>&lt;name@depth[attributes]&gt;</c> per element.
/// </summary>
public static class HtmlBrowserCases
{
    public static IEnumerable<Func<(string Html, string Expected)>> All()
    {
        yield return () => ("</colgroup><br>", "<head@0> <body@0> <br@1>");
        yield return () =>
            (
                "<th/><base></form><p id=a id=b class=C CLASS=d></rp><dt a=1 b>&copy<em></small><link>",
                "<head@0> <body@0> <base@1> <p@1[id=a,class=C]> <dt@1[a=1,b=]> \"\u00a9\" <em@2> <link@3>"
            );
        yield return () =>
            (
                "<font></thead><a b=c d='e' f=\"g\" h><math definitionurl=q>  <![CDATA[z]]><a/b>&#x80;<template><big>",
                "<head@0> <body@0> <font@1> <a@2[b=c,d=e,f=g,h=]> <math@3/math[definitionURL=q]> \"  z\" <a@4/math[b=]> \"\u20ac\" <template@5/math> <big@3>"
            );
        yield return () => ("a&b<svg>\n", "<head@0> <body@0> \"a&b\" <svg@1/svg> \"\n\"");
        yield return () =>
            (
                "<dt><![CDATA[z]]><textarea>a&amp;<b></textarea>",
                "<head@0> <body@0> <dt@1> <!--[CDATA[z]]--> <textarea@2> \"a&<b>\""
            );
        yield return () =>
            (
                "<listing><title>a&amp;b</title><p\n><center></rp><select>",
                "<head@0> <body@0> <listing@1> <title@2> \"a&b\" <p@2> <center@2> <select@3>"
            );
        yield return () => ("</xmp><p\n><xmp><div @a=1 :b=2>", "<head@0> <body@0> <p@1> <xmp@1> \"<div @a=1 :b=2>\"");
        yield return () =>
            (
                "<br/></dd><area><small><!DOCTYPE x><foreignObject><script>a</script><listing>",
                "<head@0> <body@0> <br@1> <area@1> <small@1> <foreignobject@2> <script@3> \"a\" <listing@3>"
            );
        yield return () => ("&amp;&#128;", "<head@0> <body@0> \"&\u20ac\"");
        yield return () =>
            (
                "<select><option>a</select></noframes><a b=><script>a</script><marquee>",
                "<head@0> <body@0> <select@1> <option@2> \"a\" <a@1[b=]> <script@2> \"a\" <marquee@2>"
            );
        yield return () => ("</base><tt><a b='c", "<head@0> <body@0> <tt@1>");
        yield return () =>
            (
                "</desc><template><td>x</template>&AMP;<a b=c d='e' f=\"g\" h><p id=a id=b class=C CLASS=d><noframes>",
                "<head@0> <template@1> <td@2> \"x\" <body@0> \"&\" <a@1[b=c,d=e,f=g,h=]> <p@2[id=a,class=C]> <noframes@3>"
            );
        yield return () =>
            (
                "<br/><select><option>a</select></annotation-xml>",
                "<head@0> <body@0> <br@1> <select@1> <option@2> \"a\""
            );
        yield return () =>
            (
                "<math><iframe><b></iframe><a b=c d='e' f=\"g\" h><noembed></noembed><noembed></noembed><!--></tbody>\t&#x80;",
                "<head@0> <body@0> <math@1/math> <iframe@2/math> <b@1> <a@2[b=c,d=e,f=g,h=]> <noembed@3> <noembed@3> <!----> \"\t\u20ac\""
            );
        yield return () =>
            (
                "<u>  \n&unknown;<textarea>\n<p/></span>",
                "<head@0> <body@0> <u@1> \"  \n&unknown;\" <textarea@2> \"<p/></span>\""
            );
        yield return () =>
            (
                "<body><span a=1 b><body><desc><!---><x-y>",
                "<head@0> <body@0> <span@1[a=1,b=]> <desc@2> <!----> <x-y@3>"
            );
        yield return () =>
            (
                "<object></tbody><h1><dt/>a&b</colgroup><svg a=1 b><thead><a/b><center>",
                "<head@0> <body@0> <object@1> <h1@2> <dt@3> \"a&b\" <svg@4/svg[a=1,b=]> <thead@5/svg> <a@6/svg[b=]> <center@4>"
            );
        yield return () => ("</xmp><nobr a=1 b>", "<head@0> <body@0> <nobr@1[a=1,b=]>");
        yield return () => ("<noframes><u>", "<head@0> <noframes@1> \"<u>\" <body@0>");
        yield return () =>
            (
                "<dt>&#128;<base>\t<a b=><template><td>x</template>",
                "<head@0> <body@0> <dt@1> \"\u20ac\" <base@2> \"\t\" <a@2[b=]> <template@3> <td@4> \"x\""
            );
        yield return () =>
            (
                "</base><template><td>x</template></meta><nobr><font></template>",
                "<head@0> <template@1> <td@2> \"x\" <body@0> <nobr@1> <font@2>"
            );
        yield return () =>
            (
                "<body><dl><noscript></ul><textarea>a&amp;<b></textarea>\n&#xD800;<ruby a=1 b><rtc><a href=\"?x=1&copy=2\">",
                "<head@0> <body@0> <dl@1> <noscript@2> <textarea@3> \"a&<b>\" \"\n\ufffd\" <ruby@3[a=1,b=]> <rtc@4> <a@5[href=?x=1&copy=2]>"
            );
        yield return () => ("</table><h3>&#0;", "<head@0> <body@0> <h3@1> \"\ufffd\"");
        yield return () =>
            (
                "<tfoot a=1 b></noembed></head></br><input value=\"a&amp;b\" disabled><noframes><rt><input value=\"a&amp;b\" disabled><p\n><!--->",
                "<head@0> <body@0> <br@1> <input@1[value=a&b,disabled=]> <noframes@1> \"<rt><input value=\"a&amp;b\" disabled><p\n><!--->\""
            );
        yield return () =>
            (
                "<html><small><optgroup><noscript><rt>&#x110000;",
                "<head@0> <body@0> <small@1> <optgroup@2> <noscript@3> <rt@4> \"\ufffd\""
            );
        yield return () =>
            ("<math definitionurl=q><!---->", "<head@0> <body@0> <math@1/math[definitionURL=q]> <!---->");
        yield return () =>
            (
                "<foreignObject><html><p \u00c4\u00d6=1><a b='c'd><p\n><listing><!--><foreignObject></rp>",
                "<head@0> <body@0> <foreignobject@1> <p@2[\u00c4\u00d6=1]> <a@3[b=c,d=]> <p@2> <listing@2> <!----> <a@3[b=c,d=]> <foreignobject@4>"
            );
        yield return () => ("</form><tbody><tr><!-- c --><menu>", "<head@0> <body@0> <!-- c --> <menu@1>");
        yield return () =>
            (
                "<tr></i><!-- c --><form><option><tbody><menu>",
                "<head@0> <body@0> <!-- c --> <form@1> <option@2> <menu@3>"
            );
        yield return () =>
            (
                "</li><mi>\n<mi/><style><div @a=1 :b=2><![CDATA[z]]><marquee><col><desc>",
                "<head@0> <body@0> <mi@1> \"\n\" <mi@2> <style@3> \"<div @a=1 :b=2><![CDATA[z]]><marquee><col><desc>\""
            );
        yield return () => ("<button></code>", "<head@0> <body@0> <button@1>");
        yield return () =>
            (
                "</td><!DOCTYPE x><p \u00c4\u00d6=1><annotation-xml><caption>&#xD800;<script>//</scr</script><em>",
                "<head@0> <body@0> <p@1[\u00c4\u00d6=1]> <annotation-xml@2> \"\ufffd\" <script@3> \"//</scr\" <em@3>"
            );
        yield return () =>
            (
                "<br/><xmp><b></xmp><title>a&amp;b</title></select><rp><embed>",
                "<head@0> <body@0> <br@1> <xmp@1> \"<b>\" <title@1> \"a&b\" <rp@1> <embed@2>"
            );
        yield return () =>
            (
                "<title><textarea>a&amp;<b></textarea><source a=1 b>&#x41;</hr><keygen a=1 b><a b='c",
                "<head@0> <title@1> \"<textarea>a&<b></textarea><source a=1 b>A</hr><keygen a=1 b><a b='c\" <body@0>"
            );
        yield return () =>
            (
                "</th>&nbsp;<svg viewbox='0 0 1 1' xlink:href=x xml:lang=en><table/></listing><a b='c",
                "<head@0> <body@0> \"\u00a0\" <svg@1/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]> <table@1>"
            );
        yield return () =>
            (
                "  <!----><template><td>x</template><mi><!--a--!><optgroup>a&b<em>",
                "<head@0> <template@1> <td@2> \"x\" <body@0> <mi@1> <!--a--> <optgroup@2> \"a&b\" <em@3>"
            );
        yield return () =>
            (
                "<!DOCTYPE x><a b=c d='e' f=\"g\" h><small><s></ a><link/>",
                "<head@0> <body@0> <a@1[b=c,d=e,f=g,h=]> <small@2> <s@3> <!-- a--> <link@4>"
            );
        yield return () =>
            ("  <td><math definitionurl=q><h3>", "<head@0> <body@0> <math@1/math[definitionURL=q]> <h3@1>");
        yield return () => ("<dd><x-y>", "<head@0> <body@0> <dd@1> <x-y@2>");
        yield return () =>
            (
                "</img></iframe></meta><embed></tr><p><strike><wbr>",
                "<head@0> <body@0> <embed@1> <p@1> <strike@2> <wbr@3>"
            );
        yield return () => ("<pre>\n</br><base>", "<head@0> <body@0> <pre@1> <br@2> <base@2>");
        yield return () =>
            ("</rp><noembed><div></section><p\n><a>", "<head@0> <body@0> <noembed@1> \"<div></section><p\n><a>\"");
        yield return () => ("</applet><![CDATA[z]]>", "<head@0> <body@0>");
        yield return () =>
            (
                "&#128;<svg viewbox='0 0 1 1' xlink:href=x xml:lang=en><br></style></head><select/></rtc><wbr></pre>",
                "<head@0> <body@0> \"\u20ac\" <svg@1/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]> <br@1> <select@1> <wbr@2>"
            );
        yield return () => ("<noembed></noembed><marquee>", "<head@0> <body@0> <noembed@1> <marquee@1>");
        yield return () =>
            (
                "<input value=\"a&amp;b\" disabled></template><math>&copy<tfoot></p x><button>",
                "<head@0> <body@0> <input@1[value=a&b,disabled=]> <math@1/math> \"\u00a9\" <tfoot@2/math> <p@1> <button@1>"
            );
        yield return () =>
            (
                "<rtc><listing><p\n>x</style><input><xmp><b></xmp>",
                "<head@0> <body@0> <rtc@1> <listing@2> <p@3> \"x\" <input@4> <xmp@3> \"<b>\""
            );
        yield return () =>
            (
                "&#x110000;</embed><script>a</script></i>&#x80;",
                "<head@0> <body@0> \"\ufffd\" <script@1> \"a\" \"\u20ac\""
            );
        yield return () =>
            (
                "<hr>&#x110000;<code><span></dd>&#128;<object></annotation-xml><script>a</script>",
                "<head@0> <body@0> <hr@1> \"\ufffd\" <code@1> <span@2> \"\u20ac\" <object@3> <script@4> \"a\""
            );
        yield return () =>
            (
                "<p/><tt></base></br></u><a b=><dl>&unknown;<s>",
                "<head@0> <body@0> <p@1> <tt@2> <br@3> <a@3[b=]> <dl@1> <tt@2> <a@3[b=]> \"&unknown;\" <s@4>"
            );
        yield return () =>
            (
                "<center a=1 b><script><rb></p ></caption><tbody></base>",
                "<head@0> <body@0> <center@1[a=1,b=]> <script@2> \"<rb></p ></caption><tbody></base>\""
            );
        yield return () =>
            (
                "<dt a=1 b><rtc><source>&copy<pre>\n<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><a b=c d='e' f=\"g\" h>&copy",
                "<head@0> <body@0> <dt@1[a=1,b=]> <rtc@2> <source@3> \"\u00a9\" <pre@3> <a@4[b=c,d=e,f=g,h=]> \"\u00a9\""
            );
        yield return () => ("<marquee></table>", "<head@0> <body@0> <marquee@1>");
        yield return () => ("<p \u00c4\u00d6=1>x<a b='c", "<head@0> <body@0> <p@1[\u00c4\u00d6=1]> \"x\"");
        yield return () =>
            (
                "&amp;<noframes></tfoot>&copy<rtc><template></rb>",
                "<head@0> <body@0> \"&\" <noframes@1> \"</tfoot>&copy<rtc><template></rb>\""
            );
        yield return () =>
            (
                "<font>  <tt><tfoot></title>x</br><image><rb>",
                "<head@0> <body@0> <font@1> \"  \" <tt@2> \"x\" <br@3> <img@3> <rb@3>"
            );
        yield return () =>
            (
                "</button><address a=1 b></td><em></th>&notit;\t<base><menu><dl>",
                "<head@0> <body@0> <address@1[a=1,b=]> <em@2> \"\u00acit;\t\" <base@3> <menu@3> <dl@4>"
            );
        yield return () => ("&#x;<section>", "<head@0> <body@0> \"&#x;\" <section@1>");
        yield return () =>
            (
                "\t<button><select><section></p x><td/><b>",
                "<head@0> <body@0> <button@1> <select@2> <section@3> <p@4> <b@4>"
            );
        yield return () => ("</option>&#x41;", "<head@0> <body@0> \"A\"");
        yield return () =>
            (
                "<template><td>x</template><script>//</scr</script><head></desc><math><select><td a=1 b><template><p>",
                "<head@0> <template@1> <td@2> \"x\" <script@1> \"//</scr\" <body@0> <math@1/math> <select@2/math> <td@3/math[a=1,b=]> <template@4/math> <p@1>"
            );
        yield return () =>
            (
                "<title>a&amp;b</title><template></meta><a href=\"?x=1&amp=2\"><p></u><textarea><em/><style>a{}</style>",
                "<head@0> <title@1> \"a&b\" <template@1> <a@2[href=?x=1&amp=2]> <p@3> <textarea@4> \"<em/><style>a{}</style>\" <body@0>"
            );
        yield return () =>
            (
                "<em><small><h1></table><dd a=1 b>&#x;</td></title></optgroup>",
                "<head@0> <body@0> <em@1> <small@2> <h1@3> <dd@4[a=1,b=]> \"&#x;\""
            );
        yield return () => ("&amp;</div></input>", "<head@0> <body@0> \"&\"");
        yield return () => ("<3<rb><tr a=1 b>", "<head@0> <body@0> \"<3\" <rb@1>");
        yield return () => ("<x-y>", "<head@0> <body@0> <x-y@1>");
        yield return () =>
            (
                "<pre>\n<annotation-xml><th a=1 b><option><colgroup></title>",
                "<head@0> <body@0> <pre@1> <annotation-xml@2> <option@3>"
            );
        yield return () =>
            (
                "<mi></tfoot><button><!-- c --><noembed></noembed></image>&#xD800;<mi><noframes><a href=\"?x=1&copy=2\">",
                "<head@0> <body@0> <mi@1> <button@2> <!-- c --> <noembed@3> \"\ufffd\" <mi@3> <noframes@4> \"<a href=\"?x=1&copy=2\">\""
            );
        yield return () =>
            ("<image><a b=c d='e' f=\"g\" h><p/>", "<head@0> <body@0> <img@1> <a@1[b=c,d=e,f=g,h=]> <p@2>");
        yield return () => ("</p></center><big/><xmp><b></xmp>", "<head@0> <body@0> <big@1> <xmp@2> \"<b>\"");
        yield return () =>
            (
                "<rtc><script></section><style><a/b><br><!----><menu/><h3>",
                "<head@0> <body@0> <rtc@1> <script@2> \"</section><style><a/b><br><!----><menu/><h3>\""
            );
        yield return () => ("<table><embed></ a>", "<head@0> <body@0> <embed@1> <table@1> <!-- a-->");
        yield return () => ("</path><tt><colgroup>", "<head@0> <body@0> <tt@1>");
        yield return () => ("x<colgroup></wbr>", "<head@0> <body@0> \"x\"");
        yield return () =>
            (
                "<address><head/><ul><noembed><listing a=1 b><![CDATA[z]]>a&b<p/><x-y>",
                "<head@0> <body@0> <address@1> <ul@2> <noembed@3> \"<listing a=1 b><![CDATA[z]]>a&b<p/><x-y>\""
            );
        yield return () =>
            (
                "<tt><script>a</script>&#128;<title><a b=c d='e' f=\"g\" h></noscript>",
                "<head@0> <body@0> <tt@1> <script@2> \"a\" \"\u20ac\" <title@2> \"<a b=c d='e' f=\"g\" h></noscript>\""
            );
        yield return () =>
            (
                "<a href=\"?x=1&amp=2\"><menu>\t&#0;<optgroup><dl>",
                "<head@0> <body@0> <a@1[href=?x=1&amp=2]> <menu@2> \"\t\ufffd\" <optgroup@3> <dl@4>"
            );
        yield return () =>
            (
                "<fieldset></select><s><a b='c'd><a href=\"?x=1&copy=2\"></template>&notit;",
                "<head@0> <body@0> <fieldset@1> <s@2> <a@3[b=c,d=]> <a@3[href=?x=1&copy=2]> \"\u00acit;\""
            );
        yield return () =>
            (
                "</br><xmp><b></xmp>&#65</code><td><h1></p ><noscript><fieldset><!---->",
                "<head@0> <body@0> <br@1> <xmp@1> \"<b>\" \"A\" <h1@1> <p@2> <noscript@2> <fieldset@3> <!---->"
            );
        yield return () => ("</dt>&copy=<noscript>", "<head@0> <body@0> \"\u00a9=\" <noscript@1>");
        yield return () => ("<a></head>&AMP;<rt>&#x41;</rtc></dl><3", "<head@0> <body@0> <a@1> \"&\" <rt@2> \"A<3\"");
        yield return () =>
            (
                "</p></col><p/><mi><noframes></i></link></image><3<script>//</scr</script>",
                "<head@0> <body@0> <p@1> <mi@2> <noframes@3> \"</i></link></image><3<script>//</scr</script>\""
            );
        yield return () => ("<option><span><hr>", "<head@0> <body@0> <option@1> <span@2> <hr@3>");
        yield return () =>
            (
                "<p id=a id=b class=C CLASS=d><iframe><b></iframe><path>",
                "<head@0> <body@0> <p@1[id=a,class=C]> <iframe@2> \"<b>\" <path@2>"
            );
        yield return () =>
            (
                "<noframes><a b='c'd></p x></p x><body>&#x80;</><input value=\"a&amp;b\" disabled>&#0;",
                "<head@0> <noframes@1> \"<a b='c'd></p x></p x><body>&#x80;</><input value=\"a&amp;b\" disabled>&#0;\" <body@0>"
            );
        yield return () =>
            (
                "<a b c=d e><br><source></template></ruby><noscript><nobr>",
                "<head@0> <body@0> <a@1[b=,c=d,e=]> <br@2> <source@2> <noscript@2> <nobr@3>"
            );
        yield return () =>
            (
                "\t<xmp><b></xmp><button><td><select><ruby>",
                "<head@0> <body@0> <xmp@1> \"<b>\" <button@1> <select@2> <ruby@3>"
            );
        yield return () =>
            (
                "<tt><pre><p id=a id=b class=C CLASS=d><script>a</script></source><script><script>//</scr</script>",
                "<head@0> <body@0> <tt@1> <pre@2> <p@3[id=a,class=C]> <script@4> \"a\" <script@4> \"<script>//</scr\""
            );
        yield return () =>
            (
                "<a b=c d='e' f=\"g\" h></col></i></br><template><td>x</template><p\n><fieldset><caption></button>",
                "<head@0> <body@0> <a@1[b=c,d=e,f=g,h=]> <br@2> <template@2> <td@3> \"x\" <p@2> <fieldset@2>"
            );
        yield return () =>
            ("<marquee></base></p x>&#xD800;&#x80;", "<head@0> <body@0> <marquee@1> <p@2> \"\ufffd\u20ac\"");
        yield return () =>
            (
                "</mi></optgroup><3<xmp a=1 b><wbr>&#x110000;",
                "<head@0> <body@0> \"<3\" <xmp@1[a=1,b=]> \"<wbr>&#x110000;\""
            );
        yield return () =>
            (
                "<!DOCTYPE x><rp><u><tt><style>a{}</style><p\n>",
                "<head@0> <body@0> <rp@1> <u@2> <tt@3> <style@4> \"a{}\" <p@4>"
            );
        yield return () => ("<center></br></area><h3>", "<head@0> <body@0> <center@1> <br@2> <h3@2>");
        yield return () =>
            (
                "</path><a/b><svg></marquee></><p id=a id=b class=C CLASS=d></rtc>",
                "<head@0> <body@0> <a@1[b=]> <svg@2/svg> <p@2[id=a,class=C]>"
            );
        yield return () =>
            (
                "<3</center><noframes a=1 b>&#xD800;<keygen><div a=1 b>",
                "<head@0> <body@0> \"<3\" <noframes@1[a=1,b=]> \"&#xD800;<keygen><div a=1 b>\""
            );
        yield return () =>
            (
                "</big><applet></nobr><span/></thead><address><html><xmp><b></xmp><!---->",
                "<head@0> <body@0> <applet@1> <span@2> <address@3> <xmp@4> \"<b>\" <!---->"
            );
        yield return () =>
            (
                "<listing>  <ul>&#128;<ruby><a b=></h3></link></h3><p\n>",
                "<head@0> <body@0> <listing@1> \"  \" <ul@2> \"\u20ac\" <ruby@3> <a@4[b=]> <p@5>"
            );
        yield return () =>
            ("<rt>&#x41;</ a><![CDATA[z]]>", "<head@0> <body@0> <rt@1> \"A\" <!-- a--> <!--[CDATA[z]]-->");
        yield return () =>
            (
                "<a/b><b><annotation-xml><a b=c d='e' f=\"g\" h><embed></tbody><optgroup><!-- c --><textarea>a&amp;<b></textarea><p\n>",
                "<head@0> <body@0> <a@1[b=]> <b@2> <annotation-xml@3> <b@1> <a@2[b=c,d=e,f=g,h=]> <embed@3> <optgroup@3> <!-- c --> <textarea@4> \"a&<b>\" <p@4>"
            );
        yield return () =>
            (
                "<iframe><p id=a id=b class=C CLASS=d><col><p><!-- c --></em><xmp><b></xmp>",
                "<head@0> <body@0> <iframe@1> \"<p id=a id=b class=C CLASS=d><col><p><!-- c --></em><xmp><b></xmp>\""
            );
        yield return () =>
            (
                "<xmp><b></xmp><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><p id=a id=b class=C CLASS=d>x<!DOCTYPE x><strike><i a=1 b>",
                "<head@0> <body@0> <xmp@1> \"<b>\" <p@1[id=a,class=C]> \"x\" <strike@2> <i@3[a=1,b=]>"
            );
        yield return () =>
            (
                "<section><td><select></tfoot><title>a&amp;b</title><tbody><span>&#128;</foreignObject></ol>",
                "<head@0> <body@0> <section@1> <select@2> <title@3> \"a&b\" <span@3> \"\u20ac\""
            );
        yield return () =>
            (
                "<param></ul><script><caption><textarea>\n<address><input value=\"a&amp;b\" disabled><br/><colgroup><iframe><b></iframe>",
                "<head@0> <body@0> <param@1> <script@1> \"<caption><textarea>\n<address><input value=\"a&amp;b\" disabled><br/><colgroup><iframe><b></iframe>\""
            );
        yield return () =>
            (
                "&#0;<applet>x<a b=c d='e' f=\"g\" h><textarea>\n<small><!DOCTYPE x></p x></form><br/>",
                "<head@0> <body@0> \"\ufffd\" <applet@1> \"x\" <a@2[b=c,d=e,f=g,h=]> <textarea@3> \"<small><!DOCTYPE x></p x></form><br/>\""
            );
        yield return () =>
            (
                "<object><pre>\n<b a=1 b></rt><section><path>",
                "<head@0> <body@0> <object@1> <pre@2> <b@3[a=1,b=]> <section@4> <path@5>"
            );
        yield return () =>
            (
                "\n<!--a--!><code></p ><address><base><tt>",
                "<head@0> <body@0> <code@1> <p@2> <address@2> <base@3> <tt@3>"
            );
        yield return () =>
            (
                "&#xD800;<3</foreignObject><script>a</script></i></><a href=\"?x=1&copy=2\"></rb><dd>",
                "<head@0> <body@0> \"\ufffd<3\" <script@1> \"a\" <a@1[href=?x=1&copy=2]> <dd@2>"
            );
        yield return () =>
            (
                "<noembed></noembed><a b=><desc></ a><embed><a b='c",
                "<head@0> <body@0> <noembed@1> <a@1[b=]> <desc@2> <!-- a--> <embed@3>"
            );
        yield return () =>
            (
                "</rtc><iframe><b></iframe></br></h3><address><!----><noembed></noembed>",
                "<head@0> <body@0> <iframe@1> \"<b>\" <br@1> <address@1> <!----> <noembed@2>"
            );
        yield return () =>
            (
                "<rb><svg viewbox='0 0 1 1' xlink:href=x xml:lang=en><listing a=1 b><!DOCTYPE x><a href=\"?x=1&copy=2\">",
                "<head@0> <body@0> <rb@1> <svg@2/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]> <listing@2[a=1,b=]> <a@3[href=?x=1&copy=2]>"
            );
        yield return () =>
            (
                "</form></p ><area><math definitionurl=q>&copy=<p\n>",
                "<head@0> <body@0> <area@1> <math@1/math[definitionURL=q]> \"\u00a9=\" <p@1>"
            );
        yield return () => ("</><ol><math>", "<head@0> <body@0> <ol@1> <math@2/math>");
        yield return () =>
            (
                "</td><textarea>a&amp;<b></textarea></br>&#xD800;<iframe><b></iframe><center><em>",
                "<head@0> <body@0> <textarea@1> \"a&<b>\" <br@1> \"\ufffd\" <iframe@1> \"<b>\" <center@1> <em@2>"
            );
        yield return () =>
            (
                "<code><nobr></div></li></rp><ruby/><pre></font><section a=1 b></rb>",
                "<head@0> <body@0> <code@1> <nobr@2> <ruby@3> <pre@4> <section@5[a=1,b=]>"
            );
        yield return () =>
            ("<noembed><a b=c d='e' f=\"g\" h>", "<head@0> <body@0> <noembed@1> \"<a b=c d='e' f=\"g\" h>\"");
        yield return () =>
            (
                "<dd></meta><iframe><col><s><caption><!-- c -->&#0;",
                "<head@0> <body@0> <dd@1> <iframe@2> \"<col><s><caption><!-- c -->&#0;\""
            );
        yield return () =>
            (
                "&#0;<!-- c --></section><caption><h1/><p/><dl>&AMP;</applet><!---->",
                "<head@0> <body@0> \"\ufffd\" <!-- c --> <h1@1> <p@2> <dl@2> \"&\" <!---->"
            );
        yield return () =>
            (
                "<div><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><span>&copy=<ol a=1 b>",
                "<head@0> <body@0> <div@1> <span@2> \"\u00a9=\" <ol@3[a=1,b=]>"
            );
        yield return () =>
            (
                "<iframe>&#65<a></s><a b=c d='e' f=\"g\" h><button></tfoot><marquee></colgroup>&#xD800;",
                "<head@0> <body@0> <iframe@1> \"&#65<a></s><a b=c d='e' f=\"g\" h><button></tfoot><marquee></colgroup>&#xD800;\""
            );
        yield return () =>
            (
                "<p><script>//</scr</script><font>\n&#xD800;<a><foreignObject><section></>",
                "<head@0> <body@0> <p@1> <script@2> \"//</scr\" <font@2> \"\n\ufffd\" <a@3> <foreignobject@4> <section@1>"
            );
        yield return () => ("<input></param><!---->", "<head@0> <body@0> <input@1> <!---->");
        yield return () => ("<style></title><colgroup>", "<head@0> <style@1> \"</title><colgroup>\" <body@0>");
        yield return () =>
            ("&#x110000;</noscript><!-- c --></code>&copy", "<head@0> <body@0> \"\ufffd\" <!-- c --> \"\u00a9\"");
        yield return () =>
            (
                "&#128;&amp;<svg viewbox='0 0 1 1' xlink:href=x xml:lang=en><!-- c --><!DOCTYPE x><iframe><b></iframe><i><title>",
                "<head@0> <body@0> \"\u20ac&\" <svg@1/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]> <!-- c --> <iframe@2/svg> <b@1> <i@2> <title@3>"
            );
        yield return () =>
            (
                "<ruby><textarea>\n</u><a b=c d='e' f=\"g\" h><tfoot><!----><template>",
                "<head@0> <body@0> <ruby@1> <textarea@2> \"</u><a b=c d='e' f=\"g\" h><tfoot><!----><template>\""
            );
        yield return () =>
            (
                "</fieldset><wbr><template></form>x<script><svg>",
                "<head@0> <body@0> <wbr@1> <template@1> \"x\" <script@2> \"<svg>\""
            );
        yield return () =>
            (
                "<table><col><a/b><u><textarea></tt><script>//</scr</script><li a=1 b><!---><!-->",
                "<head@0> <body@0> <a@1[b=]> <u@2> <textarea@3> \"</tt><script>//</scr</script><li a=1 b><!---><!-->\" <table@1> <colgroup@2> <col@3>"
            );
        yield return () => ("</svg></tfoot><area>", "<head@0> <body@0> <area@1>");
        yield return () =>
            ("<annotation-xml><td></input><noscript>", "<head@0> <body@0> <annotation-xml@1> <noscript@2>");
        yield return () =>
            (
                "<hr></br><!-->&notit;<x-y></path><center></select></br>",
                "<head@0> <body@0> <hr@1> <br@1> <!----> \"\u00acit;\" <x-y@1> <center@2> <br@3>"
            );
        yield return () => ("&copy&#65<b a=1 b><param>", "<head@0> <body@0> \"\u00a9A\" <b@1[a=1,b=]> <param@2>");
        yield return () => ("<textarea>\n<!-->  <ruby>", "<head@0> <body@0> <textarea@1> \"<!-->  <ruby>\"");
        yield return () =>
            (
                "&copy=</p ></desc><svg>  \t<option></form><a b='c",
                "<head@0> <body@0> \"\u00a9=\" <p@1> <svg@1/svg> \"  \t\" <option@2/svg>"
            );
        yield return () => ("</path><script>", "<head@0> <script@1> <body@0>");
        yield return () =>
            (
                "<a b='c'd></foreignObject><rt>&unknown;</rt></annotation-xml><keygen>",
                "<head@0> <body@0> <a@1[b=c,d=]> <rt@2> \"&unknown;\" <keygen@2>"
            );
        yield return () =>
            (
                "&nbsp;<template><td>x</template><h3><col><!DOCTYPE x>&#x;</p></area>&nbsp;",
                "<head@0> <body@0> \"\u00a0\" <template@1> <td@2> \"x\" <h3@1> \"&#x;\" <p@2> \"\u00a0\""
            );
        yield return () =>
            (
                "<ul><svg viewbox='0 0 1 1' xlink:href=x xml:lang=en>\t<noembed></noembed><a b='c",
                "<head@0> <body@0> <ul@1> <svg@2/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]> \"\t\" <noembed@3/svg>"
            );
        yield return () =>
            (
                "<address><title a=1 b><col><b/><p\n><form>",
                "<head@0> <body@0> <address@1> <title@2[a=1,b=]> \"<col><b/><p\n><form>\""
            );
        yield return () =>
            (
                "</tfoot></desc><caption></noscript><ul><button><!-- c -->",
                "<head@0> <body@0> <ul@1> <button@2> <!-- c -->"
            );
        yield return () =>
            (
                "<textarea>\n<col a=1 b></thead></svg><noframes><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><fieldset><head><xmp>",
                "<head@0> <body@0> <textarea@1> \"<col a=1 b></thead></svg><noframes><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><fieldset><head><xmp>\""
            );
        yield return () =>
            ("</ol><h1>&#x41;<meta>&copy<3<font>", "<head@0> <body@0> <h1@1> \"A\" <meta@2> \"\u00a9<3\" <font@2>");
        yield return () =>
            (
                "<desc></nobr><table/></path>&nbsp;<!--><math definitionurl=q><annotation-xml>",
                "<head@0> <body@0> <desc@1> \"\u00a0\" <math@2/math[definitionURL=q]> <annotation-xml@3/math> <table@2> <!---->"
            );
        yield return () => ("</body></div>&#128;\t</desc><a a=1 b>", "<head@0> <body@0> \"\u20ac\t\" <a@1[a=1,b=]>");
        yield return () =>
            (
                "</button><p/>&#x;<noscript a=1 b><math><!--a--!></td><3",
                "<head@0> <body@0> <p@1> \"&#x;\" <noscript@2[a=1,b=]> <math@3/math> <!--a--> \"<3\""
            );
        yield return () =>
            (
                "</tfoot><a href=\"?x=1&copy=2\"><!DOCTYPE x>&#xD800;",
                "<head@0> <body@0> <a@1[href=?x=1&copy=2]> \"\ufffd\""
            );
        yield return () =>
            ("<!--a--!>\t</base><ul><keygen>&#x110000;<td>", "<head@0> <body@0> <ul@1> <keygen@2> \"\ufffd\"");
        yield return () =>
            (
                "</annotation-xml></marquee><a b=c d='e' f=\"g\" h><!--><select><option>a</select><marquee></select><script>",
                "<head@0> <body@0> <a@1[b=c,d=e,f=g,h=]> <!----> <select@2> <option@3> \"a\" <marquee@2> <script@3>"
            );
        yield return () =>
            (
                "<marquee><noscript/><p><p id=a id=b class=C CLASS=d><ol><iframe><script><source><![CDATA[z]]><em a=1 b>",
                "<head@0> <body@0> <marquee@1> <noscript@2> <p@3> <p@3[id=a,class=C]> <ol@3> <iframe@4> \"<script><source><![CDATA[z]]><em a=1 b>\""
            );
        yield return () => ("</tt><marquee>", "<head@0> <body@0> <marquee@1>");
        yield return () => ("<!-->&notit;", "<head@0> <body@0> \"\u00acit;\"");
        yield return () =>
            ("<caption>  &#x;<rp><annotation-xml>", "<head@0> <body@0> \"  &#x;\" <rp@1> <annotation-xml@2>");
        yield return () =>
            (
                "<hr></></template><hr><caption><button><rp></th><a b='c",
                "<head@0> <body@0> <hr@1> <hr@1> <button@1> <rp@2>"
            );
        yield return () => ("</rb><col></path><thead><embed></param>", "<head@0> <body@0> <embed@1>");
        yield return () =>
            (
                "<big></base><textarea>\n</span><meta></thead><textarea><pre>\n",
                "<head@0> <body@0> <big@1> <textarea@2> \"</span><meta></thead><textarea><pre>\n\""
            );
        yield return () =>
            ("<pre><center a=1 b><a b='c'd>", "<head@0> <body@0> <pre@1> <center@2[a=1,b=]> <a@3[b=c,d=]>");
        yield return () =>
            (
                "</></menu><svg viewbox='0 0 1 1' xlink:href=x xml:lang=en><style>a{}</style></rtc></ a><caption>&notit;<p\n>",
                "<head@0> <body@0> <svg@1/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]> <style@2/svg> \"a{}\" <!-- a--> <caption@2/svg> \"\u00acit;\" <p@1>"
            );
        yield return () =>
            (
                "<a href=\"?x=1&amp=2\"></rt><h1 a=1 b><dd>&copy</>",
                "<head@0> <body@0> <a@1[href=?x=1&amp=2]> <h1@2[a=1,b=]> <dd@3> \"\u00a9\""
            );
        yield return () => ("<rb></pre><noembed></noembed>", "<head@0> <body@0> <rb@1> <noembed@2>");
        yield return () => ("<rt/></li><foreignObject></desc>", "<head@0> <body@0> <rt@1> <foreignobject@2>");
        yield return () => ("</form><option>", "<head@0> <body@0> <option@1>");
        yield return () =>
            (
                "\n<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\">",
                "<head@0> <body@0>"
            );
        yield return () => ("<template><hr a=1 b>", "<head@0> <template@1> <hr@2[a=1,b=]> <body@0>");
        yield return () =>
            (
                "<a href=\"?x=1&amp=2\"></pre></tr><!---><!--><p \u00c4\u00d6=1><pre>\n<noframes a=1 b><![CDATA[z]]>&#x;",
                "<head@0> <body@0> <a@1[href=?x=1&amp=2]> <!----> <!----> <p@2[\u00c4\u00d6=1]> <pre@2> <noframes@3[a=1,b=]> \"<![CDATA[z]]>&#x;\""
            );
        yield return () => ("</hr></dt>", "<head@0> <body@0>");
        yield return () =>
            ("</noscript></area></span></mi>  <meta a=1 b><a b='c", "<head@0> <meta@1[a=1,b=]> <body@0>");
        yield return () => ("</center></nobr>&unknown;</template>", "<head@0> <body@0> \"&unknown;\"");
        yield return () =>
            (
                "</math><fieldset>x<textarea>\n&#x;<a/b></xmp><tfoot></listing></ruby><a b='c",
                "<head@0> <body@0> <fieldset@1> \"x\" <textarea@2> \"&#x;<a/b></xmp><tfoot></listing></ruby><a b='c\""
            );
        yield return () =>
            (
                "<p id=a id=b class=C CLASS=d></><table><col><textarea>\n</dl><x-y><center>",
                "<head@0> <body@0> <p@1[id=a,class=C]> <textarea@1> \"</dl><x-y><center>\" <table@1> <colgroup@2> <col@3>"
            );
        yield return () => ("<colgroup>&unknown;", "<head@0> <body@0> \"&unknown;\"");
        yield return () =>
            (
                "<object></image><th><p/><input></template><script>a</script><a b='c",
                "<head@0> <body@0> <object@1> <p@2> <input@3> <script@3> \"a\""
            );
        yield return () =>
            (
                "<![CDATA[z]]><link><a b=></address><base><fieldset a=1 b/><font>",
                "<head@0> <link@1> <body@0> <a@1[b=]> <base@2> <fieldset@2[a=1,b=]> <font@3>"
            );
        yield return () =>
            ("<iframe><b></iframe><rt><svg><s>", "<head@0> <body@0> <iframe@1> \"<b>\" <rt@1> <svg@2/svg> <s@2>");
        yield return () => ("<li a=1 b><select><a b='c", "<head@0> <body@0> <li@1[a=1,b=]> <select@2>");
        yield return () =>
            (
                "</annotation-xml></fieldset>&#x;&#xD800;&#128;&nbsp;</th></table>",
                "<head@0> <body@0> \"&#x;\ufffd\u20ac\u00a0\""
            );
        yield return () => ("</param><br/><br/><!---><meta>", "<head@0> <body@0> <br@1> <br@1> <!----> <meta@1>");
        yield return () =>
            ("<a b=c d='e' f=\"g\" h><a b='c'd></applet>", "<head@0> <body@0> <a@1[b=c,d=e,f=g,h=]> <a@1[b=c,d=]>");
        yield return () =>
            (
                "<tbody><menu><applet a=1 b></tfoot><iframe><b></iframe></dt><tbody a=1 b><title><thead><h3>",
                "<head@0> <body@0> <menu@1> <applet@2[a=1,b=]> <iframe@3> \"<b>\" <title@3> \"<thead><h3>\""
            );
        yield return () =>
            ("<rt></listing><a href=\"?x=1&copy=2\"></br>", "<head@0> <body@0> <rt@1> <a@2[href=?x=1&copy=2]> <br@3>");
        yield return () =>
            ("</optgroup><fieldset></link>\t<desc></p x>", "<head@0> <body@0> <fieldset@1> \"\t\" <desc@2> <p@3>");
        yield return () =>
            ("<form><li><ruby><wbr a=1 b>", "<head@0> <body@0> <form@1> <li@2> <ruby@3> <wbr@4[a=1,b=]>");
        yield return () => ("<textarea>a&amp;<b></textarea><!-->", "<head@0> <body@0> <textarea@1> \"a&<b>\" <!---->");
        yield return () =>
            (
                "<span><!--a--!><math definitionurl=q><a href=\"?x=1&copy=2\"><!DOCTYPE x>",
                "<head@0> <body@0> <span@1> <!--a--> <math@2/math[definitionURL=q]> <a@3/math[href=?x=1&copy=2]>"
            );
        yield return () => ("</ol><textarea>a&amp;<b></textarea>", "<head@0> <body@0> <textarea@1> \"a&<b>\"");
        yield return () =>
            (
                "</address><big>&copy=</param><listing><noframes></dd>",
                "<head@0> <body@0> <big@1> \"\u00a9=\" <listing@2> <noframes@3> \"</dd>\""
            );
        yield return () =>
            (
                "\n<nobr a=1 b></ruby>&#128;<math/><p id=a id=b class=C CLASS=d>x</ol>&copy</rtc>",
                "<head@0> <body@0> <nobr@1[a=1,b=]> \"\u20ac\" <math@2/math> <p@2[id=a,class=C]> \"x\u00a9\""
            );
        yield return () =>
            ("<u><annotation-xml><em></pre></wbr></>", "<head@0> <body@0> <u@1> <annotation-xml@2> <em@3>");
        yield return () =>
            (
                "<p\n></xmp>&unknown;<select><option>a</select><option><a b='c'd></code><svg viewbox='0 0 1 1' xlink:href=x xml:lang=en>&copy",
                "<head@0> <body@0> <p@1> \"&unknown;\" <select@2> <option@3> \"a\" <option@2> <a@3[b=c,d=]> <svg@4/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]> \"\u00a9\""
            );
        yield return () => ("</menu><xmp><b></xmp>", "<head@0> <body@0> <xmp@1> \"<b>\"");
        yield return () => ("<title><style></br></u>", "<head@0> <title@1> \"<style></br></u>\" <body@0>");
        yield return () =>
            (
                "<param></math><![CDATA[z]]><span><a b=c d='e' f=\"g\" h>&nbsp;",
                "<head@0> <body@0> <param@1> <!--[CDATA[z]]--> <span@1> <a@2[b=c,d=e,f=g,h=]> \"\u00a0\""
            );
        yield return () =>
            (
                "<html/></template><th a=1 b><wbr/><a b=>&copy=&#x80;<p \u00c4\u00d6=1></small><pre>",
                "<head@0> <body@0> <wbr@1> <a@1[b=]> \"\u00a9=\u20ac\" <p@2[\u00c4\u00d6=1]> <pre@2>"
            );
        yield return () =>
            (
                "<u><script><script>//</scr</script><meta/><marquee><!-- c --><thead>&AMP;<tfoot>",
                "<head@0> <body@0> <u@1> <script@2> \"<script>//</scr\" <meta@2> <marquee@2> <!-- c --> \"&\""
            );
        yield return () =>
            (
                "<object>&copy<a><table><col><svg viewbox='0 0 1 1' xlink:href=x xml:lang=en>",
                "<head@0> <body@0> <object@1> \"\u00a9\" <a@2> <svg@3/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]> <table@3> <colgroup@4> <col@5>"
            );
        yield return () =>
            (
                "&#x80;</head><textarea>\n<a b='c'd></em><a b c=d e></math>",
                "<head@0> <body@0> \"\u20ac\" <textarea@1> \"<a b='c'd></em><a b c=d e></math>\""
            );
        yield return () =>
            (
                "<template/><math definitionurl=q>  \t<li>\t<math>",
                "<head@0> <template@1> <math@2/math[definitionURL=q]> \"  \t\" <li@2> \"\t\" <math@3/math> <body@0>"
            );
        yield return () =>
            (
                "<rb a=1 b><x-y><strike></embed><script>//</scr</script><template><td>x</template><object></h1>",
                "<head@0> <body@0> <rb@1[a=1,b=]> <x-y@2> <strike@3> <script@4> \"//</scr\" <template@4> <td@5> \"x\" <object@4>"
            );
        yield return () =>
            (
                "<svg viewbox='0 0 1 1' xlink:href=x xml:lang=en><!DOCTYPE x>",
                "<head@0> <body@0> <svg@1/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]>"
            );
        yield return () => ("  <a b=c d='e' f=\"g\" h>", "<head@0> <body@0> <a@1[b=c,d=e,f=g,h=]>");
        yield return () => ("&#x80;&notit;<hr>", "<head@0> <body@0> \"\u20ac\u00acit;\" <hr@1>");
        yield return () => ("</param><small><iframe><a b='c", "<head@0> <body@0> <small@1> <iframe@2> \"<a b='c\"");
        yield return () =>
            (
                "<a b c=d e><a/b><!--a--!></foreignObject></><textarea><listing><p>",
                "<head@0> <body@0> <a@1[b=,c=d,e=]> <a@1[b=]> <!--a--> <textarea@2> \"<listing><p>\""
            );
        yield return () =>
            (
                "<!--a--!><textarea><annotation-xml><x-y>&#x110000;<pre><head><strike/><select><option>a</select></style>",
                "<head@0> <body@0> <textarea@1> \"<annotation-xml><x-y>\ufffd<pre><head><strike/><select><option>a</select></style>\""
            );
        yield return () =>
            (
                "</textarea><colgroup a=1 b></code><a b=><marquee><optgroup>",
                "<head@0> <body@0> <a@1[b=]> <marquee@2> <optgroup@3>"
            );
        yield return () =>
            (
                "<p id=a id=b class=C CLASS=d>\n<embed a=1 b><script>a</script></desc>x</col><option>&nbsp;</area>",
                "<head@0> <body@0> <p@1[id=a,class=C]> \"\n\" <embed@2[a=1,b=]> <script@2> \"a\" \"x\" <option@2> \"\u00a0\""
            );
        yield return () =>
            (
                "<!----></body>&nbsp;<foreignObject><template><td>x</template><dt>",
                "<head@0> <body@0> \"\u00a0\" <foreignobject@1> <template@2> <td@3> \"x\" <dt@2>"
            );
        yield return () => ("<style>", "<head@0> <style@1> <body@0>");
        yield return () =>
            (
                "<a b=c d='e' f=\"g\" h><u a=1 b><noscript><title>a&amp;b</title><i><source>",
                "<head@0> <body@0> <a@1[b=c,d=e,f=g,h=]> <u@2[a=1,b=]> <noscript@3> <title@4> \"a&b\" <i@4> <source@5>"
            );
        yield return () =>
            (
                "</dd><svg viewbox='0 0 1 1' xlink:href=x xml:lang=en><table><a b c=d e><b><pre>\n<section><head></form>",
                "<head@0> <body@0> <svg@1/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]> <a@1[b=,c=d,e=]> <b@2> <pre@3> <section@4> <table@1>"
            );
        yield return () =>
            (
                "<small><colgroup a=1 b></textarea><annotation-xml></template><xmp><b></xmp><a href=\"?x=1&amp=2\"><!-->",
                "<head@0> <body@0> <small@1> <annotation-xml@2> <xmp@3> \"<b>\" <a@3[href=?x=1&amp=2]> <!---->"
            );
        yield return () =>
            (
                "<math><u></ul><base a=1 b><p\n><dd>&amp;</thead>\n<rtc>",
                "<head@0> <body@0> <math@1/math> <u@1> <base@2[a=1,b=]> <p@2> <dd@2> \"&\n\" <rtc@3>"
            );
        yield return () =>
            (
                "&nbsp;<input value=\"a&amp;b\" disabled><template><td>x</template><area>&unknown;",
                "<head@0> <body@0> \"\u00a0\" <input@1[value=a&b,disabled=]> <template@1> <td@2> \"x\" <area@1> \"&unknown;\""
            );
        yield return () =>
            (
                "</ a></template><menu><ul></foreignObject><section><strike>",
                "<head@0> <body@0> <menu@1> <ul@2> <section@3> <strike@4>"
            );
        yield return () => ("</div></mi><fieldset><ul>", "<head@0> <body@0> <fieldset@1> <ul@2>");
        yield return () =>
            ("</col><template><td>x</template><!--a--!>", "<head@0> <template@1> <td@2> \"x\" <!--a--> <body@0>");
        yield return () => ("<a/b></button><base><body><path>", "<head@0> <body@0> <a@1[b=]> <base@2> <path@2>");
        yield return () =>
            ("<dd>\n<em>&#128;<math><a>", "<head@0> <body@0> <dd@1> \"\n\" <em@2> \"\u20ac\" <math@3/math> <a@4/math>");
        yield return () =>
            (
                "</tfoot><thead><tfoot><textarea>a&amp;<b></textarea><foreignObject><param></table>",
                "<head@0> <body@0> <textarea@1> \"a&<b>\" <foreignobject@1> <param@2>"
            );
        yield return () => ("&#x;</p x><!----><noembed>", "<head@0> <body@0> \"&#x;\" <p@1> <!----> <noembed@1>");
        yield return () => ("<font></tr>  </th></keygen><option>", "<head@0> <body@0> <font@1> \"  \" <option@2>");
        yield return () =>
            (
                "</dd><marquee></tfoot><foreignObject></p ><template><td>x</template><template><td>x</template>",
                "<head@0> <body@0> <marquee@1> <foreignobject@2> <p@3> <template@3> <td@4> \"x\" <template@3> <td@4> \"x\""
            );
        yield return () =>
            (
                "<tr><pre>\n<3<area a=1 b><desc><annotation-xml></menu></iframe>&#128;</rtc>",
                "<head@0> <body@0> <pre@1> \"<3\" <area@2[a=1,b=]> <desc@2> <annotation-xml@3> \"\u20ac\""
            );
        yield return () =>
            (
                "<script>//</scr</script><textarea>a&amp;<b></textarea><iframe><b></iframe><a b='c",
                "<head@0> <script@1> \"//</scr\" <body@0> <textarea@1> \"a&<b>\" <iframe@1> \"<b>\""
            );
        yield return () =>
            (
                "<br/><source/><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\">  </link><3</script></base><!----></title>",
                "<head@0> <body@0> <br@1> <source@1> \"  <3\" <!---->"
            );
        yield return () => ("</table></img>", "<head@0> <body@0>");
        yield return () =>
            (
                "<optgroup><a href=\"?x=1&copy=2\"><h1><pre>\n</table><mi a=1 b><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><tfoot><![CDATA[z]]>",
                "<head@0> <body@0> <optgroup@1> <a@2[href=?x=1&copy=2]> <h1@3> <pre@4> <mi@5[a=1,b=]> <!--[CDATA[z]]-->"
            );
        yield return () =>
            (
                "<s></noscript><a href=\"?x=1&copy=2\"><svg><table></a><xmp><b></xmp><!--->",
                "<head@0> <body@0> <s@1> <a@2[href=?x=1&copy=2]> <svg@3/svg> <xmp@3> \"<b>\" <table@3> <!---->"
            );
        yield return () => ("</area><a href=\"?x=1&copy=2\">", "<head@0> <body@0> <a@1[href=?x=1&copy=2]>");
        yield return () =>
            ("<annotation-xml><!--a--!><ul><dl>", "<head@0> <body@0> <annotation-xml@1> <!--a--> <ul@2> <dl@3>");
        yield return () => ("&copy=<br/><p\n>", "<head@0> <body@0> \"\u00a9=\" <br@1> <p@1>");
        yield return () =>
            (
                "<big><em><![CDATA[z]]><ruby a=1 b></noframes>&#x41;</dl><s><a b='c",
                "<head@0> <body@0> <big@1> <em@2> <!--[CDATA[z]]--> <ruby@3[a=1,b=]> \"A\" <s@4>"
            );
        yield return () =>
            (
                "<a b c=d e><dl></svg><embed>&amp;<math>",
                "<head@0> <body@0> <a@1[b=,c=d,e=]> <dl@2> <embed@3> \"&\" <math@3/math>"
            );
        yield return () =>
            (
                "<small><table><button><i></caption><hr><textarea>a&amp;<b></textarea><section><td a=1 b>",
                "<head@0> <body@0> <small@1> <button@2> <i@3> <hr@4> <textarea@4> \"a&<b>\" <section@4> <table@2> <tbody@3> <tr@4> <td@5[a=1,b=]>"
            );
        yield return () =>
            (
                "<b><math><font a=1 b></svg><!--a--!><a b='c'd>",
                "<head@0> <body@0> <b@1> <math@2/math> <font@3/math[a=1,b=]> <!--a--> <a@4/math[b=c,d=]>"
            );
        yield return () =>
            (
                "</optgroup><title>a&amp;b</title><menu><!--><rb><area a=1 b>",
                "<head@0> <title@1> \"a&b\" <body@0> <menu@1> <!----> <rb@2> <area@3[a=1,b=]>"
            );
        yield return () =>
            (
                "</noframes><big></h1></html><meta></body></script><p\n><a b='c",
                "<head@0> <body@0> <big@1> <meta@2> <p@2>"
            );
        yield return () =>
            (
                "<p\n><colgroup><noembed><A:B><div @a=1 :b=2>&#x;<foreignObject>",
                "<head@0> <body@0> <p@1> <noembed@2> \"<A:B><div @a=1 :b=2>&#x;<foreignObject>\""
            );
        yield return () => ("<button></col></annotation-xml>&#x41;</colgroup>", "<head@0> <body@0> <button@1> \"A\"");
        yield return () =>
            (
                "<select><option>a</select><code></s>&#65</dl><object><!--a--!>  ",
                "<head@0> <body@0> <select@1> <option@2> \"a\" <code@1> \"A\" <object@2> <!--a--> \"  \""
            );
        yield return () => ("&copy<ruby></option><div></rb>", "<head@0> <body@0> \"\u00a9\" <ruby@1> <div@2>");
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\">  <template><td>x</template><script>a</script></pre><script>a</script>",
                "<head@0> <template@1> <td@2> \"x\" <script@1> \"a\" <script@1> \"a\" <body@0>"
            );
        yield return () =>
            (
                "<a href=\"?x=1&copy=2\"><![CDATA[z]]><listing/><source><svg>&notit;</noscript>&amp;</head><html>",
                "<head@0> <body@0> <a@1[href=?x=1&copy=2]> <!--[CDATA[z]]--> <listing@2> <source@3> <svg@3/svg> \"\u00acit;&\" <html@4/svg>"
            );
        yield return () =>
            (
                "</noframes></noframes></div><keygen a=1 b><a/b></br><i></rtc><!-->",
                "<head@0> <body@0> <keygen@1[a=1,b=]> <a@1[b=]> <br@2> <i@2> <!---->"
            );
        yield return () => ("</h1><caption>&#x41;", "<head@0> <body@0> \"A\"");
        yield return () =>
            (
                "<3<a href=\"?x=1&copy=2\"><rt><a b=><ol><a><head>",
                "<head@0> <body@0> \"<3\" <a@1[href=?x=1&copy=2]> <rt@2> <a@1[b=]> <ol@1> <a@2[b=]> <a@2>"
            );
        yield return () => ("</caption><strike a=1 b><!--><a b='c", "<head@0> <body@0> <strike@1[a=1,b=]> <!---->");
        yield return () =>
            (
                "</p ><p \u00c4\u00d6=1><param>\t<title>a&amp;b</title>",
                "<head@0> <body@0> <p@1[\u00c4\u00d6=1]> <param@2> \"\t\" <title@2> \"a&b\""
            );
        yield return () => ("<embed><rp></nobr>", "<head@0> <body@0> <embed@1> <rp@1>");
        yield return () => ("a&b<hr>", "<head@0> <body@0> \"a&b\" <hr@1>");
        yield return () =>
            (
                "<rt>&#x110000;<style></form><dd><col></noframes></rtc><th><A:B>",
                "<head@0> <body@0> <rt@1> \"\ufffd\" <style@2> \"</form><dd><col></noframes></rtc><th><A:B>\""
            );
        yield return () =>
            (
                "<style a=1 b><path><title>a&amp;b</title></iframe><ul/><h1><wbr></meta><div>",
                "<head@0> <style@1[a=1,b=]> \"<path><title>a&amp;b</title></iframe><ul/><h1><wbr></meta><div>\" <body@0>"
            );
        yield return () => ("&#65<div></noframes><path>", "<head@0> <body@0> \"A\" <div@1> <path@2>");
        yield return () => ("</area></svg></tt><rb a=1 b>", "<head@0> <body@0> <rb@1[a=1,b=]>");
        yield return () =>
            (
                "&#x110000;<rt><tbody><template><td>x</template><meta>",
                "<head@0> <body@0> \"\ufffd\" <rt@1> <template@2> <td@3> \"x\" <meta@2>"
            );
        yield return () =>
            (
                "<rt><button></script><big><!----><pre></keygen><colgroup a=1 b>",
                "<head@0> <body@0> <rt@1> <button@2> <big@3> <!----> <pre@4>"
            );
        yield return () =>
            (
                "&copy=<noscript><marquee><br/><title></col>&#x80;",
                "<head@0> <body@0> \"\u00a9=\" <noscript@1> <marquee@2> <br@3> <title@3> \"</col>\u20ac\""
            );
        yield return () => ("</p x>", "<head@0> <body@0>");
        yield return () =>
            (
                "<iframe></optgroup><address>\t</li><noscript>a&b",
                "<head@0> <body@0> <iframe@1> \"</optgroup><address>\t</li><noscript>a&b\""
            );
        yield return () => ("&unknown;\t<rp>", "<head@0> <body@0> \"&unknown;\t\" <rp@1>");
        yield return () => ("</small><iframe a=1 b/>", "<head@0> <body@0> <iframe@1[a=1,b=]>");
        yield return () =>
            (
                "<mi></p ></p ><wbr><option><noframes>",
                "<head@0> <body@0> <mi@1> <p@2> <p@2> <wbr@2> <option@2> <noframes@3>"
            );
        yield return () => ("</caption><caption></p></a><a b='c", "<head@0> <body@0> <p@1>");
        yield return () =>
            (
                "&#x80;&#128;<path><noscript/><caption><s></source><base><tr>",
                "<head@0> <body@0> \"\u20ac\u20ac\" <path@1> <noscript@2> <s@3> <base@4>"
            );
        yield return () => ("<!---></><a b='c", "<head@0> <body@0>");
        yield return () => ("<xmp></embed></br>&unknown;", "<head@0> <body@0> <xmp@1> \"</embed></br>&unknown;\"");
        yield return () =>
            (
                "</tt>&nbsp;<table><tfoot><3<li></head></source></noframes>",
                "<head@0> <body@0> \"\u00a0<3\" <li@1> <table@1> <tfoot@2>"
            );
        yield return () =>
            ("</link><tr><applet><fieldset><option></html>", "<head@0> <body@0> <applet@1> <fieldset@2> <option@3>");
        yield return () =>
            (
                "<rtc></big><svg><h3>&unknown;</caption><link><noembed>",
                "<head@0> <body@0> <rtc@1> <svg@2/svg> <h3@2> \"&unknown;\" <link@3> <noembed@3>"
            );
        yield return () =>
            ("&#x;<a b=><listing></marquee><input>", "<head@0> <body@0> \"&#x;\" <a@1[b=]> <listing@2> <input@3>");
        yield return () =>
            ("<script><body>&#x80;<strike>&#x80;", "<head@0> <script@1> \"<body>&#x80;<strike>&#x80;\" <body@0>");
        yield return () => ("<meta><title a=1 b>", "<head@0> <meta@1> <title@1[a=1,b=]> <body@0>");
        yield return () =>
            (
                "<a/b><dl></math><xmp><b></xmp><ul a=1 b><template><td>x</template></template><dl><!-->",
                "<head@0> <body@0> <a@1[b=]> <dl@2> <xmp@3> \"<b>\" <ul@3[a=1,b=]> <template@4> <td@5> \"x\" <dl@4> <!---->"
            );
        yield return () =>
            (
                "</a><html><pre></th><iframe><b></iframe></image></tt></br>",
                "<head@0> <body@0> <pre@1> <iframe@2> \"<b>\" <br@2>"
            );
        yield return () =>
            ("<ul><!--a--!><desc><section><a b='c", "<head@0> <body@0> <ul@1> <!--a--> <desc@2> <section@3>");
        yield return () => ("</keygen>&#xD800;</address><x-y>", "<head@0> <body@0> \"\ufffd\" <x-y@1>");
        yield return () => ("<p/><title>", "<head@0> <body@0> <p@1> <title@2>");
        yield return () => ("</h3><pre>\n<div><a b c=d e>", "<head@0> <body@0> <pre@1> <div@2> <a@3[b=,c=d,e=]>");
        yield return () => ("<li></em><col/><keygen></table><col></hr>", "<head@0> <body@0> <li@1> <keygen@2>");
        yield return () =>
            (
                "</mi>&#x110000;<tfoot>&unknown;<math definitionurl=q><script><template><td>x</template>",
                "<head@0> <body@0> \"\ufffd&unknown;\" <math@1/math[definitionURL=q]> <script@2/math> <template@3/math> <td@4/math> \"x\""
            );
        yield return () => ("</annotation-xml><head><annotation-xml>", "<head@0> <body@0> <annotation-xml@1>");
        yield return () => ("<xmp><b></xmp></ a><img>", "<head@0> <body@0> <xmp@1> \"<b>\" <!-- a--> <img@1>");
        yield return () =>
            (
                "<keygen><tt a=1 b><small a=1 b><a b c=d e></br><keygen>&unknown;",
                "<head@0> <body@0> <keygen@1> <tt@1[a=1,b=]> <small@2[a=1,b=]> <a@3[b=,c=d,e=]> <br@4> <keygen@4> \"&unknown;\""
            );
        yield return () => ("</option><a/b><desc>", "<head@0> <body@0> <a@1[b=]> <desc@2>");
        yield return () =>
            (
                "</th></br></small><marquee><param a=1 b><style>a{}</style></br>",
                "<head@0> <body@0> <br@1> <marquee@1> <param@2[a=1,b=]> <style@2> \"a{}\" <br@2>"
            );
        yield return () => ("</p><iframe><b></iframe>&copy=", "<head@0> <body@0> <iframe@1> \"<b>\" \"\u00a9=\"");
        yield return () =>
            (
                "<a/b><script>//</scr</script></script><tbody></wbr>",
                "<head@0> <body@0> <a@1[b=]> <script@2> \"//</scr\""
            );
        yield return () =>
            (
                "</p ><h3>\n<div/><p \u00c4\u00d6=1><a><thead><head></input>",
                "<head@0> <body@0> <h3@1> \"\n\" <div@2> <p@3[\u00c4\u00d6=1]> <a@4>"
            );
        yield return () =>
            (
                "<math definitionurl=q><!--a--!><embed></listing><ul><noframes><noembed></noembed>",
                "<head@0> <body@0> <math@1/math[definitionURL=q]> <!--a--> <embed@1> <ul@1> <noframes@2> \"<noembed></noembed>\""
            );
        yield return () =>
            (
                "</option><noscript></fieldset>&#x41;<svg viewbox='0 0 1 1' xlink:href=x xml:lang=en>",
                "<head@0> <noscript@1> <body@0> \"A\" <svg@1/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]>"
            );
        yield return () =>
            (
                "<input value=\"a&amp;b\" disabled><3<area>",
                "<head@0> <body@0> <input@1[value=a&b,disabled=]> \"<3\" <area@1>"
            );
        yield return () =>
            (
                "<ul><pre></font>&notit;<!DOCTYPE x></area><rt></body></span>",
                "<head@0> <body@0> <ul@1> <pre@2> \"\u00acit;\" <rt@3>"
            );
        yield return () => ("</marquee><!--a--!>", "<head@0> <body@0>");
        yield return () =>
            (
                "<wbr><p \u00c4\u00d6=1><object>&unknown;<3<hr>",
                "<head@0> <body@0> <wbr@1> <p@1[\u00c4\u00d6=1]> <object@2> \"&unknown;<3\" <hr@3>"
            );
        yield return () =>
            (
                "<button>&nbsp;</img><3</title><3</foreignObject></s></small>",
                "<head@0> <body@0> <button@1> \"\u00a0<3<3\""
            );
        yield return () => ("</image><source><path></button>&#x;", "<head@0> <body@0> <source@1> <path@1> \"&#x;\"");
        yield return () =>
            (
                "<iframe><tfoot><input></br><template><image></></colgroup><style>",
                "<head@0> <body@0> <iframe@1> \"<tfoot><input></br><template><image></></colgroup><style>\""
            );
        yield return () => ("<span><applet><x-y>", "<head@0> <body@0> <span@1> <applet@2> <x-y@3>");
        yield return () =>
            ("<h3></p x><noembed></noembed><p><3", "<head@0> <body@0> <h3@1> <p@2> <noembed@2> <p@2> \"<3\"");
        yield return () => ("&copy=&#128;<applet><dt>", "<head@0> <body@0> \"\u00a9=\u20ac\" <applet@1> <dt@2>");
        yield return () => ("<td>&#x41;", "<head@0> <body@0> \"A\"");
        yield return () =>
            (
                "<big>&#128;<input value=\"a&amp;b\" disabled>",
                "<head@0> <body@0> <big@1> \"\u20ac\" <input@2[value=a&b,disabled=]>"
            );
        yield return () =>
            (
                "<strike><a><script>a</script><script>//</scr</script><em><address>&#x;",
                "<head@0> <body@0> <strike@1> <a@2> <script@3> \"a\" <script@3> \"//</scr\" <em@3> <address@4> \"&#x;\""
            );
        yield return () => ("<ul>\n</menu></wbr>", "<head@0> <body@0> <ul@1> \"\n\"");
        yield return () => ("<!DOCTYPE x>", "<head@0> <body@0>");
        yield return () =>
            (
                "</tt></noframes><desc><title>a&amp;b</title><noembed></noembed><!DOCTYPE x><p><title><colgroup>",
                "<head@0> <body@0> <desc@1> <title@2> \"a&b\" <noembed@2> <p@2> <title@3> \"<colgroup>\""
            );
        yield return () =>
            (
                "<th><tfoot a=1 b><!--><meta>a&b<listing><dt><a b c=d e></select><textarea>\n",
                "<head@0> <body@0> <!----> <meta@1> \"a&b\" <listing@1> <dt@2> <a@3[b=,c=d,e=]> <textarea@4>"
            );
        yield return () =>
            (
                "</dl><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><noscript><big><x-y><math definitionurl=q><listing></option><3",
                "<head@0> <noscript@1> <body@0> <big@1> <x-y@2> <math@3/math[definitionURL=q]> <listing@3> \"<3\""
            );
        yield return () => ("<rp></math><p/><tfoot></menu>", "<head@0> <body@0> <rp@1> <p@2>");
        yield return () =>
            (
                "</p x><rtc><meta><title>a&amp;b</title><applet></><tfoot><input><template>",
                "<head@0> <body@0> <rtc@1> <meta@2> <title@2> \"a&b\" <applet@2> <input@3> <template@3>"
            );
        yield return () => ("<!----><tfoot>", "<head@0> <body@0>");
        yield return () => ("<menu><head>", "<head@0> <body@0> <menu@1>");
        yield return () =>
            (
                "<i><tfoot/><noframes><math definitionurl=q>",
                "<head@0> <body@0> <i@1> <noframes@2> \"<math definitionurl=q>\""
            );
        yield return () =>
            (
                "<p\n></wbr><style>a{}</style><u/><colgroup><select><option>a</select>&#x80;</code></body><input>",
                "<head@0> <body@0> <p@1> <style@2> \"a{}\" <u@2> <select@3> <option@4> \"a\" \"\u20ac\" <input@3>"
            );
        yield return () =>
            ("</th>&#0;<textarea>\n&copy</h3>", "<head@0> <body@0> \"\ufffd\" <textarea@1> \"\u00a9</h3>\"");
        yield return () =>
            (
                "<optgroup><style>a{}</style><b><xmp><b></xmp>",
                "<head@0> <body@0> <optgroup@1> <style@2> \"a{}\" <b@2> <xmp@3> \"<b>\""
            );
        yield return () => ("</tt><optgroup>", "<head@0> <body@0> <optgroup@1>");
        yield return () =>
            (
                "</meta><a href=\"?x=1&amp=2\"><li></p x>&#0;</strike><hr><ol>",
                "<head@0> <body@0> <a@1[href=?x=1&amp=2]> <li@2> <p@3> \"\ufffd\" <hr@3> <ol@3>"
            );
        yield return () => ("</foreignObject><s a=1 b>", "<head@0> <body@0> <s@1[a=1,b=]>");
        yield return () => ("<ol><path><!--><tt>", "<head@0> <body@0> <ol@1> <path@2> <!----> <tt@3>");
        yield return () =>
            ("<!----><li><noembed></noembed></image><dl>", "<head@0> <body@0> <li@1> <noembed@2> <dl@2>");
        yield return () =>
            (
                "<template>a&b</xmp><a b='c'd><p/></u><code>&amp;",
                "<head@0> <template@1> \"a&b\" <a@2[b=c,d=]> <p@3> <code@4> \"&\" <body@0>"
            );
        yield return () =>
            (
                "&#128;</desc><image><pre>\n<button></noembed>&nbsp;<a b c=d e>",
                "<head@0> <body@0> \"\u20ac\" <img@1> <pre@1> <button@2> \"\u00a0\" <a@3[b=,c=d,e=]>"
            );
        yield return () => ("</rp></s>", "<head@0> <body@0>");
        yield return () =>
            (
                "</noembed><source></embed><code><button><strike></ a><img><ruby><col>",
                "<head@0> <body@0> <source@1> <code@1> <button@2> <strike@3> <!-- a--> <img@4> <ruby@4>"
            );
        yield return () =>
            (
                "<style>a{}</style><a/b><select><![CDATA[z]]></ruby><h1><col><pre>\n<image>",
                "<head@0> <style@1> \"a{}\" <body@0> <a@1[b=]> <select@2> <!--[CDATA[z]]--> <h1@3> <pre@4> <img@5>"
            );
        yield return () =>
            (
                "<iframe><li><li><iframe><b></iframe><svg viewbox='0 0 1 1' xlink:href=x xml:lang=en><foreignObject><dt><rt><nobr>",
                "<head@0> <body@0> <iframe@1> \"<li><li><iframe><b>\" <svg@1/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]> <foreignObject@2/svg> <dt@3> <rt@4> <nobr@5>"
            );
        yield return () => ("<link><!-->", "<head@0> <link@1> <!----> <body@0>");
        yield return () =>
            (
                "</colgroup><span><path><a b c=d e><script><base></rb>",
                "<head@0> <body@0> <span@1> <path@2> <a@3[b=,c=d,e=]> <script@4> \"<base></rb>\""
            );
        yield return () => ("<keygen></col></col><p/>&copy=", "<head@0> <body@0> <keygen@1> <p@1> \"\u00a9=\"");
        yield return () =>
            (
                "<!DOCTYPE x><listing>\n<select><option>a</select><textarea>\n",
                "<head@0> <body@0> <listing@1> <select@2> <option@3> \"a\" <textarea@2>"
            );
        yield return () => ("</img></br>", "<head@0> <body@0> <br@1>");
        yield return () => ("\t</>", "<head@0> <body@0>");
        yield return () =>
            (
                "<tbody><ruby><!DOCTYPE x><a b c=d e><desc/><style><script>a</script></>\n<small>",
                "<head@0> <body@0> <ruby@1> <a@2[b=,c=d,e=]> <desc@3> <style@4> \"<script>a</script></>\n<small>\""
            );
        yield return () =>
            ("<a b='c'd><h1><svg/></nobr><div>", "<head@0> <body@0> <a@1[b=c,d=]> <h1@2> <svg@3/svg> <div@3>");
        yield return () =>
            (
                "<noembed><link></colgroup></mi><math>x</></tbody></desc><input value=\"a&amp;b\" disabled>",
                "<head@0> <body@0> <noembed@1> \"<link></colgroup></mi><math>x</></tbody></desc><input value=\"a&amp;b\" disabled>\""
            );
        yield return () => ("<mi>", "<head@0> <body@0> <mi@1>");
        yield return () => ("</source><dt><!---></p><small>", "<head@0> <body@0> <dt@1> <!----> <p@2> <small@2>");
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\">&copy</hr></base>",
                "<head@0> <body@0> \"\u00a9\""
            );
        yield return () => ("<template></h1>", "<head@0> <template@1> <body@0>");
        yield return () =>
            (
                "<big/><!DOCTYPE x></source></input><template><td>x</template><marquee></div></noembed>",
                "<head@0> <body@0> <big@1> <template@2> <td@3> \"x\" <marquee@2>"
            );
        yield return () => ("<style>a&b", "<head@0> <style@1> \"a&b\" <body@0>");
        yield return () =>
            (
                "</fieldset><noembed></noembed><p id=a id=b class=C CLASS=d></ul>&#x80;</col><strike><br a=1 b><link>",
                "<head@0> <body@0> <noembed@1> <p@1[id=a,class=C]> \"\u20ac\" <strike@2> <br@3[a=1,b=]> <link@3>"
            );
        yield return () =>
            (
                "<listing><tbody></thead><img><caption/><foreignObject><template><td>x</template><a href=\"?x=1&copy=2\"><i a=1 b>",
                "<head@0> <body@0> <listing@1> <img@2> <foreignobject@2> <template@3> <td@4> \"x\" <a@3[href=?x=1&copy=2]> <i@4[a=1,b=]>"
            );
        yield return () =>
            (
                "<dd>a&b<!--a--!>&nbsp;</button></tfoot><html>&#x41;",
                "<head@0> <body@0> <dd@1> \"a&b\" <!--a--> \"\u00a0A\""
            );
        yield return () =>
            (
                "<!DOCTYPE x>&#xD800;<thead><ruby><a/><iframe></h3><pre>&amp;<param>",
                "<head@0> <body@0> \"\ufffd\" <ruby@1> <a@2> <iframe@3> \"</h3><pre>&amp;<param>\""
            );
        yield return () =>
            ("&notit;<math definitionurl=q>", "<head@0> <body@0> \"\u00acit;\" <math@1/math[definitionURL=q]>");
        yield return () => ("<h1/><hr>", "<head@0> <body@0> <h1@1> <hr@2>");
        yield return () =>
            (
                "</a></form><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\">&copy<svg viewbox='0 0 1 1' xlink:href=x xml:lang=en><option>&copya&b",
                "<head@0> <body@0> \"\u00a9\" <svg@1/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]> <option@2/svg> \"\u00a9a&b\""
            );
        yield return () => ("<listing></br><3</a><pre>", "<head@0> <body@0> <listing@1> <br@2> \"<3\" <pre@2>");
        yield return () =>
            (
                "<a href=\"?x=1&amp=2\"><p \u00c4\u00d6=1><a b='c",
                "<head@0> <body@0> <a@1[href=?x=1&amp=2]> <p@2[\u00c4\u00d6=1]>"
            );
        yield return () =>
            (
                "<s a=1 b><br/><input value=\"a&amp;b\" disabled><x-y><mi>",
                "<head@0> <body@0> <s@1[a=1,b=]> <br@2> <input@2[value=a&b,disabled=]> <x-y@2> <mi@3>"
            );
        yield return () => ("<caption><dt></table>", "<head@0> <body@0> <dt@1>");
        yield return () =>
            (
                "<a b=c d='e' f=\"g\" h><script>a</script>&nbsp;&#128;<script>a</script><thead></br><a b c=d e><x-y><noscript>",
                "<head@0> <body@0> <a@1[b=c,d=e,f=g,h=]> <script@2> \"a\" \"\u00a0\u20ac\" <script@2> \"a\" <br@2> <a@1[b=,c=d,e=]> <x-y@2> <noscript@3>"
            );
        yield return () => ("<p/></dt>", "<head@0> <body@0> <p@1>");
        yield return () => ("<thead></title>", "<head@0> <body@0>");
        yield return () =>
            (
                "<a><br/><x-y></fieldset>\n&#x41;<ul>&#x110000;",
                "<head@0> <body@0> <a@1> <br@2> <x-y@2> \"\nA\" <ul@3> \"\ufffd\""
            );
        yield return () =>
            (
                "</pre><p \u00c4\u00d6=1><textarea>a&amp;<b></textarea><p id=a id=b class=C CLASS=d></dl><iframe><b></iframe>",
                "<head@0> <body@0> <p@1[\u00c4\u00d6=1]> <textarea@2> \"a&<b>\" <p@1[id=a,class=C]> <iframe@2> \"<b>\""
            );
        yield return () =>
            (
                "<div a=1 b><a href=\"?x=1&copy=2\"><!DOCTYPE x><area></style><menu>",
                "<head@0> <body@0> <div@1[a=1,b=]> <a@2[href=?x=1&copy=2]> <area@3> <menu@3>"
            );
        yield return () =>
            ("<a href=\"?x=1&copy=2\"><a b=></math><li>", "<head@0> <body@0> <a@1[href=?x=1&copy=2]> <a@1[b=]> <li@2>");
        yield return () =>
            (
                "</p x></table>&#x;<td><x-y>&#x110000;<textarea>\n",
                "<head@0> <body@0> \"&#x;\" <x-y@1> \"\ufffd\" <textarea@2>"
            );
        yield return () =>
            (
                "</b></rp><p id=a id=b class=C CLASS=d><object a=1 b>&amp;</em>&notit;</p x><em><base>",
                "<head@0> <body@0> <p@1[id=a,class=C]> <object@2[a=1,b=]> \"&\u00acit;\" <p@3> <em@3> <base@4>"
            );
        yield return () => ("<a><tr>", "<head@0> <body@0> <a@1>");
        yield return () => ("</s><script>a</script>", "<head@0> <script@1> \"a\" <body@0>");
        yield return () =>
            (
                "<script>//</scr</script>&copy<wbr><noembed></noembed><iframe>&#x41;<br></tr></link>",
                "<head@0> <script@1> \"//</scr\" <body@0> \"\u00a9\" <wbr@1> <noembed@1> <iframe@1> \"&#x41;<br></tr></link>\""
            );
        yield return () =>
            (
                "</ol>&notit;<param><optgroup/><menu><dd></textarea><svg viewbox='0 0 1 1' xlink:href=x xml:lang=en><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><b>",
                "<head@0> <body@0> \"\u00acit;\" <param@1> <optgroup@1> <menu@2> <dd@3> <svg@4/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]> <b@4>"
            );
        yield return () => ("&nbsp;<textarea>\n\t<dl>", "<head@0> <body@0> \"\u00a0\" <textarea@1> \"\t<dl>\"");
        yield return () => ("<path><fieldset>", "<head@0> <body@0> <path@1> <fieldset@2>");
        yield return () =>
            (
                "<textarea>\n</b><tfoot><textarea>a&amp;<b></textarea><svg><code><dl><ul/>",
                "<head@0> <body@0> <textarea@1> \"</b><tfoot><textarea>a&<b>\" <svg@1/svg> <code@1> <dl@2> <ul@3>"
            );
        yield return () =>
            (
                "<br/><tbody><3&amp;</h1><noframes></dl></br></desc>",
                "<head@0> <body@0> <br@1> \"<3&\" <noframes@1> \"</dl></br></desc>\""
            );
        yield return () => ("</a></wbr></dl>", "<head@0> <body@0>");
        yield return () =>
            (
                "<param><div a=1 b></textarea><a b=><script></wbr><dt>",
                "<head@0> <body@0> <param@1> <div@1[a=1,b=]> <a@2[b=]> <script@3> \"</wbr><dt>\""
            );
        yield return () =>
            (
                "<rt><iframe><b></iframe><meta><tt></p x></td></br><script>a</script><!--a--!>",
                "<head@0> <body@0> <rt@1> <iframe@2> \"<b>\" <meta@2> <tt@2> <p@3> <br@3> <script@3> \"a\" <!--a-->"
            );
        yield return () =>
            (
                "<button><p\n>\n<center><iframe></base><foreignObject a=1 b><table><rb>",
                "<head@0> <body@0> <button@1> <p@2> \"\n\" <center@2> <iframe@3> \"</base><foreignObject a=1 b><table><rb>\""
            );
        yield return () =>
            ("<tr><h3><input><script>a</script><span>", "<head@0> <body@0> <h3@1> <input@2> <script@2> \"a\" <span@2>");
        yield return () => ("<math>&#x80;<col><3", "<head@0> <body@0> <math@1/math> \"\u20ac\" <col@2/math> \"<3\"");
        yield return () => ("<script>//</scr</script></svg>", "<head@0> <script@1> \"//</scr\" <body@0>");
        yield return () =>
            (
                "<template></noscript></span>&#128;<td><listing>",
                "<head@0> <template@1> \"\u20ac\" <td@2> <listing@3> <body@0>"
            );
        yield return () =>
            (
                "<input value=\"a&amp;b\" disabled><template></table><strike><noframes></image></rp>",
                "<head@0> <body@0> <input@1[value=a&b,disabled=]> <template@1> <strike@2> <noframes@3> \"</image></rp>\""
            );
        yield return () => ("<title>&#x80;&#x80;", "<head@0> <title@1> \"\u20ac\u20ac\" <body@0>");
        yield return () => ("<rp></tt><base><tfoot></hr></hr><ul>", "<head@0> <body@0> <rp@1> <base@2> <ul@2>");
        yield return () =>
            (
                "<template><td>x</template>&copy=</rt><input value=\"a&amp;b\" disabled><th><textarea>a&amp;<b></textarea></><caption>&copy",
                "<head@0> <template@1> <td@2> \"x\" <body@0> \"\u00a9=\" <input@1[value=a&b,disabled=]> <textarea@1> \"a&<b>\" \"\u00a9\""
            );
        yield return () =>
            (
                "<iframe><b></iframe><style>a{}</style></applet><xmp><b></xmp><a/b><input value=\"a&amp;b\" disabled><a href=\"?x=1&copy=2\"><meta><ol>",
                "<head@0> <body@0> <iframe@1> \"<b>\" <style@1> \"a{}\" <xmp@1> \"<b>\" <a@1[b=]> <input@2[value=a&b,disabled=]> <a@1[href=?x=1&copy=2]> <meta@2> <ol@2>"
            );
        yield return () =>
            (
                "</br><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><colgroup><form>&copy=<style>a{}</style>",
                "<head@0> <body@0> <br@1> <form@1> \"\u00a9=\" <style@2> \"a{}\""
            );
        yield return () => ("<pre>&#0;<body>", "<head@0> <body@0> <pre@1> \"\ufffd\"");
        yield return () =>
            (
                "<textarea><select><embed><foreignObject></mi><head></br><!--a--!><em>",
                "<head@0> <body@0> <textarea@1> \"<select><embed><foreignObject></mi><head></br><!--a--!><em>\""
            );
        yield return () => ("<![CDATA[z]]></textarea></tt>", "<head@0> <body@0>");
        yield return () =>
            (
                "<script>//</scr</script><desc><template><noscript><h3><noembed></noembed><pre>",
                "<head@0> <script@1> \"//</scr\" <body@0> <desc@1> <template@2> <noscript@3> <h3@4> <noembed@5> <pre@5>"
            );
        yield return () =>
            (
                "<embed>&#x41;<keygen></meta><p id=a id=b class=C CLASS=d><img></small><a b='c'd><a href=\"?x=1&amp=2\">",
                "<head@0> <body@0> <embed@1> \"A\" <keygen@1> <p@1[id=a,class=C]> <img@2> <a@2[b=c,d=]> <a@2[href=?x=1&amp=2]>"
            );
        yield return () =>
            (
                "<embed><dd></i></font>a&b<small>&notit;",
                "<head@0> <body@0> <embed@1> <dd@1> \"a&b\" <small@2> \"\u00acit;\""
            );
        yield return () =>
            (
                "<pre><input value=\"a&amp;b\" disabled><span a=1 b></dt><dt><form>",
                "<head@0> <body@0> <pre@1> <input@2[value=a&b,disabled=]> <span@2[a=1,b=]> <dt@3> <form@4>"
            );
        yield return () =>
            ("&#x110000;<table>&#x41;\t<address></mi>", "<head@0> <body@0> \"\ufffdA\t\" <address@1> <table@1>");
        yield return () =>
            (
                "<s/><dt></fieldset><optgroup><textarea>\n<mi></nobr>",
                "<head@0> <body@0> <s@1> <dt@2> <optgroup@3> <textarea@4> \"<mi></nobr>\""
            );
        yield return () =>
            (
                "<input><!--><marquee></iframe><h3><title></h1><body><a b=c d='e' f=\"g\" h><tr>",
                "<head@0> <body@0> <input@1> <!----> <marquee@1> <h3@2> <title@3> \"</h1><body><a b=c d='e' f=\"g\" h><tr>\""
            );
        yield return () =>
            (
                "<title></img>&copy=<script>a</script><rb/></noembed></ul></meta><p id=a id=b class=C CLASS=d><iframe>",
                "<head@0> <title@1> \"</img>\u00a9=<script>a</script><rb/></noembed></ul></meta><p id=a id=b class=C CLASS=d><iframe>\" <body@0>"
            );
        yield return () =>
            (
                "<address a=1 b><big>&#65</><!---><source>",
                "<head@0> <body@0> <address@1[a=1,b=]> <big@2> \"A\" <!----> <source@3>"
            );
        yield return () => ("</><textarea>a&amp;<b></textarea>", "<head@0> <body@0> <textarea@1> \"a&<b>\"");
        yield return () => ("<area><iframe>  <rp><xmp>", "<head@0> <body@0> <area@1> <iframe@1> \"  <rp><xmp>\"");
        yield return () =>
            (
                "&copy=<3<meta></th><rp><math definitionurl=q></marquee>",
                "<head@0> <body@0> \"\u00a9=<3\" <meta@1> <rp@1> <math@2/math[definitionURL=q]>"
            );
        yield return () =>
            (
                "<a b='c'd><p/><base><option a=1 b><input value=\"a&amp;b\" disabled><li></thead><listing>&nbsp;",
                "<head@0> <body@0> <a@1[b=c,d=]> <p@2> <base@3> <option@3[a=1,b=]> <input@4[value=a&b,disabled=]> <li@2> <listing@3> \"\u00a0\""
            );
        yield return () =>
            (
                "<dd></dl><textarea>a&amp;<b></textarea></br></input>",
                "<head@0> <body@0> <dd@1> <textarea@2> \"a&<b>\" <br@2>"
            );
        yield return () =>
            (
                "</ol><col><br a=1 b><rt><foreignObject>&nbsp;a&b&copy<a b=>",
                "<head@0> <body@0> <br@1[a=1,b=]> <rt@1> <foreignobject@2> \"\u00a0a&b\u00a9\" <a@3[b=]>"
            );
        yield return () => ("<noscript></ruby>&unknown;<hr/>", "<head@0> <noscript@1> <body@0> \"&unknown;\" <hr@1>");
        yield return () =>
            (
                "<center></br>&AMP;<pre><template><td>x</template><br/><tt><noframes a=1 b><!-->",
                "<head@0> <body@0> <center@1> <br@2> \"&\" <pre@2> <template@3> <td@4> \"x\" <br@3> <tt@3> <noframes@4[a=1,b=]> \"<!-->\""
            );
        yield return () => ("<dl><hr>", "<head@0> <body@0> <dl@1> <hr@2>");
        yield return () =>
            (
                "&#x80;<textarea>a&amp;<b></textarea><foreignObject><pre>\n<section>",
                "<head@0> <body@0> \"\u20ac\" <textarea@1> \"a&<b>\" <foreignobject@1> <pre@2> <section@3>"
            );
        yield return () => ("</br><a>  <head>&copy", "<head@0> <body@0> <br@1> <a@1> \"  \u00a9\"");
        yield return () => ("</input></script><dd><p>", "<head@0> <body@0> <dd@1> <p@2>");
        yield return () => ("<image></ a></p x>&#65</th></tt>", "<head@0> <body@0> <img@1> <!-- a--> <p@1> \"A\"");
        yield return () => ("<keygen><rtc>", "<head@0> <body@0> <keygen@1> <rtc@1>");
        yield return () =>
            (
                "<math definitionurl=q></form><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><strike a=1 b></optgroup><big>&#x80;",
                "<head@0> <body@0> <math@1/math[definitionURL=q]> <strike@1[a=1,b=]> <big@2> \"\u20ac\""
            );
        yield return () =>
            (
                "</code><h1 a=1 b></link><noembed></thead><embed a=1 b><svg viewbox='0 0 1 1' xlink:href=x xml:lang=en>",
                "<head@0> <body@0> <h1@1[a=1,b=]> <noembed@2> \"</thead><embed a=1 b><svg viewbox='0 0 1 1' xlink:href=x xml:lang=en>\""
            );
        yield return () =>
            (
                "</p></hr></object></big><html></body>&AMP;<rb a=1 b><image>",
                "<head@0> <body@0> \"&\" <rb@1[a=1,b=]> <img@2>"
            );
        yield return () => ("&unknown;<applet>", "<head@0> <body@0> \"&unknown;\" <applet@1>");
        yield return () =>
            (
                "</optgroup><tt><dd a=1 b><p \u00c4\u00d6=1><hr><![CDATA[z]]><p/><!--a--!></body>&copy=",
                "<head@0> <body@0> <tt@1> <dd@2[a=1,b=]> <p@3[\u00c4\u00d6=1]> <hr@3> <!--[CDATA[z]]--> <p@3> <!--a--> \"\u00a9=\""
            );
        yield return () =>
            ("<center><template><td>x</template>\n", "<head@0> <body@0> <center@1> <template@2> <td@3> \"x\" \"\n\"");
        yield return () => ("<!--a--!></img><xmp><b></xmp>", "<head@0> <body@0> <xmp@1> \"<b>\"");
        yield return () => ("<pre><rtc><p\n>", "<head@0> <body@0> <pre@1> <rtc@2> <p@3>");
        yield return () => ("</rtc><style></tt><style>&copy", "<head@0> <style@1> \"</tt><style>&copy\" <body@0>");
        yield return () => ("<meta><center></area><b/>", "<head@0> <meta@1> <body@0> <center@1> <b@2>");
        yield return () =>
            ("<small></noembed><a href=\"?x=1&amp=2\">", "<head@0> <body@0> <small@1> <a@2[href=?x=1&amp=2]>");
        yield return () =>
            ("<rb>&#x;<table><listing></xmp><em>", "<head@0> <body@0> <rb@1> \"&#x;\" <listing@2> <em@3> <table@2>");
        yield return () =>
            (
                "<optgroup><br/><!DOCTYPE x><math definitionurl=q><input a=1 b>",
                "<head@0> <body@0> <optgroup@1> <br@2> <math@2/math[definitionURL=q]> <input@3/math[a=1,b=]>"
            );
        yield return () =>
            (
                "<a><tr>a&b&copy=</ a><textarea>a&amp;<b></textarea><address>",
                "<head@0> <body@0> <a@1> \"a&b\u00a9=\" <!-- a--> <textarea@2> \"a&<b>\" <address@2>"
            );
        yield return () => ("<code></h3>", "<head@0> <body@0> <code@1>");
        yield return () => ("<p\n><dl>", "<head@0> <body@0> <p@1> <dl@1>");
        yield return () => ("&#65</keygen>", "<head@0> <body@0> \"A\"");
        yield return () => ("<big></object></thead><h1><s><a b=>", "<head@0> <body@0> <big@1> <h1@2> <s@3> <a@4[b=]>");
        yield return () => ("<keygen a=1 b><optgroup><mi>", "<head@0> <body@0> <keygen@1[a=1,b=]> <optgroup@1> <mi@2>");
        yield return () =>
            (
                "<col><noframes></dt><!--->&copy=<noembed></noembed></hr><span>",
                "<head@0> <body@0> <noframes@1> \"</dt><!--->&copy=<noembed></noembed></hr><span>\""
            );
        yield return () =>
            (
                "</i><h1><!-- c --><script>//</scr</script>",
                "<head@0> <body@0> <h1@1> <!-- c --> <script@2> \"//</scr\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><listing></form></noframes><title>a&amp;b</title><pre>\n&#x80;</big><3<textarea>a&amp;<b></textarea>",
                "<head@0> <body@0> <listing@1> <title@2> \"a&b\" <pre@2> \"\u20ac<3\" <textarea@3> \"a&<b>\""
            );
        yield return () =>
            (
                "</link><input value=\"a&amp;b\" disabled><th a=1 b><dd><select><p\n><a href=\"?x=1&copy=2\">",
                "<head@0> <body@0> <input@1[value=a&b,disabled=]> <dd@1> <select@2> <p@3> <a@4[href=?x=1&copy=2]>"
            );
        yield return () =>
            (
                "<tfoot a=1 b><wbr><!-- c --><noembed><pre>",
                "<head@0> <body@0> <wbr@1> <!-- c --> <noembed@1> \"<pre>\""
            );
        yield return () => ("</><rt>", "<head@0> <body@0> <rt@1>");
        yield return () =>
            (
                "<area><dt><p id=a id=b class=C CLASS=d><base></meta><a/b><script>a</script>",
                "<head@0> <body@0> <area@1> <dt@1> <p@2[id=a,class=C]> <base@3> <a@3[b=]> <script@4> \"a\""
            );
        yield return () =>
            (
                "<head></><ul><a/b>&#x41;</meta><big><th><form>",
                "<head@0> <body@0> <ul@1> <a@2[b=]> \"A\" <big@3> <form@4>"
            );
        yield return () => ("<tt>\ta&b", "<head@0> <body@0> <tt@1> \"\ta&b\"");
        yield return () =>
            (
                "</link><option></select></area></p >&#xD800;</div></p ><script>//</scr</script>",
                "<head@0> <body@0> <option@1> <p@2> \"\ufffd\" <p@2> <script@2> \"//</scr\""
            );
        yield return () =>
            (
                "<style>a{}</style>&#65<form><svg viewbox='0 0 1 1' xlink:href=x xml:lang=en>",
                "<head@0> <style@1> \"a{}\" <body@0> \"A\" <form@1> <svg@2/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]>"
            );
        yield return () =>
            (
                "</br><listing><td><select><source><xmp><b></xmp><!----><script a=1 b/><ol><p>",
                "<head@0> <body@0> <br@1> <listing@1> <select@2> <source@3> <xmp@3> \"<b>\" <!----> <script@3[a=1,b=]> \"<ol><p>\""
            );
        yield return () =>
            (
                "</optgroup><textarea>a&amp;<b></textarea><textarea>a&amp;<b></textarea><br/></tt>",
                "<head@0> <body@0> <textarea@1> \"a&<b>\" <textarea@1> \"a&<b>\" <br@1>"
            );
        yield return () =>
            (
                "<style>a{}</style><svg><script>//</scr</script>",
                "<head@0> <style@1> \"a{}\" <body@0> <svg@1/svg> <script@2/svg> \"//\""
            );
        yield return () =>
            (
                "<marquee><svg viewbox='0 0 1 1' xlink:href=x xml:lang=en><style>a{}</style></wbr></option>",
                "<head@0> <body@0> <marquee@1> <svg@2/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]> <style@3/svg> \"a{}\""
            );
        yield return () =>
            (
                "<rtc></xmp><listing><script>a</script><p/><select a=1 b><textarea></tbody>",
                "<head@0> <body@0> <rtc@1> <listing@2> <script@3> \"a\" <p@3> <select@4[a=1,b=]> <textarea@5> \"</tbody>\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><code><style><a b=>&copy",
                "<head@0> <body@0> <code@1> <style@2> \"<a b=>&copy\""
            );
        yield return () =>
            (
                "&#x;<!---><math definitionurl=q></section><head><![CDATA[z]]><script><rp><mi a=1 b>",
                "<head@0> <body@0> \"&#x;\" <!----> <math@1/math[definitionURL=q]> <!--[CDATA[z]]--> <script@1> \"<rp><mi a=1 b>\""
            );
        yield return () =>
            ("\n&#x41;</option></li>&unknown;<3<hr a=1 b>", "<head@0> <body@0> \"A&unknown;<3\" <hr@1[a=1,b=]>");
        yield return () =>
            (
                "\n</ a><a href=\"?x=1&amp=2\"></thead><br/><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><thead>",
                "<head@0> <body@0> <a@1[href=?x=1&amp=2]> <br@2>"
            );
        yield return () =>
            (
                "<rp><math definitionurl=q><wbr/></link><area/><textarea>\n<script>//</scr</script>",
                "<head@0> <body@0> <rp@1> <math@2/math[definitionURL=q]> <wbr@3/math> <area@3/math> <textarea@3/math> \"\n\" <script@4/math> \"//\""
            );
        yield return () => ("<table></tt>", "<head@0> <body@0> <table@1>");
        yield return () => ("&#x;<template/><select>", "<head@0> <body@0> \"&#x;\" <template@1> <select@2>");
        yield return () => ("</svg><script>a</script>", "<head@0> <script@1> \"a\" <body@0>");
        yield return () =>
            (
                "<!---><i/><!--><tt><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><strike a=1 b><xmp a=1 b>&#x41;",
                "<head@0> <body@0> <i@1> <!----> <tt@2> <strike@3[a=1,b=]> <xmp@4[a=1,b=]> \"&#x41;\""
            );
        yield return () =>
            (
                "<input value=\"a&amp;b\" disabled></center><noscript><body><noframes>",
                "<head@0> <body@0> <input@1[value=a&b,disabled=]> <noscript@1> <noframes@2>"
            );
        yield return () =>
            (
                "</small><x-y>&notit;<![CDATA[z]]><svg><small/>",
                "<head@0> <body@0> <x-y@1> \"\u00acit;\" <!--[CDATA[z]]--> <svg@2/svg> <small@2>"
            );
        yield return () => ("<p/><param><foreignObject>", "<head@0> <body@0> <p@1> <param@2> <foreignobject@2>");
        yield return () =>
            (
                "<table><a href=\"?x=1&copy=2\"><a b='c'd>&#x;<script a=1 b><a b=><ol>&notit;",
                "<head@0> <body@0> <a@1[href=?x=1&copy=2]> <a@1[b=c,d=]> \"&#x;\" <script@2[a=1,b=]> \"<a b=><ol>&notit;\" <table@1>"
            );
        yield return () =>
            (
                "</area></dd><menu><noembed></noembed><span><input value=\"a&amp;b\" disabled>",
                "<head@0> <body@0> <menu@1> <noembed@2> <span@2> <input@3[value=a&b,disabled=]>"
            );
        yield return () =>
            (
                "<dt/><section></template>\n<title a=1 b><meta><marquee></rt>",
                "<head@0> <body@0> <dt@1> <section@2> \"\n\" <title@3[a=1,b=]> \"<meta><marquee></rt>\""
            );
        yield return () =>
            (
                "<a b='c'd></ol><noframes><A:B><noscript><!----><textarea>\n<!---->",
                "<head@0> <body@0> <a@1[b=c,d=]> <noframes@2> \"<A:B><noscript><!----><textarea>\n<!---->\""
            );
        yield return () => ("  <option a=1 b>", "<head@0> <body@0> <option@1[a=1,b=]>");
        yield return () => ("</br><ol><em>", "<head@0> <body@0> <br@1> <ol@1> <em@2>");
        yield return () =>
            (
                "<!--><noscript></tr></xmp>&copy</tbody>a&b</xmp>&copy",
                "<head@0> <noscript@1> <body@0> \"\u00a9a&b\u00a9\""
            );
        yield return () =>
            (
                "&nbsp;<wbr><!--><code><style><a b='c",
                "<head@0> <body@0> \"\u00a0\" <wbr@1> <!----> <code@1> <style@2> \"<a b='c\""
            );
        yield return () => ("<p\n><s><a/b>", "<head@0> <body@0> <p@1> <s@2> <a@3[b=]>");
        yield return () => ("<div><select><p></annotation-xml>", "<head@0> <body@0> <div@1> <select@2> <p@3>");
        yield return () => ("<rtc><thead a=1 b>", "<head@0> <body@0> <rtc@1>");
        yield return () => ("<a/b><a></></desc>\t", "<head@0> <body@0> <a@1[b=]> <a@1> \"\t\"");
        yield return () =>
            (
                "<a href=\"?x=1&amp=2\"><title>a&amp;b</title>",
                "<head@0> <body@0> <a@1[href=?x=1&amp=2]> <title@2> \"a&b\""
            );
        yield return () =>
            (
                "<![CDATA[z]]><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><fieldset a=1 b>",
                "<head@0> <body@0> <fieldset@1[a=1,b=]>"
            );
        yield return () =>
            (
                "<style><caption></rt><a b c=d e><param>&#0;<math><marquee><nobr><a/b>",
                "<head@0> <style@1> \"<caption></rt><a b c=d e><param>&#0;<math><marquee><nobr><a/b>\" <body@0>"
            );
        yield return () =>
            (
                "  <strike a=1 b></nobr><code><![CDATA[z]]><![CDATA[z]]></h1><mi><font><tfoot>",
                "<head@0> <body@0> <strike@1[a=1,b=]> <code@2> <!--[CDATA[z]]--> <!--[CDATA[z]]--> <mi@3> <font@4>"
            );
        yield return () => ("<rtc a=1 b><object>", "<head@0> <body@0> <rtc@1[a=1,b=]> <object@2>");
        yield return () => ("<noembed></noembed><a b='c'd>", "<head@0> <body@0> <noembed@1> <a@1[b=c,d=]>");
        yield return () => ("<noframes>&AMP;", "<head@0> <noframes@1> \"&AMP;\" <body@0>");
        yield return () => ("<p><rt></fieldset></option><p\n>", "<head@0> <body@0> <p@1> <rt@2> <p@1>");
        yield return () =>
            ("  <link><p \u00c4\u00d6=1><dl>", "<head@0> <link@1> <body@0> <p@1[\u00c4\u00d6=1]> <dl@1>");
        yield return () =>
            (
                "<style><image><marquee>&nbsp;<code>\n<path>",
                "<head@0> <style@1> \"<image><marquee>&nbsp;<code>\n<path>\" <body@0>"
            );
        yield return () => ("<tr></mi>", "<head@0> <body@0>");
        yield return () =>
            ("&notit;</xmp><wbr><head>&#65<table><a b='c", "<head@0> <body@0> \"\u00acit;\" <wbr@1> \"A\" <table@1>");
        yield return () => ("<wbr><!DOCTYPE x>", "<head@0> <body@0> <wbr@1>");
        yield return () =>
            (
                "<dl><script>a</script><menu>&copy=<3<embed/><select><option>a</select><html>",
                "<head@0> <body@0> <dl@1> <script@2> \"a\" <menu@2> \"\u00a9=<3\" <embed@3> <select@3> <option@4> \"a\""
            );
        yield return () =>
            (
                "<rp>\n<base></marquee><address><!---><base><rtc>",
                "<head@0> <body@0> <rp@1> \"\n\" <base@2> <address@2> <!----> <base@3> <rtc@3>"
            );
        yield return () => ("&#xD800;<mi></nobr></br>", "<head@0> <body@0> \"\ufffd\" <mi@1> <br@2>");
        yield return () =>
            (
                "</ a><a b c=d e><noframes><template><td>x</template></dt><button><pre>\n</pre><p id=a id=b class=C CLASS=d>",
                "<head@0> <body@0> <a@1[b=,c=d,e=]> <noframes@2> \"<template><td>x</template></dt><button><pre>\n</pre><p id=a id=b class=C CLASS=d>\""
            );
        yield return () => ("\n<script>a</script>", "<head@0> <script@1> \"a\" <body@0>");
        yield return () =>
            (
                "</tt><!-- c --><ul a=1 b><x-y><ruby>\n<option><ol>",
                "<head@0> <body@0> <ul@1[a=1,b=]> <x-y@2> <ruby@3> \"\n\" <option@4> <ol@5>"
            );
        yield return () =>
            (
                "&copy<b a=1 b>&AMP;&#x80;<title><col>",
                "<head@0> <body@0> \"\u00a9\" <b@1[a=1,b=]> \"&\u20ac\" <title@2> \"<col>\""
            );
        yield return () =>
            (
                "<!---></center></br></font><a/b></dd><xmp><b></xmp><code a=1 b>&amp;<a b='c",
                "<head@0> <body@0> <br@1> <a@1[b=]> <xmp@2> \"<b>\" <code@2[a=1,b=]> \"&\""
            );
        yield return () =>
            (
                "<svg viewbox='0 0 1 1' xlink:href=x xml:lang=en><center><a/b><noembed></noembed><noscript/><p/></small><mi a=1 b><param><dl>",
                "<head@0> <body@0> <svg@1/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]> <center@1> <a@2[b=]> <noembed@3> <noscript@3> <p@4> <mi@5[a=1,b=]> <param@6> <dl@4>"
            );
        yield return () =>
            (
                "<keygen>&copy=<marquee a=1 b>&#65<col></br><meta>",
                "<head@0> <body@0> <keygen@1> \"\u00a9=\" <marquee@1[a=1,b=]> \"A\" <br@2> <meta@2>"
            );
        yield return () =>
            (
                "<noframes></style></head></col><keygen><tfoot></dl></form></rb><nobr>",
                "<head@0> <noframes@1> \"</style></head></col><keygen><tfoot></dl></form></rb><nobr>\" <body@0>"
            );
        yield return () => ("</br></title>", "<head@0> <body@0> <br@1>");
        yield return () =>
            (
                "<menu><table>&#128;<a href=\"?x=1&amp=2\"><!--></applet><image>",
                "<head@0> <body@0> <menu@1> \"\u20ac\" <a@2[href=?x=1&amp=2]> <!----> <img@3> <table@2>"
            );
        yield return () =>
            (
                "</rt>&notit;</applet></math><tr><a a=1 b><dd>&#x41;<big>",
                "<head@0> <body@0> \"\u00acit;\" <a@1[a=1,b=]> <dd@2> \"A\" <big@3>"
            );
        yield return () =>
            (
                "<big></a><a b c=d e></p x><image a=1 b><strike></object><center><rt>",
                "<head@0> <body@0> <big@1> <a@2[b=,c=d,e=]> <p@3> <img@3[a=1,b=]> <strike@3> <center@4> <rt@5>"
            );
        yield return () =>
            (
                "<nobr a=1 b><a b c=d e><form><thead><a b='c'd><rt><title>a&amp;b</title>&#x41;",
                "<head@0> <body@0> <nobr@1[a=1,b=]> <a@2[b=,c=d,e=]> <form@2> <a@3[b=,c=d,e=]> <a@3[b=c,d=]> <rt@4> <title@5> \"a&b\" \"A\""
            );
        yield return () =>
            (
                "<br/><big><math></u></col><param></colgroup><param><dl>",
                "<head@0> <body@0> <br@1> <big@1> <math@2/math> <param@3/math> <param@4/math> <dl@2>"
            );
        yield return () =>
            (
                "<!--a--!><p \u00c4\u00d6=1><noembed></noembed><thead><!--></button></meta></foreignObject>&#128;",
                "<head@0> <body@0> <p@1[\u00c4\u00d6=1]> <noembed@2> <!----> \"\u20ac\""
            );
        yield return () =>
            (
                "<select><option>a</select><select><foreignObject></select><code><h3><xmp><b></xmp></rb></table><col><a b='c",
                "<head@0> <body@0> <select@1> <option@2> \"a\" <select@1> <foreignobject@2> <code@1> <h3@2> <xmp@3> \"<b>\""
            );
        yield return () => ("</dd><noframes/><rtc><body>\n", "<head@0> <noframes@1> \"<rtc><body>\n\" <body@0>");
        yield return () =>
            ("&#x41;<ul><a b c=d e><pre>\n<hr>", "<head@0> <body@0> \"A\" <ul@1> <a@2[b=,c=d,e=]> <pre@3> <hr@4>");
        yield return () =>
            (
                "</dt><input value=\"a&amp;b\" disabled></object></tfoot></form></rb><template><td>x</template>",
                "<head@0> <body@0> <input@1[value=a&b,disabled=]> <template@1> <td@2> \"x\""
            );
        yield return () =>
            (
                "<div a=1 b><a b=><input value=\"a&amp;b\" disabled></noscript><br><iframe><b></iframe><dd><menu></table>",
                "<head@0> <body@0> <div@1[a=1,b=]> <a@2[b=]> <input@3[value=a&b,disabled=]> <br@3> <iframe@3> \"<b>\" <dd@3> <menu@4>"
            );
        yield return () => ("<h3></th><font></object>", "<head@0> <body@0> <h3@1> <font@2>");
        yield return () => ("</br></img>", "<head@0> <body@0> <br@1>");
        yield return () =>
            (
                "\t</math>&AMP;<s></nobr><caption><textarea>a&amp;<b></textarea><textarea>",
                "<head@0> <body@0> \"&\" <s@1> <textarea@2> \"a&<b>\" <textarea@2>"
            );
        yield return () => ("</ol><image><head>", "<head@0> <body@0> <img@1>");
        yield return () => ("<title><body></tbody>", "<head@0> <title@1> \"<body></tbody>\" <body@0>");
        yield return () => ("</center>x", "<head@0> <body@0> \"x\"");
        yield return () =>
            (
                "  </img>&#65a&b<textarea>\n<param>&notit;<a b=c d='e' f=\"g\" h>",
                "<head@0> <body@0> \"Aa&b\" <textarea@1> \"<param>\u00acit;<a b=c d='e' f=\"g\" h>\""
            );
        yield return () =>
            (
                "<!-->&copy=<template></pre><p\n><ol a=1 b>",
                "<head@0> <body@0> \"\u00a9=\" <template@1> <p@2> <ol@2[a=1,b=]>"
            );
        yield return () =>
            (
                "</head><area></small><button><textarea>a&amp;<b></textarea><a b='c",
                "<head@0> <body@0> <area@1> <button@1> <textarea@2> \"a&<b>\""
            );
        yield return () =>
            (
                "</tfoot></b><div><!---><noframes>&#128;<strike><object><pre>\n</optgroup>",
                "<head@0> <body@0> <div@1> <!----> <noframes@2> \"&#128;<strike><object><pre>\n</optgroup>\""
            );
        yield return () =>
            (
                "<u></a><textarea>\n<textarea>a&amp;<b></textarea></style><rtc><![CDATA[z]]>  ",
                "<head@0> <body@0> <u@1> <textarea@2> \"<textarea>a&<b>\" <rtc@2> <!--[CDATA[z]]--> \"  \""
            );
        yield return () => ("</fieldset>&notit;a&b<small>", "<head@0> <body@0> \"\u00acit;a&b\" <small@1>");
        yield return () => ("</svg>x<param>", "<head@0> <body@0> \"x\" <param@1>");
        yield return () =>
            (
                "<s><dt a=1 b></select><title>a&amp;b</title><col>",
                "<head@0> <body@0> <s@1> <dt@2[a=1,b=]> <title@3> \"a&b\""
            );
        yield return () =>
            (
                "<form><b><thead></body>&unknown;&#x80;<!--a--!></noscript><table><address>",
                "<head@0> <body@0> <form@1> <b@2> \"&unknown;\u20ac\" <!--a--> <address@3> <table@3>"
            );
        yield return () =>
            (
                "&#0;</meta><!DOCTYPE x><noframes/><table></marquee></div>",
                "<head@0> <body@0> \"\ufffd\" <noframes@1> \"<table></marquee></div>\""
            );
        yield return () =>
            (
                "<a href=\"?x=1&amp=2\"><math><tt><math><wbr></rp>",
                "<head@0> <body@0> <a@1[href=?x=1&amp=2]> <math@2/math> <tt@2> <math@3/math> <wbr@4/math>"
            );
        yield return () => ("<u a=1 b><small>", "<head@0> <body@0> <u@1[a=1,b=]> <small@2>");
        yield return () => ("<menu></html>", "<head@0> <body@0> <menu@1>");
        yield return () =>
            (
                "<a b=c d='e' f=\"g\" h>&unknown;<a href=\"?x=1&amp=2\"></u>",
                "<head@0> <body@0> <a@1[b=c,d=e,f=g,h=]> \"&unknown;\" <a@1[href=?x=1&amp=2]>"
            );
        yield return () =>
            (
                "&notit;<svg viewbox='0 0 1 1' xlink:href=x xml:lang=en></object><image><body></ul><ul>",
                "<head@0> <body@0> \"\u00acit;\" <svg@1/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]> <image@2/svg> <ul@1>"
            );
        yield return () =>
            (
                "<dd></ a><template><td>x</template><x-y>\t<rb></title>&#x;",
                "<head@0> <body@0> <dd@1> <!-- a--> <template@2> <td@3> \"x\" <x-y@2> \"\t\" <rb@3> \"&#x;\""
            );
        yield return () => ("<div/><image>&#65<p\n>", "<head@0> <body@0> <div@1> <img@2> \"A\" <p@2>");
        yield return () => ("<noembed><image><code><tr>", "<head@0> <body@0> <noembed@1> \"<image><code><tr>\"");
        yield return () =>
            (
                "<noembed></noembed><br/><li><svg></em><title>a&amp;b</title><script><!DOCTYPE x>",
                "<head@0> <body@0> <noembed@1> <br@1> <li@1> <svg@2/svg> <title@3/svg> \"a&b\" <script@3/svg>"
            );
        yield return () =>
            (
                "&#x80;<base><iframe><b></iframe></dt><span a=1 b><thead>",
                "<head@0> <body@0> \"\u20ac\" <base@1> <iframe@1> \"<b>\" <span@1[a=1,b=]>"
            );
        yield return () =>
            (
                "</link><noscript><pre>\n<math definitionurl=q></strike><foreignObject>",
                "<head@0> <noscript@1> <body@0> <pre@1> <math@2/math[definitionURL=q]> <foreignobject@3/math>"
            );
        yield return () => ("</math>a&b", "<head@0> <body@0> \"a&b\"");
        yield return () =>
            (
                "<input value=\"a&amp;b\" disabled><![CDATA[z]]><x-y>&#x110000;<p/><br><br><a><a b='c",
                "<head@0> <body@0> <input@1[value=a&b,disabled=]> <!--[CDATA[z]]--> <x-y@1> \"\ufffd\" <p@2> <br@3> <br@3> <a@3>"
            );
        yield return () =>
            (
                "<center a=1 b><x-y><head><a b='c'd><script>//</scr</script>  <math><applet>",
                "<head@0> <body@0> <center@1[a=1,b=]> <x-y@2> <a@3[b=c,d=]> <script@4> \"//</scr\" \"  \" <math@4/math> <applet@5/math>"
            );
        yield return () =>
            (
                "<html><tbody><math definitionurl=q><caption><a/b><pre>\n</tfoot><a b='c",
                "<head@0> <body@0> <math@1/math[definitionURL=q]> <caption@2/math> <a@3/math[b=]> <pre@1>"
            );
        yield return () => ("</image><embed><noembed>", "<head@0> <body@0> <embed@1> <noembed@1>");
        yield return () =>
            ("<body>\n<object a=1 b></ul><!---->", "<head@0> <body@0> \"\n\" <object@1[a=1,b=]> <!---->");
        yield return () =>
            ("</center></ a>x<noembed></noframes>", "<head@0> <body@0> \"x\" <noembed@1> \"</noframes>\"");
        yield return () => ("<p\n><li>", "<head@0> <body@0> <p@1> <li@1>");
        yield return () => ("</br>", "<head@0> <body@0> <br@1>");
        yield return () => ("<strike a=1 b><br><select>", "<head@0> <body@0> <strike@1[a=1,b=]> <br@2> <select@2>");
        yield return () => ("<xmp></dt></table></p >", "<head@0> <body@0> <xmp@1> \"</dt></table></p >\"");
        yield return () =>
            (
                "&copy<math>&#x110000;<p \u00c4\u00d6=1><caption><li/>",
                "<head@0> <body@0> \"\u00a9\" <math@1/math> \"\ufffd\" <p@1[\u00c4\u00d6=1]> <li@1>"
            );
        yield return () =>
            (
                "<svg viewbox='0 0 1 1' xlink:href=x xml:lang=en><xmp><head><a/b><!DOCTYPE x><!----></b><textarea>a&amp;<b></textarea></p x>",
                "<head@0> <body@0> <svg@1/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]> <xmp@2/svg> <a@1[b=]> <!----> <textarea@2> \"a&<b>\" <p@2>"
            );
        yield return () => ("<tr/></br>&#128;</applet>", "<head@0> <body@0> <br@1> \"\u20ac\"");
        yield return () =>
            (
                "<area><area></p><dt></applet><path><x-y></ a><a b=><b>",
                "<head@0> <body@0> <area@1> <area@1> <p@1> <dt@1> <path@2> <x-y@3> <!-- a--> <a@4[b=]> <b@5>"
            );
        yield return () =>
            (
                "<thead>&#x41;&#x80;  <iframe a=1 b><textarea>\n",
                "<head@0> <body@0> \"A\u20ac  \" <iframe@1[a=1,b=]> \"<textarea>\n\""
            );
        yield return () => ("</annotation-xml>", "<head@0> <body@0>");
        yield return () =>
            (
                "<param><input value=\"a&amp;b\" disabled><noembed></noembed><noembed><ruby a=1 b>",
                "<head@0> <body@0> <param@1> <input@1[value=a&b,disabled=]> <noembed@1> <noembed@1> \"<ruby a=1 b>\""
            );
        yield return () => ("<template><param>", "<head@0> <template@1> <param@2> <body@0>");
        yield return () =>
            (
                "<html></code><strike><li></title><script>a</script></script></applet><desc>a&b",
                "<head@0> <body@0> <strike@1> <li@2> <script@3> \"a\" <desc@3> \"a&b\""
            );
        yield return () =>
            (
                "<a b c=d e></xmp><noembed><input value=\"a&amp;b\" disabled><source><rt><select><option>a</select>a&b<td>",
                "<head@0> <body@0> <a@1[b=,c=d,e=]> <noembed@2> \"<input value=\"a&amp;b\" disabled><source><rt><select><option>a</select>a&b<td>\""
            );
        yield return () =>
            (
                "&amp;<html><dl><col><object><script>//</scr</script>",
                "<head@0> <body@0> \"&\" <dl@1> <object@2> <script@3> \"//</scr\""
            );
        yield return () =>
            (
                "<span><html a=1 b/>&unknown;<a b=c d='e' f=\"g\" h><keygen>&amp;</iframe><small>",
                "<head@0> <body@0> <span@1> \"&unknown;\" <a@2[b=c,d=e,f=g,h=]> <keygen@3> \"&\" <small@3>"
            );
        yield return () =>
            (
                "<optgroup><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\">",
                "<head@0> <body@0> <optgroup@1>"
            );
        yield return () => ("<meta></dd>", "<head@0> <meta@1> <body@0>");
        yield return () =>
            (
                "<title>a&amp;b</title><mi><html><![CDATA[z]]><listing></i><annotation-xml/><a b=c d='e' f=\"g\" h><object a=1 b></i>",
                "<head@0> <title@1> \"a&b\" <body@0> <mi@1> <!--[CDATA[z]]--> <listing@2> <annotation-xml@3> <a@4[b=c,d=e,f=g,h=]> <object@5[a=1,b=]>"
            );
        yield return () =>
            (
                "<small>&#65&#xD800;<xmp><b></xmp></rp><caption></i><applet><3",
                "<head@0> <body@0> <small@1> \"A\ufffd\" <xmp@2> \"<b>\" <applet@2> \"<3\""
            );
        yield return () =>
            (
                "<thead></path><svg a=1 b><nobr><a b c=d e><center><rtc><dd><3</object>",
                "<head@0> <body@0> <svg@1/svg[a=1,b=]> <nobr@1> <a@2[b=,c=d,e=]> <center@3> <rtc@4> <dd@5> \"<3\""
            );
        yield return () =>
            (
                "</meta><marquee a=1 b><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><dt><a b='c",
                "<head@0> <body@0> <marquee@1[a=1,b=]> <dt@2>"
            );
        yield return () =>
            (
                "</image>&#65<style></listing></html><b a=1 b><a href=\"?x=1&copy=2\">",
                "<head@0> <body@0> \"A\" <style@1> \"</listing></html><b a=1 b><a href=\"?x=1&copy=2\">\""
            );
        yield return () =>
            (
                "<thead></mi><tr><desc a=1 b><iframe><b></iframe><!-- c --><template>",
                "<head@0> <body@0> <desc@1[a=1,b=]> <iframe@2> \"<b>\" <!-- c --> <template@2>"
            );
        yield return () =>
            (
                "<script>//</scr</script></section><iframe><b></iframe>",
                "<head@0> <script@1> \"//</scr\" <body@0> <iframe@1> \"<b>\""
            );
        yield return () => ("<html><menu><nobr><3<b>", "<head@0> <body@0> <menu@1> <nobr@2> \"<3\" <b@3>");
        yield return () =>
            (
                "</iframe><span></textarea></h3><source></p ><a b=c d='e' f=\"g\" h>&AMP;<em>",
                "<head@0> <body@0> <span@1> <source@2> <p@2> <a@2[b=c,d=e,f=g,h=]> \"&\" <em@3>"
            );
        yield return () => ("<colgroup></rt>", "<head@0> <body@0>");
        yield return () => ("&#65<button><h3></mi><a/b>", "<head@0> <body@0> \"A\" <button@1> <h3@2> <a@3[b=]>");
        yield return () => ("<![CDATA[z]]><source>", "<head@0> <body@0> <source@1>");
        yield return () =>
            ("<tr></tt><colgroup><textarea><a b=></textarea>", "<head@0> <body@0> <textarea@1> \"<a b=>\"");
        yield return () => ("<area></em></em><marquee><desc>", "<head@0> <body@0> <area@1> <marquee@1> <desc@2>");
        yield return () =>
            (
                "</image><form><xmp></svg><rb a=1 b><br/>",
                "<head@0> <body@0> <form@1> <xmp@2> \"</svg><rb a=1 b><br/>\""
            );
        yield return () =>
            (
                "</listing><param><textarea>a&amp;<b></textarea><big>",
                "<head@0> <body@0> <param@1> <textarea@1> \"a&<b>\" <big@1>"
            );
        yield return () =>
            (
                "<nobr><listing><a b='c'd><source></mi>",
                "<head@0> <body@0> <nobr@1> <listing@2> <a@3[b=c,d=]> <source@4>"
            );
        yield return () =>
            (
                "<input value=\"a&amp;b\" disabled></dl></source><i>&notit;<wbr><center><p/><meta a=1 b><listing>",
                "<head@0> <body@0> <input@1[value=a&b,disabled=]> <i@1> \"\u00acit;\" <wbr@2> <center@2> <p@3> <meta@4[a=1,b=]> <listing@3>"
            );
        yield return () =>
            (
                "<svg></p ><a href=\"?x=1&amp=2\"><col></embed><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\">",
                "<head@0> <body@0> <svg@1/svg> <p@1> <a@1[href=?x=1&amp=2]>"
            );
        yield return () => ("<section><rt><section><u>", "<head@0> <body@0> <section@1> <rt@2> <section@3> <u@4>");
        yield return () =>
            (
                "</fieldset><strike></meta><mi></small><pre>\n<area></ a>",
                "<head@0> <body@0> <strike@1> <mi@2> <pre@3> <area@4> <!-- a-->"
            );
        yield return () =>
            (
                "&#x110000;<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"><template><td>x</template>&nbsp;<script>//</scr</script><p \u00c4\u00d6=1>",
                "<head@0> <body@0> \"\ufffd\" <template@1> <td@2> \"x\" \"\u00a0\" <script@1> \"//</scr\" <p@1[\u00c4\u00d6=1]>"
            );
        yield return () => ("<tr/></h1><s>", "<head@0> <body@0> <s@1>");
        yield return () =>
            (
                "<textarea>a&amp;<b></textarea></mi><html>&copy=&AMP;<input><table></dt><code></title>",
                "<head@0> <body@0> <textarea@1> \"a&<b>\" \"\u00a9=&\" <input@1> <code@1> <table@1>"
            );
        yield return () => ("</p x><noscript>", "<head@0> <noscript@1> <body@0>");
        yield return () => ("<tfoot>&#128;</caption><a b='c", "<head@0> <body@0> \"\u20ac\"");
        yield return () =>
            (
                "<svg viewbox='0 0 1 1' xlink:href=x xml:lang=en><html><template><td>x</template>",
                "<head@0> <body@0> <svg@1/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]> <html@2/svg> <template@3/svg> <td@4/svg> \"x\""
            );
        yield return () =>
            (
                "<xmp></menu><fieldset>x<optgroup></path><a b='c",
                "<head@0> <body@0> <xmp@1> \"</menu><fieldset>x<optgroup></path><a b='c\""
            );
        yield return () => ("&#x;</tt></param><em>", "<head@0> <body@0> \"&#x;\" <em@1>");
        yield return () =>
            (
                "<a/b><section a=1 b></ol><a b=c d='e' f=\"g\" h><link a=1 b>",
                "<head@0> <body@0> <a@1[b=]> <section@1[a=1,b=]> <a@2[b=]> <a@2[b=c,d=e,f=g,h=]> <link@3[a=1,b=]>"
            );
        yield return () =>
            ("<area><colgroup></body></math></title></table>    ", "<head@0> <body@0> <area@1> \"    \"");
        yield return () => ("&nbsp;<dl>", "<head@0> <body@0> \"\u00a0\" <dl@1>");
        yield return () => ("</annotation-xml></></base><br/>", "<head@0> <body@0> <br@1>");
        yield return () =>
            (
                "<math definitionurl=q></br><b><svg viewbox='0 0 1 1' xlink:href=x xml:lang=en><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"></tbody><big a=1 b><script>//</scr</script><tfoot>",
                "<head@0> <body@0> <math@1/math[definitionURL=q]> <br@1> <b@1> <svg@2/svg[viewBox=0 0 1 1,xlink:href=x,xml:lang=en]> <big@2[a=1,b=]> <script@3> \"//</scr\""
            );
        yield return () =>
            (
                "</link></keygen><a/b><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\">",
                "<head@0> <body@0> <a@1[b=]>"
            );
        yield return () =>
            (
                "&#x;</math>\n<mi><!DOCTYPE x></path><xmp><b></xmp><font>",
                "<head@0> <body@0> \"&#x;\n\" <mi@1> <xmp@2> \"<b>\" <font@2>"
            );
        yield return () =>
            (
                "</listing></address></h1><ul><desc a=1 b></tt><code>",
                "<head@0> <body@0> <ul@1> <desc@2[a=1,b=]> <code@3>"
            );
        yield return () =>
            (
                "<title>a&amp;b</title>&nbsp;<noembed><style></p><html><keygen>",
                "<head@0> <title@1> \"a&b\" <body@0> \"\u00a0\" <noembed@1> \"<style></p><html><keygen>\""
            );
        yield return () =>
            (
                "&#65<textarea>\n<marquee><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"></noscript><a/b>&#x80;<br/>",
                "<head@0> <body@0> \"A\" <textarea@1> \"<marquee><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"></noscript><a/b>\u20ac<br/>\""
            );
        yield return () => ("<dl><p \u00c4\u00d6=1></link></wbr>", "<head@0> <body@0> <dl@1> <p@2[\u00c4\u00d6=1]>");
        yield return () => ("<font><a b='c", "<head@0> <body@0> <font@1>");
        yield return () =>
            ("<head>&AMP;\n<a b='c'd><menu>&notit;", "<head@0> <body@0> \"&\n\" <a@1[b=c,d=]> <menu@2> \"\u00acit;\"");
        yield return () =>
            (
                "<math a=1 b><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\"></><body><math><ol></button><td><p \u00c4\u00d6=1><iframe>",
                "<head@0> <body@0> <math@1/math[a=1,b=]> <math@1/math> <ol@1> <p@2[\u00c4\u00d6=1]> <iframe@3>"
            );
        yield return () =>
            ("<keygen a=1 b><li><hr><font><a b='c", "<head@0> <body@0> <keygen@1[a=1,b=]> <li@1> <hr@2> <font@2>");
        yield return () =>
            (
                "<marquee><math><table></center><button><select><option>a</select></p><!DOCTYPE x>",
                "<head@0> <body@0> <marquee@1> <math@2/math> <button@2> <select@3> <option@4> \"a\" <p@3> <table@2>"
            );
        yield return () =>
            (
                "<small><script>a</script>&notit;<!---></img><tbody>",
                "<head@0> <body@0> <small@1> <script@2> \"a\" \"\u00acit;\" <!---->"
            );
        yield return () => ("<p \u00c4\u00d6=1></xmp></b>", "<head@0> <body@0> <p@1[\u00c4\u00d6=1]>");
        yield return () =>
            (
                "<iframe><b></iframe><a href=\"?x=1&amp=2\"><tr><xmp><b></xmp><dl><noscript><textarea>&copy=&unknown;",
                "<head@0> <body@0> <iframe@1> \"<b>\" <a@1[href=?x=1&amp=2]> <xmp@2> \"<b>\" <dl@2> <noscript@3> <textarea@4> \"\u00a9=&unknown;\""
            );
        yield return () =>
            ("</s><input value=\"a&amp;b\" disabled>", "<head@0> <body@0> <input@1[value=a&b,disabled=]>");
        yield return () =>
            (
                "<fieldset><math definitionurl=q>&#x80;</rp><select><option>a</select></image></p x>",
                "<head@0> <body@0> <fieldset@1> <math@2/math[definitionURL=q]> \"\u20ac\" <select@3/math> <option@4/math> \"a\" <p@2>"
            );
        yield return () =>
            (
                "</tfoot><a b=><optgroup><h1>&#128;<nobr>&#x110000;",
                "<head@0> <body@0> <a@1[b=]> <optgroup@2> <h1@3> \"\u20ac\" <nobr@4> \"\ufffd\""
            );
        yield return () =>
            (
                "<input value=\"a&amp;b\" disabled></br><big a=1 b><html><script>a</script><mi>\n&#xD800;<rb><form>",
                "<head@0> <body@0> <input@1[value=a&b,disabled=]> <br@1> <big@1[a=1,b=]> <script@2> \"a\" <mi@2> \"\n\ufffd\" <rb@3> <form@4>"
            );
        yield return () => ("&amp;</thead><ol><image><menu></div>", "<head@0> <body@0> \"&\" <ol@1> <img@2> <menu@2>");
        yield return () =>
            (
                "<foreignObject><base></center><noembed></noembed><li><s>&AMP;&#x41;<table>",
                "<head@0> <body@0> <foreignobject@1> <base@2> <noembed@2> <li@2> <s@3> \"&A\" <table@4>"
            );
        yield return () =>
            (
                "<!----><fieldset></h1><math definitionurl=q>",
                "<head@0> <body@0> <fieldset@1> <math@2/math[definitionURL=q]>"
            );
        yield return () =>
            (
                "<noscript a=1 b></iframe><ol></area><h3><code><foreignObject a=1 b></tr></template>",
                "<head@0> <noscript@1[a=1,b=]> <body@0> <ol@1> <h3@2> <code@3> <foreignobject@4[a=1,b=]>"
            );
        yield return () => ("<!---></form><h3></img><font>", "<head@0> <body@0> <h3@1> <font@2>");
        yield return () => ("a&b<x-y>\t</caption>", "<head@0> <body@0> \"a&b\" <x-y@1> \"\t\"");
        yield return () =>
            ("<td a=1 b></applet><ul><iframe><b></iframe>", "<head@0> <body@0> <ul@1> <iframe@2> \"<b>\"");
        yield return () =>
            (
                "<li><small>&#x;</tfoot><template><td>x</template>  <dl>",
                "<head@0> <body@0> <li@1> <small@2> \"&#x;\" <template@3> <td@4> \"x\" \"  \" <dl@3>"
            );
        yield return () => ("<span></form></object>x</i><body>&amp;", "<head@0> <body@0> <span@1> \"x&\"");
        yield return () =>
            (
                "<img>x<nobr><caption><colgroup><br>ya&b<ul>",
                "<head@0> <body@0> <img@1> \"x\" <nobr@1> <br@2> \"ya&b\" <ul@2>"
            );
        yield return () =>
            (
                "\n<caption><nobr><colgroup></title><form><optgroup><h1><span><td><form><tfoot><ul><nobr>",
                "<head@0> <body@0> <nobr@1> <form@1> <nobr@2> <optgroup@3> <h1@2> <nobr@3> <span@4> <ul@3> <nobr@4> <nobr@4>"
            );
        yield return () =>
            (
                "<table></form> <p><style>a&b<!--c--><font><option><hr><col>\ny",
                "<head@0> <body@0> <p@1> <style@2> \"a&b<!--c--><font><option><hr><col>\ny\" <table@1> \" \""
            );
        yield return () =>
            ("<input></img> </nobr><img><optgroup>", "<head@0> <body@0> <input@1> \" \" <img@1> <optgroup@1>");
        yield return () =>
            (
                "</caption><input type=hidden></col><script><math></b><thead><input type=text>\n</h1></style></col>",
                "<head@0> <body@0> <input@1[type=hidden]> <script@1> \"<math></b><thead><input type=text>\n</h1></style></col>\""
            );
        yield return () => ("</col><br><!--c-->", "<head@0> <body@0> <br@1> <!--c-->");
        yield return () =>
            (
                "</svg></h1><form><p><tbody></i></tfoot><p><colgroup><h1><script><thead><h1>",
                "<head@0> <body@0> <form@1> <p@2> <p@2> <h1@2> <script@3> \"<thead><h1>\""
            );
        yield return () =>
            (
                "<tr><a><a></style></li>  <marquee></head><td><span>y</select><applet><form>",
                "<head@0> <body@0> <a@1> <a@1> \"  \" <marquee@2> <span@3> \"y\" <applet@4> <form@5>"
            );
        yield return () => ("</form><html></form></tr>a&b</select>  </head>", "<head@0> <body@0> \"a&b  \"");
        yield return () => ("<textarea></textarea></head>", "<head@0> <body@0> <textarea@1>");
        yield return () =>
            (
                "<input></img></a></em></style></font></template><form><em>",
                "<head@0> <body@0> <input@1> <form@1> <em@2>"
            );
        yield return () =>
            (
                "<input type=hidden><textarea><script>  ",
                "<head@0> <body@0> <input@1[type=hidden]> <textarea@1> \"<script>  \""
            );
        yield return () =>
            (
                "<input type=text><style><optgroup>x<colgroup>",
                "<head@0> <body@0> <input@1[type=text]> <style@1> \"<optgroup>x<colgroup>\""
            );
        yield return () =>
            (
                "<option><input type=hidden>\n</tbody><input type=text><colgroup></i><textarea></tr><body><form></a></textarea>",
                "<head@0> <body@0> <option@1> <input@2[type=hidden]> \"\n\" <input@2[type=text]> <textarea@2> \"</tr><body><form></a>\""
            );
        yield return () =>
            (
                "<form></nobr><textarea><math><body><div></nobr><div> <ul></table></caption><colgroup>",
                "<head@0> <body@0> <form@1> <textarea@2> \"<math><body><div></nobr><div> <ul></table></caption><colgroup>\""
            );
        yield return () =>
            (
                "</script></td></div><form><marquee><tfoot></button><span><form></head><th><optgroup><table>",
                "<head@0> <body@0> <form@1> <marquee@2> <span@3> <optgroup@4> <table@5>"
            );
        yield return () => ("</object>x</em></hr><body><html>", "<head@0> <body@0> \"x\"");
        yield return () =>
            (
                "</body><object></form><optgroup>x</body></optgroup><!--c--><tr>&amp;<html></br><template>",
                "<head@0> <body@0> <object@1> <optgroup@2> \"x\" <!--c--> \"&\" <br@2> <template@2>"
            );
        yield return () =>
            (
                "y<b><!--c--></em><template>\n\n<table>",
                "<head@0> <body@0> \"y\" <b@1> <!--c--> <template@2> \"\n\n\" <table@3>"
            );
        yield return () => ("</textarea></thead></span>&amp;<nobr>&amp;", "<head@0> <body@0> \"&\" <nobr@1> \"&\"");
        yield return () =>
            (
                "<tr></ul></tr> </object>\n<span><em></td></ul><form>",
                "<head@0> <body@0> \" \n\" <span@1> <em@2> <form@3>"
            );
        yield return () => ("<span></nobr><applet></head></select><tfoot>", "<head@0> <body@0> <span@1> <applet@2>");
        yield return () =>
            (
                "<font></select></td><!--c--><form><hr> <li>\n<!--c-->",
                "<head@0> <body@0> <font@1> <!--c--> <form@2> <hr@3> \" \" <li@3> \"\n\" <!--c-->"
            );
        yield return () => ("<form><textarea><table>", "<head@0> <body@0> <form@1> <textarea@2> \"<table>\"");
        yield return () =>
            (
                "</object><input type=hidden><style><svg><table>",
                "<head@0> <body@0> <input@1[type=hidden]> <style@1> \"<svg><table>\""
            );
        yield return () =>
            (
                "<tbody></option></form><object></script><input><textarea>\n",
                "<head@0> <body@0> <object@1> <input@2> <textarea@2>"
            );
        yield return () =>
            (
                "<title>y<tr></colgroup><body><tbody><col></html>&amp;<head><svg></li></title><td>",
                "<head@0> <title@1> \"y<tr></colgroup><body><tbody><col></html>&<head><svg></li>\" <body@0>"
            );
        yield return () =>
            (
                "</td><marquee><form>a&b<colgroup>&amp;</thead><select><object></b><span>",
                "<head@0> <body@0> <marquee@1> <form@2> \"a&b&\" <select@3> <object@4> <span@5>"
            );
        yield return () => ("  <table>y<head></title></div><b>", "<head@0> <body@0> \"y\" <b@1> <table@1>");
        yield return () => ("</hr><form></tbody><em><form></math>", "<head@0> <body@0> <form@1> <em@2>");
        yield return () =>
            ("</span><p></li></em><div>&amp;<li>x", "<head@0> <body@0> <p@1> <div@1> \"&\" <li@2> \"x\"");
        yield return () =>
            (
                "</th><img><span>x</script></head><br></button></tr><form><marquee><tr></li><button>",
                "<head@0> <body@0> <img@1> <span@1> \"x\" <br@2> <form@2> <marquee@3> <button@4>"
            );
        yield return () =>
            (
                "</nobr></template><hr><head><math>\n<svg></math><form><form>",
                "<head@0> <body@0> <hr@1> <math@1/math> \"\n\" <svg@2/math> <form@1>"
            );
        yield return () => ("<title></caption><table>", "<head@0> <title@1> \"</caption><table>\" <body@0>");
        yield return () => ("</span></a><form></input><h1>", "<head@0> <body@0> <form@1> <h1@2>");
        yield return () =>
            (
                "</title><input type=text></textarea><tr><thead></img><form><span><i><head><marquee><ul><!--c--><a>",
                "<head@0> <body@0> <input@1[type=text]> <form@1> <span@2> <i@3> <marquee@4> <ul@5> <!--c--> <a@6>"
            );
        yield return () =>
            (
                "<input type=hidden>x</tbody>\n</th><form></script><marquee><marquee></em><!--c-->a&b  <title>",
                "<head@0> <body@0> <input@1[type=hidden]> \"x\n\" <form@1> <marquee@2> <marquee@3> <!--c--> \"a&b  \" <title@4>"
            );
        yield return () =>
            (
                "</style></input>a&b<a><font><applet><caption><object>",
                "<head@0> <body@0> \"a&b\" <a@1> <font@2> <applet@3> <object@4>"
            );
        yield return () =>
            ("</thead><template></form><col><p></tbody> </input>", "<head@0> <template@1> <col@2> \" \" <body@0>");
        yield return () => ("<li><hr></button></input><b><button>", "<head@0> <body@0> <li@1> <hr@2> <b@2> <button@3>");
        yield return () =>
            (
                "<ul><br><object><col><applet><td><math></span><template>  <applet>",
                "<head@0> <body@0> <ul@1> <br@2> <object@2> <applet@3> <math@4/math> <template@5/math> \"  \" <applet@6/math>"
            );
        yield return () =>
            (
                "a&b</i><input type=hidden><col><input>  </li><math></ul> <form></form></button>",
                "<head@0> <body@0> \"a&b\" <input@1[type=hidden]> <input@1> \"  \" <math@1/math> \" \" <form@2/math>"
            );
        yield return () =>
            (
                "</font></p></option></applet><option><p></form><nobr></img></img><div>",
                "<head@0> <body@0> <option@1> <p@2> <nobr@3> <div@2>"
            );
        yield return () =>
            (
                "\n  <object></html><math></tr><head></caption><thead><colgroup>",
                "<head@0> <body@0> <object@1> <math@2/math>"
            );
        yield return () =>
            (
                "</td><body><svg><style></script></head>x<html></title><caption><span><style>",
                "<head@0> <body@0> <svg@1/svg> <style@2/svg> \"x\" <html@3/svg> <caption@4/svg> <span@1> <style@2>"
            );
        yield return () =>
            (
                "<p><object><applet>  <marquee>x</span></em><tr><svg>a&b",
                "<head@0> <body@0> <p@1> <object@2> <applet@3> \"  \" <marquee@4> \"x\" <svg@5/svg> \"a&b\""
            );
        yield return () =>
            (
                "</input><caption><option></col><input>y</col><em><p>",
                "<head@0> <body@0> <option@1> <input@2> \"y\" <em@2> <p@3>"
            );
        yield return () =>
            (
                "<marquee><thead></form><script></colgroup><applet>x<p></title><td>",
                "<head@0> <body@0> <marquee@1> <script@2> \"</colgroup><applet>x<p></title><td>\""
            );
        yield return () => ("a&b</style> <button></tbody>", "<head@0> <body@0> \"a&b \" <button@1>");
        yield return () =>
            (
                "\n</caption><option></div></tr></li></optgroup><!--c--><p>",
                "<head@0> <body@0> <option@1> <!--c--> <p@2>"
            );
        yield return () => ("</form><th>a&b<body></caption><h1></style></tfoot>", "<head@0> <body@0> \"a&b\" <h1@1>");
        yield return () => ("</tfoot>&amp;<div>", "<head@0> <body@0> \"&\" <div@1>");
        yield return () =>
            (
                "<head>x</applet></select> <img><em><th><input type=hidden></html></th><input><textarea>",
                "<head@0> <body@0> \"x \" <img@1> <em@1> <input@2[type=hidden]> <input@2> <textarea@2>"
            );
        yield return () => ("<input></td></applet></th><col>&amp;", "<head@0> <body@0> <input@1> \"&\"");
        yield return () =>
            (
                "<applet></option><ul><td><br><tbody><colgroup>y</marquee><object><hr> </li>",
                "<head@0> <body@0> <applet@1> <ul@2> <br@3> \"y\" <object@3> <hr@4> \" \""
            );
        yield return () =>
            (
                "<!--c--><nobr><!--c--> <form></p></i><button>",
                "<head@0> <body@0> <nobr@1> <!--c--> \" \" <form@2> <p@3> <button@3>"
            );
        yield return () =>
            (
                "</head>\n<object></applet><table><thead><caption></optgroup><caption>",
                "<head@0> \"\n\" <body@0> <object@1> <table@2> <thead@3> <caption@3> <caption@3>"
            );
        yield return () =>
            (
                "<template><input type=text></form> </p><!--c-->",
                "<head@0> <template@1> <input@2[type=text]> \" \" <p@2> <!--c--> <body@0>"
            );
        yield return () =>
            ("</style><style><html><input type=text>", "<head@0> <style@1> \"<html><input type=text>\" <body@0>");
        yield return () =>
            (
                "</td></form></select><form><form></span> </a> <html><style><template>",
                "<head@0> <body@0> <form@1> \"  \" <style@2> \"<template>\""
            );
        yield return () => ("</p><thead><title>", "<head@0> <body@0> <title@1>");
        yield return () =>
            (
                "<form><!--c--><style></thead><!--c-->y</img></math><b>",
                "<head@0> <body@0> <form@1> <!--c--> <style@2> \"</thead><!--c-->y</img></math><b>\""
            );
        yield return () =>
            (
                "</title></font><ul><input type=text><thead><div><form></script>",
                "<head@0> <body@0> <ul@1> <input@2[type=text]> <div@2> <form@3>"
            );
        yield return () => ("<hr></form><svg></form>  ", "<head@0> <body@0> <hr@1> <svg@1/svg> \"  \"");
        yield return () =>
            (
                "<thead><nobr></tbody><col><input type=hidden><title><object><input type=text><math><p>",
                "<head@0> <body@0> <nobr@1> <input@2[type=hidden]> <title@2> \"<object><input type=text><math><p>\""
            );
        yield return () =>
            (
                "<button> <button><option></a><svg>",
                "<head@0> <body@0> <button@1> \" \" <button@1> <option@2> <svg@3/svg>"
            );
        yield return () =>
            (
                "<option></applet></body><thead><style><object><p><form>xy</form>\nx</style>",
                "<head@0> <body@0> <option@1> <style@2> \"<object><p><form>xy</form>\nx\""
            );
        yield return () => ("<applet><button><form>", "<head@0> <body@0> <applet@1> <button@2> <form@3>");
        yield return () =>
            (
                "<style> </thead><!--c--></div><object></font><nobr>y<form> <input type=hidden><form>",
                "<head@0> <style@1> \" </thead><!--c--></div><object></font><nobr>y<form> <input type=hidden><form>\" <body@0>"
            );
        yield return () =>
            (
                "<span></form></object> <input type=text><input><tfoot><title></table>",
                "<head@0> <body@0> <span@1> \" \" <input@2[type=text]> <input@2> <title@2> \"</table>\""
            );
        yield return () =>
            (
                "<marquee><tfoot></i><i>a&by<script></p></textarea></tbody>",
                "<head@0> <body@0> <marquee@1> <i@2> \"a&by\" <script@3> \"</p></textarea></tbody>\""
            );
        yield return () =>
            (
                "<template></head>&amp;<input></thead><!--c--><body><script>",
                "<head@0> <template@1> \"&\" <input@2> <!--c--> <script@2> <body@0>"
            );
        yield return () =>
            ("</img>  <form></b><th><nobr><font><hr>", "<head@0> <body@0> <form@1> <nobr@2> <font@3> <hr@4>");
        yield return () =>
            (
                "</colgroup></head></font><optgroup></marquee><input type=text>  <em><tbody></form>\n<!--c--> ",
                "<head@0> <body@0> <optgroup@1> <input@2[type=text]> \"  \" <em@2> \"\n\" <!--c--> \" \""
            );
        yield return () => ("<!--c--><style><math>", "<head@0> <style@1> \"<math>\" <body@0>");
        yield return () =>
            (
                "</optgroup><head><br></th><b><table></th></nobr><object></font><optgroup><form><button>",
                "<head@0> <body@0> <br@1> <b@1> <object@2> <optgroup@3> <form@4> <button@4> <table@2>"
            );
        yield return () =>
            (
                "</input><button><colgroup><button>a&b</hr><form><!--c-->a&b</a><svg></select>",
                "<head@0> <body@0> <button@1> <button@1> \"a&b\" <form@2> <!--c--> \"a&b\" <svg@3/svg>"
            );
        yield return () =>
            (
                "<form><select></table> <svg><h1><style><b>  ",
                "<head@0> <body@0> <form@1> <select@2> \" \" <svg@3/svg> <h1@3> <style@4> \"<b>  \""
            );
        yield return () => ("<script><col>y<div></html>", "<head@0> <script@1> \"<col>y<div></html>\" <body@0>");
        yield return () =>
            (
                "</marquee>a&by</p><a></li></tbody><td><input><b></table><div>",
                "<head@0> <body@0> \"a&by\" <p@1> <a@1> <input@2> <b@2> <div@3>"
            );
        yield return () => ("<em><colgroup><head><template><style>", "<head@0> <body@0> <em@1> <template@2> <style@3>");
        yield return () =>
            (
                "<input type=hidden></option><marquee><html><select>",
                "<head@0> <body@0> <input@1[type=hidden]> <marquee@1> <select@2>"
            );
        yield return () =>
            (
                "</body></body>&amp;<math></input><ul></select><optgroup><nobr>y<head><colgroup><h1><col>",
                "<head@0> <body@0> \"&\" <math@1/math> <ul@1> <optgroup@2> <nobr@3> \"y\" <h1@4>"
            );
        yield return () => ("<a><form></font>", "<head@0> <body@0> <a@1> <form@2>");
        yield return () =>
            (
                "</th><math></html></td><svg><optgroup><a></html><nobr><nobr></colgroup><option>",
                "<head@0> <body@0> <math@1/math> <svg@2/math> <optgroup@3/math> <a@4/math> <nobr@1> <nobr@1> <option@2>"
            );
        yield return () => ("<marquee><br><b><form>", "<head@0> <body@0> <marquee@1> <br@2> <b@2> <form@3>");
        yield return () => ("</math></table></marquee>\n<div></textarea> ", "<head@0> <body@0> <div@1> \" \"");
        yield return () =>
            (
                "<em><h1><a><body><em><p><img><title></tr><title>  ",
                "<head@0> <body@0> <em@1> <h1@2> <a@3> <em@4> <p@5> <img@6> <title@6> \"</tr><title>  \""
            );
        yield return () =>
            (
                "</col><tr><font>&amp;</option></math><button></b></i></i><input><hr><optgroup>",
                "<head@0> <body@0> <font@1> \"&\" <button@2> <input@3> <hr@3> <optgroup@3>"
            );
        yield return () =>
            (
                "<optgroup></th></col></button><tfoot></head><input type=hidden></ul></tr></nobr></applet><em><math>",
                "<head@0> <body@0> <optgroup@1> <input@2[type=hidden]> <em@2> <math@3/math>"
            );
        yield return () => ("<colgroup></img><optgroup><form>", "<head@0> <body@0> <optgroup@1> <form@2>");
        yield return () =>
            (
                "<tbody><div><th><applet></body></select><em></i></td><p>&amp;<ul></svg></th>",
                "<head@0> <body@0> <div@1> <applet@2> <em@3> <p@4> \"&\" <ul@4>"
            );
        yield return () =>
            ("<table><br><input type=hidden>", "<head@0> <body@0> <br@1> <table@1> <input@2[type=hidden]>");
        yield return () =>
            (
                "<style><style><tfoot></html><svg><optgroup>y<col></tfoot><i><p><br><form></marquee>",
                "<head@0> <style@1> \"<style><tfoot></html><svg><optgroup>y<col></tfoot><i><p><br><form></marquee>\" <body@0>"
            );
        yield return () =>
            (
                "</i></script><input type=text><svg></object><span>",
                "<head@0> <body@0> <input@1[type=text]> <svg@1/svg> <span@1>"
            );
        yield return () =>
            (
                "<thead></hr><colgroup><title></hr></thead></template><i><tr></p><b><input type=hidden>",
                "<head@0> <body@0> <title@1> \"</hr></thead></template><i><tr></p><b><input type=hidden>\""
            );
        yield return () =>
            (
                "<form><tbody> <td></form><br></span><input type=text><form>y<font>",
                "<head@0> <body@0> <form@1> \" \" <br@1> <input@1[type=text]> <form@1> \"y\" <font@2>"
            );
        yield return () => ("</ul></col></div></script>a&b</form></tr> <i>", "<head@0> <body@0> \"a&b \" <i@1>");
        yield return () =>
            (
                "</li><head><template><input type=hidden><nobr><marquee><option></em>x</caption></tr></form>",
                "<head@0> <template@1> <input@2[type=hidden]> <nobr@2> <marquee@3> <option@4> \"x\" <body@0>"
            );
        yield return () => (" <div></i><b>", "<head@0> <body@0> <div@1> <b@2>");
        yield return () =>
            (
                "<th></thead><textarea><col><th></input></head></math></em><optgroup></form><style>",
                "<head@0> <body@0> <textarea@1> \"<col><th></input></head></math></em><optgroup></form><style>\""
            );
        yield return () => ("<!--c--><font></option></textarea>", "<head@0> <body@0> <font@1>");
        yield return () =>
            (
                "</colgroup><li></font><li><tbody><ul><object>x<option></span></a>",
                "<head@0> <body@0> <li@1> <li@1> <ul@2> <object@3> \"x\" <option@4>"
            );
        yield return () =>
            ("<applet><em></head><button><body></head><th></a>", "<head@0> <body@0> <applet@1> <em@2> <button@3>");
        yield return () => ("<span><head><button>", "<head@0> <body@0> <span@1> <button@2>");
        yield return () =>
            (
                "<div><applet></img></tbody><object></form><div>",
                "<head@0> <body@0> <div@1> <applet@2> <object@3> <div@4>"
            );
        yield return () =>
            (
                "</head><span><template></textarea></li><tbody></hr><optgroup><!--c--></head>",
                "<head@0> <body@0> <span@1> <template@2> <tbody@3> <optgroup@3> <!--c-->"
            );
        yield return () => ("</b></marquee></li></i><hr><textarea>", "<head@0> <body@0> <hr@1> <textarea@1>");
        yield return () => ("</textarea><td></caption></li>", "<head@0> <body@0>");
        yield return () => ("<optgroup></body><html>", "<head@0> <body@0> <optgroup@1>");
        yield return () =>
            (
                "<input type=hidden><a>   <object>y<li><font><col><math></applet><colgroup><br>",
                "<head@0> <body@0> <input@1[type=hidden]> <a@1> \"   \" <object@2> \"y\" <li@3> <font@4> <math@5/math> <colgroup@6/math> <br@5>"
            );
        yield return () => ("<col><hr>a&b</tbody><p>", "<head@0> <body@0> <hr@1> \"a&b\" <p@1>");
        yield return () =>
            ("<input type=hidden><font></table></template>", "<head@0> <body@0> <input@1[type=hidden]> <font@1>");
        yield return () => ("<span></input>\n<colgroup>", "<head@0> <body@0> <span@1> \"\n\"");
        yield return () =>
            (
                "<marquee></form><math><body><textarea></svg><img><nobr><title>",
                "<head@0> <body@0> <marquee@1> <math@2/math> <textarea@2> \"</svg><img><nobr><title>\""
            );
        yield return () =>
            ("y<style><svg><template><form><tr>", "<head@0> <body@0> \"y\" <style@1> \"<svg><template><form><tr>\"");
        yield return () =>
            (
                "<input type=hidden></textarea><input type=hidden></math><body>y  ",
                "<head@0> <body@0> <input@1[type=hidden]> <input@1[type=hidden]> \"y  \""
            );
        yield return () =>
            (
                "<tbody><marquee><em><form><ul><tfoot></button><th><col><br>",
                "<head@0> <body@0> <marquee@1> <em@2> <form@3> <ul@4> <br@5>"
            );
        yield return () =>
            (
                "</button></title>a&b<div></tfoot><i></script><select></marquee></textarea><tr><form>",
                "<head@0> <body@0> \"a&b\" <div@1> <i@2> <select@3> <form@4>"
            );
        yield return () =>
            (
                "<!--c--></ul><b></font></img><!--c--><optgroup></td><body><div></marquee></hr><button></col>",
                "<head@0> <body@0> <b@1> <!--c--> <optgroup@2> <div@3> <button@4>"
            );
        yield return () =>
            (
                "<svg><i><math></em></template></textarea></th></object><caption><input><applet></title><select>",
                "<head@0> <body@0> <svg@1/svg> <i@1> <math@2/math> <caption@3/math> <input@4/math> <applet@5/math> <select@6/math>"
            );
        yield return () =>
            (
                "<colgroup>&amp;<hr><!--c--><object><script></form></form>",
                "<head@0> <body@0> \"&\" <hr@1> <!--c--> <object@1> <script@2> \"</form></form>\""
            );
        yield return () =>
            (
                "</tr></tbody>a&b<optgroup><form><input type=hidden><nobr>",
                "<head@0> <body@0> \"a&b\" <optgroup@1> <form@2> <input@3[type=hidden]> <nobr@3>"
            );
        yield return () => ("<nobr>  <thead></tfoot>", "<head@0> <body@0> <nobr@1> \"  \"");
        yield return () => ("<title></font><style></form>y", "<head@0> <title@1> \"</font><style></form>y\" <body@0>");
        yield return () => ("<applet><colgroup>x", "<head@0> <body@0> <applet@1> \"x\"");
        yield return () =>
            ("</form><applet><ul><font><button>", "<head@0> <body@0> <applet@1> <ul@2> <font@3> <button@4>");
        yield return () => ("<em><form><i>", "<head@0> <body@0> <em@1> <form@2> <i@3>");
        yield return () => ("</ul><th></tfoot><h1><textarea><ul>", "<head@0> <body@0> <h1@1> <textarea@2> \"<ul>\"");
        yield return () =>
            (
                "<input type=text><body><applet><table></em><template></style><title> </ul><head><svg></span>",
                "<head@0> <body@0> <input@1[type=text]> <applet@1> <table@2> <template@3> <title@4> \" </ul><head><svg></span>\""
            );
        yield return () =>
            (
                "</form><math>\n<nobr><th><object>a&b</textarea><font>",
                "<head@0> <body@0> <math@1/math> \"\n\" <nobr@1> <object@2> \"a&b\" <font@3>"
            );
        yield return () =>
            (
                "</style><input type=text><option></template><font></object><style></tfoot>",
                "<head@0> <body@0> <input@1[type=text]> <option@1> <font@2> <style@3> \"</tfoot>\""
            );
        yield return () =>
            (
                "</script></marquee>  <thead>y</i><b></select><hr><thead><svg><optgroup></li>",
                "<head@0> <body@0> \"y\" <b@1> <hr@2> <svg@2/svg> <optgroup@3/svg>"
            );
        yield return () => (" x<body><form><option>  ", "<head@0> <body@0> \"x\" <form@1> <option@2> \"  \"");
        yield return () =>
            (
                "</math><input type=hidden><td><input type=hidden><applet></nobr><tfoot>\n<h1><ul><th><tbody></applet><marquee>",
                "<head@0> <body@0> <input@1[type=hidden]> <input@1[type=hidden]> <applet@1> \"\n\" <h1@2> <ul@3> <marquee@1>"
            );
        yield return () =>
            (
                "<input type=hidden><a></thead></font>a&b<ul></button>",
                "<head@0> <body@0> <input@1[type=hidden]> <a@1> \"a&b\" <ul@2>"
            );
        yield return () =>
            (
                "</select><hr><caption><tfoot><ul><form><body></em><title><optgroup><input type=text>",
                "<head@0> <body@0> <hr@1> <ul@1> <form@2> <title@3> \"<optgroup><input type=text>\""
            );
        yield return () => ("</button><title></td></p>\n<form>", "<head@0> <title@1> \"</td></p>\n<form>\" <body@0>");
        yield return () =>
            (
                "<div>\n</button><textarea>&amp;<tr></br></textarea>&amp;",
                "<head@0> <body@0> <div@1> \"\n\" <textarea@2> \"&<tr></br>\" \"&\""
            );
        yield return () => ("</a><input><p><th>", "<head@0> <body@0> <input@1> <p@1>");
        yield return () =>
            (
                "</nobr><input><textarea><optgroup><template></thead><form><b>",
                "<head@0> <body@0> <input@1> <textarea@1> \"<optgroup><template></thead><form><b>\""
            );
        yield return () => ("</svg><svg></img><nobr>", "<head@0> <body@0> <svg@1/svg> <nobr@1>");
        yield return () =>
            (
                "<!--c--><textarea><object>x</caption><i><button></p>",
                "<head@0> <body@0> <textarea@1> \"<object>x</caption><i><button></p>\""
            );
        yield return () => ("<form></li><col>", "<head@0> <body@0> <form@1>");
        yield return () =>
            (
                "</a><select></select></svg><em><script><style>&amp;</html></span></script>",
                "<head@0> <body@0> <select@1> <em@1> <script@2> \"<style>&amp;</html></span>\""
            );
        yield return () =>
            (
                "<br>  </button><option><ul></input><td><html><p><head><caption>",
                "<head@0> <body@0> <br@1> \"  \" <option@1> <ul@2> <p@3>"
            );
        yield return () =>
            (
                "<form></math></caption><button><tbody></option><h1></font></select>",
                "<head@0> <body@0> <form@1> <button@2> <h1@3>"
            );
        yield return () =>
            (
                "  <body><input></optgroup><!--c--><tbody>y<form></font><tr></colgroup>a&b<optgroup>",
                "<head@0> <body@0> <input@1> <!--c--> \"y\" <form@1> \"a&b\" <optgroup@2>"
            );
        yield return () =>
            (
                "<!--c-->\n<button><font><caption><applet></select></input><button></button><body>",
                "<head@0> <body@0> <button@1> <font@2> <applet@3> <button@4>"
            );
        yield return () =>
            (
                "<textarea></math><!--c--></col><font><marquee><optgroup><math>a&b",
                "<head@0> <body@0> <textarea@1> \"</math><!--c--></col><font><marquee><optgroup><math>a&b\""
            );
        yield return () => ("<nobr><span><optgroup><tfoot> ", "<head@0> <body@0> <nobr@1> <span@2> <optgroup@3> \" \"");
        yield return () =>
            (
                "<style></br></body><ul><input type=text>a&b<nobr><td><input type=hidden><input type=text><span>xy",
                "<head@0> <style@1> \"</br></body><ul><input type=text>a&b<nobr><td><input type=hidden><input type=text><span>xy\" <body@0>"
            );
        yield return () =>
            (
                "<head><style><head><i></hr></tfoot><math></form><input type=hidden><tbody><object><thead><textarea>",
                "<head@0> <style@1> \"<head><i></hr></tfoot><math></form><input type=hidden><tbody><object><thead><textarea>\" <body@0>"
            );
        yield return () =>
            (
                "<title><h1> <style><script></h1><!--c--><caption><hr><svg><head>",
                "<head@0> <title@1> \"<h1> <style><script></h1><!--c--><caption><hr><svg><head>\" <body@0>"
            );
        yield return () =>
            ("</col><input type=hidden><template></button>", "<head@0> <body@0> <input@1[type=hidden]> <template@1>");
        yield return () =>
            (
                "<form><math></tbody></thead><hr><body><a> </template><b></form><tbody></tr>",
                "<head@0> <body@0> <form@1> <math@2/math> <hr@2> <a@2> \" \" <b@3>"
            );
        yield return () => ("</tr><h1></p>", "<head@0> <body@0> <h1@1> <p@2>");
        yield return () =>
            (
                "&amp;</span><input type=hidden><optgroup>&amp;\n<html></applet><h1><form></title><b><tfoot>",
                "<head@0> <body@0> \"&\" <input@1[type=hidden]> <optgroup@1> \"&\n\" <h1@2> <form@3> <b@4>"
            );
        yield return () => ("<style></li></svg>", "<head@0> <style@1> \"</li></svg>\" <body@0>");
        yield return () =>
            (
                "<form>y<nobr><object><head></body></em></br></a><i>",
                "<head@0> <body@0> <form@1> \"y\" <nobr@2> <object@3> <br@4> <i@4>"
            );
        yield return () => ("</th></col>  ", "<head@0> <body@0>");
        yield return () =>
            (
                "<b></caption><caption><template><colgroup>y<caption></tr></th><form></p>  ",
                "<head@0> <body@0> <b@1> <template@2> <colgroup@3> \"y\" <caption@3> <form@4> <p@5> \"  \""
            );
        yield return () =>
            (
                "<template><template><colgroup></style><i><form><body><img><applet></form><p></span>",
                "<head@0> <template@1> <template@2> <colgroup@3> <i@3> <form@4> <img@4> <applet@4> <p@5> <body@0>"
            );
        yield return () => ("</tbody><em>x</col><tfoot></title></td></col></font>", "<head@0> <body@0> <em@1> \"x\"");
        yield return () =>
            ("<marquee><b><br></th><em>a&b<img>", "<head@0> <body@0> <marquee@1> <b@2> <br@3> <em@3> \"a&b\" <img@4>");
        yield return () =>
            (
                "</colgroup></table></p><button><input type=text><template><i></body><th></table><tbody><input><a>",
                "<head@0> <body@0> <button@1> <input@2[type=text]> <template@2> <i@3> <input@4> <a@4>"
            );
        yield return () => ("<td></h1>&amp;<head>", "<head@0> <body@0> \"&\"");
        yield return () =>
            (
                "</br><body><button><table></tr><em><ul><title><textarea><textarea></font><em>",
                "<head@0> <body@0> <br@1> <button@1> <em@2> <ul@3> <title@4> \"<textarea><textarea></font><em>\" <table@2>"
            );
        yield return () =>
            ("<html>y </form></th><p> <object><b>", "<head@0> <body@0> \"y \" <p@1> \" \" <object@2> <b@3>");
        yield return () => ("<col></button><span>", "<head@0> <body@0> <span@1>");
        yield return () =>
            (
                "<em></form></nobr><!--c--><thead></form><head><html><form></table><th></script>",
                "<head@0> <body@0> <em@1> <!--c--> <form@2>"
            );
        yield return () =>
            (
                "</ul></style><input type=hidden><h1></col><!--c-->",
                "<head@0> <body@0> <input@1[type=hidden]> <h1@1> <!--c-->"
            );
        yield return () =>
            (
                "<col><title><tr></td></table>&amp;</body><!--c--></div><tr><form><select>",
                "<head@0> <body@0> <title@1> \"<tr></td></table>&</body><!--c--></div><tr><form><select>\""
            );
        yield return () =>
            (
                "<title><html><html><col><input type=text><ul><tfoot><style>",
                "<head@0> <title@1> \"<html><html><col><input type=text><ul><tfoot><style>\" <body@0>"
            );
        yield return () =>
            (
                "<template><em><tr><caption><math><html><nobr></body><caption><font>  <colgroup>",
                "<head@0> <template@1> <em@2> <math@3/math> <html@4/math> <nobr@3> <font@4> \"  \" <body@0>"
            );
        yield return () =>
            (
                "<p></form>&amp;</br><img></thead><html></span><img><li>",
                "<head@0> <body@0> <p@1> \"&\" <br@2> <img@2> <img@2> <li@1>"
            );
        yield return () => ("</div><i></img><img><p>&amp;<colgroup>", "<head@0> <body@0> <i@1> <img@2> <p@2> \"&\"");
        yield return () =>
            (
                "<style></col><marquee>   <nobr></b>a&b<colgroup><svg><html>&amp;<input type=text><style>",
                "<head@0> <style@1> \"</col><marquee>   <nobr></b>a&b<colgroup><svg><html>&amp;<input type=text><style>\" <body@0>"
            );
        yield return () =>
            (
                "</html></style><span></td><td><template><!--c--></caption></style></h1></em>  \n",
                "<head@0> <body@0> <span@1> <template@2> <!--c--> \"  \n\""
            );
        yield return () => ("<ul><applet><math></html></body>", "<head@0> <body@0> <ul@1> <applet@2> <math@3/math>");
        yield return () =>
            (
                "&amp;<button>\n<option><em><col><optgroup></select>\n<tbody><td><script><hr>\n",
                "<head@0> <body@0> \"&\" <button@1> \"\n\" <option@2> <em@3> <optgroup@4> \"\n\" <script@5> \"<hr>\n\""
            );
        yield return () =>
            (
                "<!--c--></div></a></span></textarea><title><option><applet><span><body>",
                "<head@0> <title@1> \"<option><applet><span><body>\" <body@0>"
            );
        yield return () =>
            ("<applet></p></form><em>  <optgroup>", "<head@0> <body@0> <applet@1> <p@2> <em@2> \"  \" <optgroup@3>");
        yield return () =>
            (
                "<div>\n<table><col></math></hr>a&b</head><span>",
                "<head@0> <body@0> <div@1> \"\na&b\" <span@2> <table@2> <colgroup@3> <col@4>"
            );
        yield return () =>
            (
                "<b> </td></b><input type=hidden><input type=hidden><tr><html>",
                "<head@0> <body@0> <b@1> \" \" <input@1[type=hidden]> <input@1[type=hidden]>"
            );
        yield return () =>
            (
                "<p><th></svg><hr><input></img>a&b<template><br><caption></th>",
                "<head@0> <body@0> <p@1> <hr@1> <input@1> \"a&b\" <template@1> <br@2>"
            );
        yield return () =>
            (
                "</img></object><!--c--><b><p></p>\n<optgroup></object><body></nobr>\n",
                "<head@0> <body@0> <b@1> <p@2> \"\n\" <optgroup@2> \"\n\""
            );
        yield return () =>
            (
                "</input>&amp;</col>  <marquee></tr></tbody><option><i><tr><th>&amp;<li>",
                "<head@0> <body@0> \"&  \" <marquee@1> <option@2> <i@3> \"&\" <li@4>"
            );
        yield return () =>
            ("<em><script><form>  <thead><br><ul>", "<head@0> <body@0> <em@1> <script@2> \"<form>  <thead><br><ul>\"");
        yield return () =>
            ("<input type=text></button>a&ba&b</div>", "<head@0> <body@0> <input@1[type=text]> \"a&ba&b\"");
        yield return () =>
            (
                " </script><script></caption></ul><html><br><style><hr><script><font>",
                "<head@0> <script@1> \"</caption></ul><html><br><style><hr><script><font>\" <body@0>"
            );
        yield return () =>
            (
                "</svg><thead></hr><table><p></applet></form><input type=text><div><svg>",
                "<head@0> <body@0> <p@1> <input@2[type=text]> <div@1> <svg@2/svg> <table@1>"
            );
        yield return () => ("<object></marquee> x", "<head@0> <body@0> <object@1> \" x\"");
        yield return () =>
            (
                "</script><table> </option><caption><img></colgroup><textarea><script><li><b><td><em>",
                "<head@0> <body@0> <table@1> \" \" <caption@2> <img@3> <textarea@3> \"<script><li><b><td><em>\""
            );
        yield return () =>
            (
                "<li></p>&amp;</em><font><input type=hidden></button><p><tfoot></script><tfoot></form><nobr>",
                "<head@0> <body@0> <li@1> <p@2> \"&\" <font@2> <input@3[type=hidden]> <p@3> <nobr@4>"
            );
        yield return () =>
            (
                "</table><img><script><th></input><td><input type=text><em></colgroup><!--c--><form>",
                "<head@0> <body@0> <img@1> <script@1> \"<th></input><td><input type=text><em></colgroup><!--c--><form>\""
            );
        yield return () =>
            (
                "a&b</font><div></option></tbody></script><input><li></col><i></hr>x</div><html>",
                "<head@0> <body@0> \"a&b\" <div@1> <input@2> <li@2> <i@3> \"x\""
            );
        yield return () =>
            (
                "<tr></span></caption></div><select><tr></hr><th><input type=hidden><!--c--> <button><em><title>",
                "<head@0> <body@0> <select@1> <input@1[type=hidden]> <!--c--> \" \" <button@1> <em@2> <title@3>"
            );
        yield return () => ("<th></select></template></form><!--c-->", "<head@0> <body@0> <!--c-->");
        yield return () => ("<p><head></a>", "<head@0> <body@0> <p@1>");
        yield return () =>
            (
                " <body><colgroup>  </tbody> <em><input type=hidden>&amp;</ul>y",
                "<head@0> <body@0> \"   \" <em@1> <input@2[type=hidden]> \"&y\""
            );
        yield return () =>
            (
                "a&b</object></form></tr></form>y</form></span><li></li></math><button>",
                "<head@0> <body@0> \"a&by\" <li@1> <button@1>"
            );
        yield return () =>
            (
                "</script><select><object>\n<tfoot><caption></marquee></table><textarea></button><head>&amp;",
                "<head@0> <body@0> <select@1> <object@2> \"\n\" <textarea@3> \"</button><head>&\""
            );
        yield return () =>
            ("<script></title></font><col>a&b<em>", "<head@0> <script@1> \"</title></font><col>a&b<em>\" <body@0>");
        yield return () => ("</form><button><caption><span><tfoot><body>", "<head@0> <body@0> <button@1> <span@2>");
        yield return () =>
            (
                "</caption></span>a&b</b></form></html><head></button></font>  \n</table>",
                "<head@0> <body@0> \"a&b  \n\""
            );
        yield return () =>
            (
                "</hr><p><title><svg></button><!--c--></b><thead><template>\n</caption></input>y",
                "<head@0> <body@0> <p@1> <title@2> \"<svg></button><!--c--></b><thead><template>\n</caption></input>y\""
            );
        yield return () =>
            (
                "</br>a&b<a><math> <form></span><table><caption></form><ul></script>a&b",
                "<head@0> <body@0> <br@1> \"a&b\" <a@1> <math@2/math> \" \" <form@3/math> <table@2> <caption@3> <ul@4> \"a&b\""
            );
        yield return () =>
            (
                "<form></form><head></h1><br></math><template></em><thead></button>\n</form><marquee><colgroup>",
                "<head@0> <body@0> <form@1> <br@1> <template@1> <thead@2> \"\n\" <marquee@2> <colgroup@2>"
            );
        yield return () =>
            (
                "<b></optgroup></optgroup><form></svg></template></span></svg></form>",
                "<head@0> <body@0> <b@1> <form@2>"
            );
        yield return () =>
            (
                "<form><br><template><tbody><tfoot></math></div><script><font><i>&amp;",
                "<head@0> <body@0> <form@1> <br@2> <template@2> <tbody@3> <tfoot@3> <script@4> \"<font><i>&amp;\""
            );
        yield return () =>
            (
                "<form></nobr></option></caption></div></form><div><input type=hidden><style><input></marquee><thead><em></nobr>",
                "<head@0> <body@0> <form@1> <div@1> <input@2[type=hidden]> <style@2> \"<input></marquee><thead><em></nobr>\""
            );
        yield return () =>
            (
                "</colgroup><input type=text><em><tbody><form> ",
                "<head@0> <body@0> <input@1[type=text]> <em@1> <form@2> \" \""
            );
        yield return () =>
            ("y<input type=hidden><li><tr><input>", "<head@0> <body@0> \"y\" <input@1[type=hidden]> <li@1> <input@2>");
        yield return () =>
            (
                "\n<br></tr></object><math></table></a><hr></tfoot><br></div>",
                "<head@0> <body@0> <br@1> <math@1/math> <hr@1> <br@1>"
            );
        yield return () =>
            (
                "<col><table></template><li>&amp;<caption><head><style><textarea></th><th></script>",
                "<head@0> <body@0> <li@1> \"&\" <table@1> <caption@2> <style@3> \"<textarea></th><th></script>\""
            );
        yield return () =>
            (
                "<script></img><p><a><img></select><input></svg><select><input type=hidden><select>x",
                "<head@0> <script@1> \"</img><p><a><img></select><input></svg><select><input type=hidden><select>x\" <body@0>"
            );
        yield return () =>
            (
                "<style><div><td></li></h1></span><img></a><b>",
                "<head@0> <style@1> \"<div><td></li></h1></span><img></a><b>\" <body@0>"
            );
        yield return () =>
            (
                "<a><thead><img><tbody><form><div><marquee><input type=hidden><br><i>x<html>",
                "<head@0> <body@0> <a@1> <img@2> <form@2> <div@3> <marquee@4> <input@5[type=hidden]> <br@5> <i@5> \"x\""
            );
        yield return () =>
            (
                "</applet><select><ul>a&b<span></thead></b>a&b  <tbody></tfoot></b></li>",
                "<head@0> <body@0> <select@1> <ul@2> \"a&b\" <span@3> \"a&b  \""
            );
        yield return () =>
            ("a&b</td></nobr><input type=text></span>", "<head@0> <body@0> \"a&b\" <input@1[type=text]>");
        yield return () => ("<th><tr><div>", "<head@0> <body@0> <div@1>");
        yield return () =>
            (
                "<b></head><a></br>y<input type=text></br>",
                "<head@0> <body@0> <b@1> <a@2> <br@3> \"y\" <input@3[type=text]> <br@3>"
            );
        yield return () => ("</i></hr><br>", "<head@0> <body@0> <br@1>");
        yield return () => ("<form></thead>&amp;<tfoot>", "<head@0> <body@0> <form@1> \"&\"");
        yield return () =>
            (
                "<select><table><svg></form><select><p><colgroup></form></textarea><input></applet>",
                "<head@0> <body@0> <select@1> <svg@2/svg> <select@3/svg> <p@2> <input@2> <table@2> <colgroup@3>"
            );
        yield return () =>
            (
                "</caption>\n<script><svg></select><tbody>&amp;</table><table><body></em><em><!--c--><textarea>",
                "<head@0> <script@1> \"<svg></select><tbody>&amp;</table><table><body></em><em><!--c--><textarea>\" <body@0>"
            );
        yield return () =>
            ("<textarea><tbody><form><textarea>", "<head@0> <body@0> <textarea@1> \"<tbody><form><textarea>\"");
        yield return () => ("<th><hr><body>", "<head@0> <body@0> <hr@1>");
        yield return () => ("</form></i><li></optgroup><li></em></form>", "<head@0> <body@0> <li@1> <li@1>");
        yield return () =>
            (
                "</math><thead>&amp;<th><tbody></form></marquee><applet><colgroup><b></title>",
                "<head@0> <body@0> \"&\" <applet@1> <b@2>"
            );
        yield return () =>
            ("<p><em><tbody></hr><font></option><i>x", "<head@0> <body@0> <p@1> <em@2> <font@3> <i@4> \"x\"");
        yield return () =>
            ("</title><tr><marquee></head></form><li><style>", "<head@0> <body@0> <marquee@1> <li@2> <style@3>");
        yield return () =>
            (
                "<a>a&ba&b<!--c--></img> <body><hr><div></nobr><optgroup><i>y</colgroup>",
                "<head@0> <body@0> <a@1> \"a&ba&b\" <!--c--> \" \" <hr@2> <div@2> <optgroup@3> <i@4> \"y\""
            );
        yield return () =>
            (
                "a&b<br><html><nobr><marquee><div>  <li><thead></thead><textarea></math><optgroup>",
                "<head@0> <body@0> \"a&b\" <br@1> <nobr@1> <marquee@2> <div@3> \"  \" <li@4> <textarea@5> \"</math><optgroup>\""
            );
        yield return () =>
            (
                "<math>y</hr>\n</option><select><table><li><math>y<hr><select><table>",
                "<head@0> <body@0> <math@1/math> \"y\n\" <select@2/math> <li@1> <math@2/math> \"y\" <hr@2> <select@2> <table@1> <table@1>"
            );
        yield return () =>
            (
                "</svg><img><tbody><form><colgroup></p><option>x",
                "<head@0> <body@0> <img@1> <form@1> <p@2> <option@2> \"x\""
            );
        yield return () =>
            (
                "</script></h1></p></select></caption><span><img><h1></html><form></col>\n ",
                "<head@0> <body@0> <span@1> <img@2> <h1@2> <form@3> \"\n \""
            );
        yield return () => ("<option>&amp;</colgroup><a><caption>", "<head@0> <body@0> <option@1> \"&\" <a@2>");
        yield return () =>
            (
                "a&b<textarea><tfoot>x</em></applet><nobr></table></applet></i>",
                "<head@0> <body@0> \"a&b\" <textarea@1> \"<tfoot>x</em></applet><nobr></table></applet></i>\""
            );
        yield return () =>
            ("<tr></col><b><tfoot></hr><thead><nobr><table>", "<head@0> <body@0> <b@1> <nobr@2> <table@3>");
        yield return () => ("a&b<applet><applet></select>", "<head@0> <body@0> \"a&b\" <applet@1> <applet@2>");
        yield return () =>
            (
                "</html><textarea><input type=hidden>\n<title></nobr><div><textarea>",
                "<head@0> <body@0> <textarea@1> \"<input type=hidden>\n<title></nobr><div><textarea>\""
            );
        yield return () => ("<p><span><body></colgroup><nobr><td>", "<head@0> <body@0> <p@1> <span@2> <nobr@3>");
        yield return () =>
            (
                "<button></td><col><ul>x<ul><caption></span><input type=hidden></ul>",
                "<head@0> <body@0> <button@1> <ul@2> \"x\" <ul@3> <input@4[type=hidden]>"
            );
        yield return () =>
            (
                "<caption><script><input type=text><h1><li>x",
                "<head@0> <body@0> <script@1> \"<input type=text><h1><li>x\""
            );
        yield return () =>
            (
                "</table></style><p><tr></applet><em><textarea></form><td><head><form>",
                "<head@0> <body@0> <p@1> <em@2> <textarea@3> \"</form><td><head><form>\""
            );
        yield return () =>
            ("<h1><p><form><form></div>a&b<table></nobr>", "<head@0> <body@0> <h1@1> <p@2> <form@2> \"a&b\" <table@3>");
        yield return () => ("<form><font><object> ", "<head@0> <body@0> <form@1> <font@2> <object@3> \" \"");
        yield return () => ("</tr></thead></title></html><colgroup>", "<head@0> <body@0>");
        yield return () =>
            (
                "<font><body>\n</form><b><thead> </th></tr><form>",
                "<head@0> <body@0> <font@1> \"\n\" <b@2> \" \" <form@3>"
            );
        yield return () =>
            (
                "</div>y</script><colgroup><div><input><span>y<script>",
                "<head@0> <body@0> \"y\" <div@1> <input@2> <span@2> \"y\" <script@3>"
            );
        yield return () =>
            ("<head><img><button><col><marquee>y", "<head@0> <body@0> <img@1> <button@1> <marquee@2> \"y\"");
        yield return () =>
            (
                "a&b<form><ul><colgroup><i><title></colgroup><tfoot>",
                "<head@0> <body@0> \"a&b\" <form@1> <ul@2> <i@3> <title@4> \"</colgroup><tfoot>\""
            );
        yield return () =>
            (
                "<html><svg><option></caption><!--c--><input type=hidden>",
                "<head@0> <body@0> <svg@1/svg> <option@2/svg> <!--c--> <input@3/svg[type=hidden]>"
            );
        yield return () =>
            (
                "</button><form><ul><input type=hidden></hr>\n",
                "<head@0> <body@0> <form@1> <ul@2> <input@3[type=hidden]> \"\n\""
            );
        yield return () =>
            (
                "<td><h1><img></b></html></tr></select><applet></form><img><p>&amp;</form></td>",
                "<head@0> <body@0> <h1@1> <img@2> <applet@2> <img@3> <p@3> \"&\""
            );
        yield return () => ("<input><tr><marquee></object></em>  ", "<head@0> <body@0> <input@1> <marquee@1> \"  \"");
        yield return () =>
            (
                "<svg><hr><tfoot><optgroup><th>&amp;<b><title></optgroup>",
                "<head@0> <body@0> <svg@1/svg> <hr@1> <optgroup@1> \"&\" <b@2> <title@3> \"</optgroup>\""
            );
        yield return () =>
            (
                "<b><br></b><optgroup><h1><thead></nobr></div> <marquee><textarea>  </applet>",
                "<head@0> <body@0> <b@1> <br@2> <optgroup@1> <h1@2> \" \" <marquee@3> <textarea@4> \"  </applet>\""
            );
        yield return () =>
            ("</col></table></object></object></html><th><em><colgroup></col>", "<head@0> <body@0> <em@1>");
        yield return () => ("</i><hr></input><span>", "<head@0> <body@0> <hr@1> <span@1>");
        yield return () =>
            (
                "x<div><input type=hidden><input type=text>",
                "<head@0> <body@0> \"x\" <div@1> <input@2[type=hidden]> <input@2[type=text]>"
            );
        yield return () =>
            (
                "<button><!--c-->  y<hr><!--c--></html><h1><input>",
                "<head@0> <body@0> <button@1> <!--c--> \"  y\" <hr@2> <!--c--> <h1@2> <input@3>"
            );
        yield return () =>
            (
                "<input type=text></form></br><script></font></input></html><b><select><input type=hidden><td>",
                "<head@0> <body@0> <input@1[type=text]> <br@1> <script@1> \"</font></input></html><b><select><input type=hidden><td>\""
            );
        yield return () =>
            ("ya&b</form><b>y<textarea><head>x", "<head@0> <body@0> \"ya&b\" <b@1> \"y\" <textarea@2> \"<head>x\"");
        yield return () =>
            (
                "<textarea><img><tfoot>\n</b><nobr><img><hr>y</textarea>",
                "<head@0> <body@0> <textarea@1> \"<img><tfoot>\n</b><nobr><img><hr>y\""
            );
        yield return () =>
            (
                "</head><tbody><form><form><th><col><img> <button><title><select></form>",
                "<head@0> <body@0> <form@1> <img@2> \" \" <button@2> <title@3> \"<select></form>\""
            );
        yield return () =>
            (
                "<em><div><em></applet><form><input type=hidden>  <head><textarea>y<div>",
                "<head@0> <body@0> <em@1> <div@2> <em@3> <form@4> <input@5[type=hidden]> \"  \" <textarea@5> \"y<div>\""
            );
        yield return () =>
            ("<nobr></th><style><form> <div>\n", "<head@0> <body@0> <nobr@1> <style@2> \"<form> <div>\n\"");
        yield return () =>
            (
                "<!--c--></colgroup></nobr></hr></a><!--c--></svg><caption><input></div><template>",
                "<head@0> <body@0> <input@1> <template@1>"
            );
        yield return () =>
            ("<textarea><input type=text><br>", "<head@0> <body@0> <textarea@1> \"<input type=text><br>\"");
        yield return () => ("</body><td></textarea><applet></font><tr><colgroup>", "<head@0> <body@0> <applet@1>");
        yield return () =>
            (
                "<nobr><table><input></svg>a&b<tfoot></svg></optgroup>",
                "<head@0> <body@0> <nobr@1> <input@2> \"a&b\" <table@2> <tfoot@3>"
            );
        yield return () =>
            ("<input type=hidden><!--c--></br>", "<head@0> <body@0> <input@1[type=hidden]> <!--c--> <br@1>");
        yield return () =>
            (
                "</textarea><title><br><body></applet>y<script></textarea><colgroup></svg>",
                "<head@0> <title@1> \"<br><body></applet>y<script></textarea><colgroup></svg>\" <body@0>"
            );
        yield return () =>
            (
                "  a&b<!--c-->\n<p><head><input type=text></tfoot><svg></colgroup><tr>",
                "<head@0> <body@0> \"a&b\" <!--c--> \"\n\" <p@1> <input@2[type=text]> <svg@2/svg> <tr@3/svg>"
            );
        yield return () => ("<body></font><p></head><a>", "<head@0> <body@0> <p@1> <a@2>");
        yield return () =>
            (
                "<colgroup><ul></template></a></nobr><html><nobr><thead><input><div>",
                "<head@0> <body@0> <ul@1> <nobr@2> <input@3> <div@3>"
            );
        yield return () =>
            (
                "<th><br></i><h1></button><a><template></math><form>\n<title><h1><span><html>",
                "<head@0> <body@0> <br@1> <h1@1> <a@2> <template@3> <form@4> \"\n\" <title@5> \"<h1><span><html>\""
            );
        yield return () =>
            ("</style><script></font></tr><tbody><svg>", "<head@0> <script@1> \"</font></tr><tbody><svg>\" <body@0>");
        yield return () =>
            (
                "</li><span><tr><svg></div></applet></br><span></template></thead>x<input>",
                "<head@0> <body@0> <span@1> <svg@2/svg> <br@2> <span@2> \"x\" <input@3>"
            );
        yield return () =>
            (
                "</form></select>\ny <b><tbody></script><input type=text></a></marquee><col>",
                "<head@0> <body@0> \"y \" <b@1> <input@2[type=text]>"
            );
        yield return () =>
            (
                "<html><table></caption><html></form>a&by<option></em><hr><thead><img></select></div>",
                "<head@0> <body@0> \"a&by\" <option@1> <hr@2> <img@1> <table@1> <thead@2>"
            );
        yield return () => ("<i></i><span></li></form>", "<head@0> <body@0> <i@1> <span@1>");
        yield return () =>
            ("a&b<math><caption>&amp;<hr>", "<head@0> <body@0> \"a&b\" <math@1/math> <caption@2/math> \"&\" <hr@1>");
        yield return () =>
            (
                "</math>  <option></optgroup></applet></style><ul><select>\n",
                "<head@0> <body@0> <option@1> <ul@2> <select@3> \"\n\""
            );
        yield return () =>
            (
                "</a><input><a></script><object><div></caption></form><tfoot></div><!--c-->",
                "<head@0> <body@0> <input@1> <a@1> <object@2> <div@3> <!--c-->"
            );
        yield return () =>
            (
                "<div></object><input type=text></input><svg><input type=text></marquee><tbody>a&b</form>",
                "<head@0> <body@0> <div@1> <input@2[type=text]> <svg@2/svg> <input@3/svg[type=text]> <tbody@4/svg> \"a&b\""
            );
        yield return () =>
            (
                "<font></form>a&b<br><title></tfoot></colgroup><input type=hidden>",
                "<head@0> <body@0> <font@1> \"a&b\" <br@2> <title@2> \"</tfoot></colgroup><input type=hidden>\""
            );
        yield return () => ("<math><ul><body><i>", "<head@0> <body@0> <math@1/math> <ul@1> <i@2>");
        yield return () =>
            ("</template><nobr></math></img></td></b><math><a>", "<head@0> <body@0> <nobr@1> <math@2/math> <a@3/math>");
        yield return () =>
            (
                "<head><marquee><font><form></button></span><thead>y<col><select><td><tfoot>",
                "<head@0> <body@0> <marquee@1> <font@2> <form@3> \"y\" <select@4>"
            );
        yield return () => ("<tfoot>yx</input></td></td></h1>", "<head@0> <body@0> \"yx\"");
        yield return () =>
            ("&amp;<table></html><caption><tfoot></tfoot>", "<head@0> <body@0> \"&\" <table@1> <caption@2> <tfoot@2>");
        yield return () => ("</nobr><thead><colgroup>", "<head@0> <body@0>");
        yield return () =>
            (
                "</select></marquee></template></marquee></li>xy<marquee><font><input type=text><hr></script><i>",
                "<head@0> <body@0> \"xy\" <marquee@1> <font@2> <input@3[type=text]> <hr@3> <i@3>"
            );
        yield return () =>
            (
                "</caption><table></textarea>x<nobr><br><font></script>  x<caption>",
                "<head@0> <body@0> \"x\" <nobr@1> <br@2> <font@2> \"  x\" <table@1> <caption@2>"
            );
        yield return () => ("</ul><hr></form>", "<head@0> <body@0> <hr@1>");
        yield return () =>
            (
                "<applet><a><form></div><input type=text><col></thead></table><textarea><form></body><object></ul>",
                "<head@0> <body@0> <applet@1> <a@2> <form@3> <input@4[type=text]> <textarea@4> \"<form></body><object></ul>\""
            );
        yield return () =>
            (
                "<body></ul><button></em><table><colgroup><!--c--></br><ul><head>y<font><head></caption>",
                "<head@0> <body@0> <button@1> <br@2> <ul@2> \"y\" <font@3> <table@2> <colgroup@3> <!--c-->"
            );
        yield return () => ("</input></tfoot></form><title></option>", "<head@0> <title@1> \"</option>\" <body@0>");
        yield return () =>
            (
                "<ul><i><!--c--><math><input type=text><tfoot></input><li><br><html><marquee><math>",
                "<head@0> <body@0> <ul@1> <i@2> <!--c--> <math@3/math> <input@4/math[type=text]> <tfoot@5/math> <li@3> <br@4> <marquee@4> <math@5/math>"
            );
        yield return () => ("</form><object></button></option>", "<head@0> <body@0> <object@1>");
        yield return () =>
            ("</applet><html><svg>y<object></option>", "<head@0> <body@0> <svg@1/svg> \"y\" <object@2/svg>");
        yield return () =>
            ("</template><col><option></nobr></head><nobr></p>", "<head@0> <body@0> <option@1> <nobr@2> <p@3>");
        yield return () =>
            (
                "<em></em><em></select></math><col><i></math></div></br><i>",
                "<head@0> <body@0> <em@1> <em@1> <i@2> <br@3> <i@3>"
            );
        yield return () =>
            (
                "<div></td></svg><span></math></style><font><div><em>",
                "<head@0> <body@0> <div@1> <span@2> <font@3> <div@4> <em@5>"
            );
        yield return () =>
            (
                "<input type=hidden><template><li></form><object></colgroup><select><span><div></option></hr></p></title>",
                "<head@0> <body@0> <input@1[type=hidden]> <template@1> <li@2> <object@3> <select@4> <span@5> <div@6> <p@7>"
            );
        yield return () =>
            (
                "</form></object>&amp;</tfoot></font></form></col><b><select><svg>",
                "<head@0> <body@0> \"&\" <b@1> <select@2> <svg@3/svg>"
            );
        yield return () =>
            (
                "<head>x<table><colgroup><li><svg></html><input type=hidden></font>y</li></font></optgroup>",
                "<head@0> <body@0> \"x\" <li@1> <svg@2/svg> <input@3/svg[type=hidden]> \"y\" <table@1> <colgroup@2>"
            );
        yield return () =>
            (
                "<form><input type=text><svg></div></font></form><input type=text></i><button><script><title><div><nobr>",
                "<head@0> <body@0> <form@1> <input@2[type=text]> <svg@2/svg> <input@3/svg[type=text]> <button@4/svg> <script@5/svg> <title@6/svg> <div@7> <nobr@8>"
            );
        yield return () =>
            (
                "<th>  <option> <style><applet><input>",
                "<head@0> <body@0> \"  \" <option@1> \" \" <style@2> \"<applet><input>\""
            );
        yield return () => ("<style><title><td>", "<head@0> <style@1> \"<title><td>\" <body@0>");
        yield return () =>
            (
                "<table><style></div></input></h1><ul></div>x</hr></optgroup><nobr><col></template>",
                "<head@0> <body@0> <table@1> <style@2> \"</div></input></h1><ul></div>x</hr></optgroup><nobr><col></template>\""
            );
        yield return () => ("</script><template></form><title>", "<head@0> <template@1> <title@2> <body@0>");
        yield return () => ("<math>\n ", "<head@0> <body@0> <math@1/math> \"\n \"");
        yield return () =>
            (
                "</svg></thead><form><col><a></option><em><form>y<tfoot><applet><applet></tfoot>",
                "<head@0> <body@0> <form@1> <a@2> <em@3> \"y\" <applet@4> <applet@5>"
            );
        yield return () =>
            (
                "</svg></div><body></html>\n</br><col></colgroup></svg><applet>",
                "<head@0> <body@0> \"\n\" <br@1> <applet@1>"
            );
        yield return () =>
            (
                "<caption><a></style></marquee><b></td><img></form><marquee><em>&amp;<div>",
                "<head@0> <body@0> <a@1> <b@2> <img@3> <marquee@3> <em@4> \"&\" <div@5>"
            );
        yield return () =>
            (
                "<nobr><td><input type=hidden></select></nobr>a&b<style></div></p><i>",
                "<head@0> <body@0> <nobr@1> <input@2[type=hidden]> \"a&b\" <style@1> \"</div></p><i>\""
            );
        yield return () =>
            (
                "<input type=text><div>&amp;<div><p><html>",
                "<head@0> <body@0> <input@1[type=text]> <div@1> \"&\" <div@2> <p@3>"
            );
        yield return () =>
            (
                "<br><applet><hr><li><em>\n<style><p><i></form><nobr><applet>",
                "<head@0> <body@0> <br@1> <applet@1> <hr@2> <li@2> <em@3> \"\n\" <style@4> \"<p><i></form><nobr><applet>\""
            );
        yield return () =>
            ("<em>y<thead><p><select><caption> <tfoot>", "<head@0> <body@0> <em@1> \"y\" <p@2> <select@3> \" \"");
        yield return () =>
            (
                "<caption><a><form><svg></applet></object><math><head><script>y<style> <tbody>",
                "<head@0> <body@0> <a@1> <form@2> <svg@3/svg> <math@4/svg> <script@3> \"y<style> <tbody>\""
            );
        yield return () => ("</select></ul><!--c-->", "<head@0> <body@0>");
        yield return () =>
            (
                "\n<caption></body><script><template>y<b></colgroup><nobr></template>",
                "<head@0> <body@0> <script@1> \"<template>y<b></colgroup><nobr></template>\""
            );
        yield return () =>
            ("<font></em><tfoot>  </table> </svg><applet>", "<head@0> <body@0> <font@1> \"   \" <applet@2>");
        yield return () => ("</html><img></li></form>", "<head@0> <body@0> <img@1>");
        yield return () =>
            (
                "<tbody></object></math></thead></object><nobr><textarea><input type=text><button>",
                "<head@0> <body@0> <nobr@1> <textarea@2> \"<input type=text><button>\""
            );
        yield return () =>
            (
                "<template>\n</div>&amp;<button>\n<p><li>",
                "<head@0> <template@1> \"\n&\" <button@2> \"\n\" <p@3> <li@3> <body@0>"
            );
        yield return () =>
            (
                "<nobr><thead></nobr></nobr><table>a&b</th><col></html><input type=text><h1><font><form>",
                "<head@0> <body@0> <nobr@1> \"a&b\" <input@1[type=text]> <h1@1> <font@2> <form@3> <table@1> <colgroup@2> <col@3>"
            );
        yield return () =>
            (
                "<input>a&b </object><button><button></div></b>",
                "<head@0> <body@0> <input@1> \"a&b \" <button@1> <button@1>"
            );
        yield return () =>
            (
                "<ul><span></tbody><template>&amp;<option>",
                "<head@0> <body@0> <ul@1> <span@2> <template@3> \"&\" <option@4>"
            );
        yield return () =>
            (
                "<i><caption><input type=hidden><button><table><template><input type=text><font></ul></marquee></form></form>",
                "<head@0> <body@0> <i@1> <input@2[type=hidden]> <button@2> <table@3> <template@4> <input@5[type=text]> <font@5>"
            );
        yield return () =>
            (
                "<style><td><span><ul><colgroup><thead><html>&amp;</br><input><style>",
                "<head@0> <style@1> \"<td><span><ul><colgroup><thead><html>&amp;</br><input><style>\" <body@0>"
            );
        yield return () =>
            ("<nobr><font><html></option><optgroup><caption>", "<head@0> <body@0> <nobr@1> <font@2> <optgroup@3>");
        yield return () =>
            (
                "</div><b><head></title><object><thead><script></span>",
                "<head@0> <body@0> <b@1> <object@2> <script@3> \"</span>\""
            );
        yield return () => ("\n</head></form><head>&amp;", "<head@0> <body@0> \"&\"");
        yield return () =>
            (
                "y</thead><optgroup><button>\n<caption></a></i><template></div>",
                "<head@0> <body@0> \"y\" <optgroup@1> <button@2> \"\n\" <template@3>"
            );
        yield return () =>
            ("</tfoot><!--c--><html><math></html><font><img>", "<head@0> <body@0> <math@1/math> <font@2/math> <img@1>");
        yield return () =>
            (
                "<optgroup></form><input type=hidden></style><font><tbody><thead><textarea><input type=hidden><textarea><br><form>",
                "<head@0> <body@0> <optgroup@1> <input@2[type=hidden]> <font@2> <textarea@3> \"<input type=hidden><textarea><br><form>\""
            );
        yield return () =>
            (
                "<i></nobr><table></html><input type=hidden></tfoot><!--c--><caption><input>a&b",
                "<head@0> <body@0> <i@1> <table@2> <input@3[type=hidden]> <!--c--> <caption@3> <input@4> \"a&b\""
            );
        yield return () => ("  a&bx  ", "<head@0> <body@0> \"a&bx  \"");
        yield return () =>
            (
                "<img></table>&amp;</math>&amp;<math><marquee><form>  </td><colgroup><svg>",
                "<head@0> <body@0> <img@1> \"&&\" <math@1/math> <marquee@2/math> <form@3/math> \"  \" <colgroup@4/math> <svg@5/math>"
            );
        yield return () => ("<em></math><td>", "<head@0> <body@0> <em@1>");
        yield return () =>
            (
                "<font><input type=hidden><template></svg></input><applet></textarea><head></body></tbody></form>",
                "<head@0> <body@0> <font@1> <input@2[type=hidden]> <template@2> <applet@3>"
            );
        yield return () =>
            (
                "<textarea></script></thead><a>a&b <form></col><li><marquee></select>",
                "<head@0> <body@0> <textarea@1> \"</script></thead><a>a&b <form></col><li><marquee></select>\""
            );
        yield return () =>
            (
                "<body><button></h1></head><col><hr><tfoot><thead></title><td><nobr>",
                "<head@0> <body@0> <button@1> <hr@2> <nobr@2>"
            );
        yield return () => ("<select><applet></textarea>", "<head@0> <body@0> <select@1> <applet@2>");
        yield return () =>
            (
                "<caption> </form><svg><form><object><object><input type=hidden><input type=text>\n",
                "<head@0> <body@0> \" \" <svg@1/svg> <form@2/svg> <object@3/svg> <object@4/svg> <input@5/svg[type=hidden]> <input@6/svg[type=text]> \"\n\""
            );
        yield return () =>
            (
                "<form></title><template>&amp;</th><button><input type=hidden>",
                "<head@0> <body@0> <form@1> <template@2> \"&\" <button@3> <input@4[type=hidden]>"
            );
        yield return () =>
            ("</tbody><a><form></template> </html><option>", "<head@0> <body@0> <a@1> <form@2> \" \" <option@3>");
        yield return () =>
            ("<svg></form></li>&amp;</tbody><tbody>", "<head@0> <body@0> <svg@1/svg> \"&\" <tbody@2/svg>");
        yield return () =>
            (
                "</applet></nobr>x<title><object></option></br><hr></hr></math>",
                "<head@0> <body@0> \"x\" <title@1> \"<object></option></br><hr></hr></math>\""
            );
        yield return () =>
            (
                "</ul><object><applet><tfoot><tbody><template>&amp;</template>",
                "<head@0> <body@0> <object@1> <applet@2> <template@3> \"&\""
            );
        yield return () => ("<img><caption><thead>  <a></title>", "<head@0> <body@0> <img@1> \"  \" <a@1>");
        yield return () =>
            ("</option><a>x<colgroup> </p></li></h1><h1><i>", "<head@0> <body@0> <a@1> \"x \" <p@2> <h1@2> <i@3>");
        yield return () => ("<form>&amp;y<em><tbody><hr></tfoot>", "<head@0> <body@0> <form@1> \"&y\" <em@2> <hr@3>");
        yield return () => ("<input><div></form></script>", "<head@0> <body@0> <input@1> <div@1>");
        yield return () =>
            ("<ul> <option></nobr></b><math></object>", "<head@0> <body@0> <ul@1> \" \" <option@2> <math@3/math>");
        yield return () =>
            (
                "<div></optgroup>&amp;<!--c--><span></h1><template><input type=text>",
                "<head@0> <body@0> <div@1> \"&\" <!--c--> <span@2> <template@3> <input@4[type=text]>"
            );
        yield return () =>
            ("</thead><textarea><hr><ul></select>", "<head@0> <body@0> <textarea@1> \"<hr><ul></select>\"");
        yield return () =>
            (
                "</font></head>\n</title><em><select><b></marquee><input type=hidden><span></button><span></option><form>",
                "<head@0> \"\n\" <body@0> <em@1> <select@2> <b@3> <b@2> <input@3[type=hidden]> <span@3> <span@4> <form@5>"
            );
        yield return () => ("</b><math>x", "<head@0> <body@0> <math@1/math> \"x\"");
        yield return () =>
            (
                "<td><applet></tfoot><caption><i><h1></em></li><input type=hidden>  <form><button></li>",
                "<head@0> <body@0> <applet@1> <i@2> <h1@3> <input@4[type=hidden]> \"  \" <form@4> <button@5>"
            );
        yield return () =>
            (
                "<form><input type=text><nobr></optgroup><nobr></p><input type=text></hr><body></marquee></button><math><table><!--c-->",
                "<head@0> <body@0> <form@1> <input@2[type=text]> <nobr@2> <nobr@2> <p@3> <input@3[type=text]> <math@3/math> <table@3> <!--c-->"
            );
        yield return () =>
            (
                "<img><form><nobr><style></h1><form><i><div></span><thead>  </b>&amp;&amp;",
                "<head@0> <body@0> <img@1> <form@1> <nobr@2> <style@3> \"</h1><form><i><div></span><thead>  </b>&amp;&amp;\""
            );
        yield return () => ("<thead><object><i> y<hr></form>", "<head@0> <body@0> <object@1> <i@2> \" y\" <hr@3>");
        yield return () =>
            ("<col>y<li></form><font><h1><h1><html></ul>", "<head@0> <body@0> \"y\" <li@1> <font@2> <h1@3> <h1@3>");
        yield return () => ("<tr>x&amp;x<object></nobr><script>", "<head@0> <body@0> \"x&x\" <object@1> <script@2>");
        yield return () => ("<math><i></tbody><br></tfoot>", "<head@0> <body@0> <math@1/math> <i@1> <br@2>");
        yield return () => ("</th>&amp;</template><input><td><tbody>", "<head@0> <body@0> \"&\" <input@1>");
        yield return () => ("a&b  x", "<head@0> <body@0> \"a&b  x\"");
    }

    /// <summary>Inputs without the document type declaration that the other cases get, so the early insertion modes and quirks mode are exercised.</summary>
    public static IEnumerable<Func<(string Html, string Expected)>> Raw()
    {
        yield return () =>
            (
                "<iframe><col><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"></li></base><title><iframe><br><img>",
                "<head@0> <body@0> <iframe@1> \"<col><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"></li></base><title><iframe><br><img>\""
            );
        yield return () =>
            (
                "<link><![CDATA[q]]><template lang=en></svg></input><br>",
                "<head@0> <link@1> <!--[CDATA[q]]--> <template@1[lang=en]> <br@2> <body@0>"
            );
        yield return () =>
            (
                "\n&amp;</noscript><p></script>y z<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">",
                "<head@0> <body@0> \"&\" <p@1> \"y z\""
            );
        yield return () =>
            (
                "<!DOCTYPE html><!-- c --><base lang=en><meta></li><![CDATA[q]]>",
                "<head@0> <base@1[lang=en]> <meta@1> <!--[CDATA[q]]--> <body@0>"
            );
        yield return () =>
            (
                "</object><noscript>&amp;<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><tbody><b>",
                "<head@0> <noscript@1> <body@0> \"&\" <b@1>"
            );
        yield return () => ("</> <colgroup></noscript><!DOCTYPE html><!DOCTYPE html><li>", "<head@0> <body@0> <li@1>");
        yield return () =>
            (
                "<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><span><!-- c -->",
                "<head@0> <body@0> <span@1> <!-- c -->"
            );
        yield return () =>
            (
                "<!-- c --><h1><span></colgroup><iframe><!DOCTYPE foo>",
                "<head@0> <body@0> <h1@1> <span@2> <iframe@3> \"<!DOCTYPE foo>\""
            );
        yield return () =>
            (
                "<svg><template lang=en><![CDATA[q]]>\n<![CDATA[q]]><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><select></title>",
                "<head@0> <body@0> <svg@1/svg> <template@2/svg[lang=en]> \"q\nq\" <select@3/svg>"
            );
        yield return () =>
            (
                "<textarea lang=en></form><script lang=en>",
                "<head@0> <body@0> <textarea@1[lang=en]> \"</form><script lang=en>\""
            );
        yield return () => ("</style> </caption><br>", "<head@0> <body@0> <br@1>");
        yield return () =>
            (
                "<option><!DOCTYPE html><head><a lang=en><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><option></math><!DOCTYPE html>",
                "<head@0> <body@0> <option@1> <a@2[lang=en]> <option@3>"
            );
        yield return () =>
            (
                "\n<body><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"> <input><svg><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\">",
                "<head@0> <body@0> \" \" <input@1> <svg@1/svg>"
            );
        yield return () => ("<!x><input></><noscript><b>", "<head@0> <body@0> <input@1> <noscript@1> <b@2>");
        yield return () => ("<!DOCTYPE html>", "<head@0> <body@0>");
        yield return () =>
            (
                "<!DOCTYPE html></meta></head></template></ul><span><col lang=en></link></caption>",
                "<head@0> <body@0> <span@1>"
            );
        yield return () => ("<!DOCTYPE foo></td>\n<!DOCTYPE>x<form>\n", "<head@0> <body@0> \"x\" <form@1> \"\n\"");
        yield return () =>
            (
                "</colgroup><meta><!DOCTYPE foo></base><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">",
                "<head@0> <meta@1> <body@0>"
            );
        yield return () =>
            (
                " y z<tbody><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><svg><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"></math></link><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\">",
                "<head@0> <body@0> \"y z\" <svg@1/svg>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"></form><!-- c --><div><form><!DOCTYPE foo><col>",
                "<head@0> <body@0> <div@1> <form@2>"
            );
        yield return () =>
            (
                "<select><!DOCTYPE><!DOCTYPE foo><colgroup></noscript>\n<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\">\n&amp;",
                "<head@0> <body@0> <select@1> \"\n\n&\""
            );
        yield return () =>
            (
                "</object><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><td>",
                "<head@0> <body@0>"
            );
        yield return () =>
            (
                " &amp;</html><!x></option><option><caption><script><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">",
                "<head@0> <body@0> \"&\" <option@1> <script@2> \"<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">\""
            );
        yield return () =>
            (
                "<p lang=en><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><br><colgroup lang=en></select><li>",
                "<head@0> <body@0> <p@1[lang=en]> <br@2> <li@1>"
            );
        yield return () =>
            (
                "<form><col></nobr><style><nobr><!x><![CDATA[q]]><button lang=en></ul><!DOCTYPE foo>",
                "<head@0> <body@0> <form@1> <style@2> \"<nobr><!x><![CDATA[q]]><button lang=en></ul><!DOCTYPE foo>\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"></iframe><h1 lang=en>",
                "<head@0> <body@0> <h1@1[lang=en]>"
            );
        yield return () =>
            (
                "<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><li><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><!DOCTYPE><title lang=en><![CDATA[q]]><nobr><caption><ul>",
                "<head@0> <body@0> <li@1> <title@2[lang=en]> \"<![CDATA[q]]><nobr><caption><ul>\""
            );
        yield return () =>
            (
                "<!DOCTYPE html><meta lang=en><template><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><title>",
                "<head@0> <meta@1[lang=en]> <template@1> <title@2> <body@0>"
            );
        yield return () =>
            (
                "<li><math><form></td><!DOCTYPE html SYSTEM \"about:legacy-compat\"><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><colgroup><script><form>",
                "<head@0> <body@0> <li@1> <math@2/math> <form@3/math> <colgroup@4/math> <script@5/math> <form@6/math>"
            );
        yield return () =>
            (
                "<span><textarea><!x><colgroup></li><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><!x>",
                "<head@0> <body@0> <span@1> <textarea@2> \"<!x><colgroup></li><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><!x>\""
            );
        yield return () =>
            ("<script lang=en><!x><!DOCTYPE html>", "<head@0> <script@1[lang=en]> \"<!x><!DOCTYPE html>\" <body@0>");
        yield return () => ("<style>", "<head@0> <style@1> <body@0>");
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><img>",
                "<head@0> <body@0> <img@1>"
            );
        yield return () =>
            ("<option><![CDATA[q]]><!-- c -->y z", "<head@0> <body@0> <option@1> <!--[CDATA[q]]--> <!-- c --> \"y z\"");
        yield return () => ("<span></col></meta><noscript>", "<head@0> <body@0> <span@1> <noscript@2>");
        yield return () =>
            (
                "</textarea></style><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"></ul>\n<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><div><p></template>",
                "<head@0> <body@0> <div@1> <p@2>"
            );
        yield return () =>
            (
                "</><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\">",
                "<head@0> <body@0>"
            );
        yield return () =>
            (
                "<tbody>&amp;x y z</button><option></html><!DOCTYPE html SYSTEM \"about:legacy-compat\">",
                "<head@0> <body@0> \"&x y z\" <option@1>"
            );
        yield return () =>
            (
                "<base>\n<object><template><body><!DOCTYPE foo><body lang=en>",
                "<head@0> <base@1> \"\n\" <body@0> <object@1> <template@2>"
            );
        yield return () =>
            (
                "<tr><base><select><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"></><base lang=en><nobr>y z</math>",
                "<head@0> <body@0> <base@1> <select@1> <base@2[lang=en]> <nobr@2> \"y z\""
            );
        yield return () => ("<link><select><!DOCTYPE foo>", "<head@0> <link@1> <body@0> <select@1>");
        yield return () =>
            ("y zx\n<script lang=en></svg>", "<head@0> <body@0> \"y zx\n\" <script@1[lang=en]> \"</svg>\"");
        yield return () =>
            (
                "<nobr><!DOCTYPE html><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><li>\n</meta>",
                "<head@0> <body@0> <nobr@1> <li@2> \"\n\""
            );
        yield return () => ("<input></svg>&amp;", "<head@0> <body@0> <input@1> \"&\"");
        yield return () =>
            ("<!x><!DOCTYPE html><select></col></link> </tr></textarea> ", "<head@0> <body@0> <select@1> \"  \"");
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><!DOCTYPE html SYSTEM \"about:legacy-compat\"><input>",
                "<head@0> <body@0> <input@1>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><img><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><!DOCTYPE html SYSTEM \"about:legacy-compat\"><a><!DOCTYPE>",
                "<head@0> <body@0> <img@1> <a@1>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><table lang=en><!DOCTYPE>",
                "<head@0> <body@0> <table@1[lang=en]>"
            );
        yield return () =>
            ("</div><!-- c -->y z<ul><b><!-- c -->", "<head@0> <body@0> \"y z\" <ul@1> <b@2> <!-- c -->");
        yield return () =>
            (
                "<ul><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">x<button><script>",
                "<head@0> <body@0> <ul@1> \"x\" <button@2> <script@3>"
            );
        yield return () =>
            (
                "<tr></option><h1 lang=en>&amp;&amp;<br><noscript><a>",
                "<head@0> <body@0> <h1@1[lang=en]> \"&&\" <br@2> <noscript@2> <a@3>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><tbody><span> </div><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\">",
                "<head@0> <body@0> <span@1> \" \""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><table><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">y z<select lang=en><img>",
                "<head@0> <body@0> \"y z\" <select@1[lang=en]> <img@2> <table@1>"
            );
        yield return () =>
            (
                "<script><b><h1></h1><!DOCTYPE foo><!-- c -->",
                "<head@0> <script@1> \"<b><h1></h1><!DOCTYPE foo><!-- c -->\" <body@0>"
            );
        yield return () =>
            (
                "<style></nobr></h1>y z<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><link><form>",
                "<head@0> <style@1> \"</nobr></h1>y z<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><link><form>\" <body@0>"
            );
        yield return () =>
            (
                "<input><object><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">\n<!DOCTYPE html SYSTEM \"about:legacy-compat\"><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><textarea>",
                "<head@0> <body@0> <input@1> <object@1> \"\n\" <textarea@2>"
            );
        yield return () =>
            (
                "<select></noscript><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><base><!DOCTYPE html>",
                "<head@0> <body@0> <select@1> <base@2>"
            );
        yield return () => ("<form></b>", "<head@0> <body@0> <form@1>");
        yield return () =>
            (
                "<head><![CDATA[q]]><tr><svg><!DOCTYPE html SYSTEM \"about:legacy-compat\">",
                "<head@0> <!--[CDATA[q]]--> <body@0> <svg@1/svg>"
            );
        yield return () =>
            (
                "y z<noscript><table><iframe><!x><table lang=en>",
                "<head@0> <body@0> \"y z\" <noscript@1> <iframe@2> \"<!x><table lang=en>\" <table@2>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"></html></br><img>",
                "<head@0> <body@0> <br@1> <img@1>"
            );
        yield return () => ("<base><span>", "<head@0> <base@1> <body@0> <span@1>");
        yield return () =>
            (
                "y z</span><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><!-- c --><![CDATA[q]]>",
                "<head@0> <body@0> \"y z\" <!-- c --> <!--[CDATA[q]]-->"
            );
        yield return () => ("</tr></><nobr><caption><ul>", "<head@0> <body@0> <nobr@1> <ul@2>");
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><span> ",
                "<head@0> <body@0> <span@1> \" \""
            );
        yield return () =>
            (
                "</><li><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><form><td><html lang=en></template><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">",
                "<head@0> <body@0> <li@1> <form@2>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><head><p><col><li><!DOCTYPE foo>y z",
                "<head@0> <body@0> <p@1> <li@1> \"y z\""
            );
        yield return () => ("x<input>", "<head@0> <body@0> \"x\" <input@1>");
        yield return () =>
            (
                "<b><li lang=en><![CDATA[q]]><textarea><input>",
                "<head@0> <body@0> <b@1> <li@2[lang=en]> <!--[CDATA[q]]--> <textarea@3> \"<input>\""
            );
        yield return () => ("<html>&amp;", "<head@0> <body@0> \"&\"");
        yield return () =>
            (
                "</br></caption><noscript><template lang=en>y z</div>",
                "<head@0> <body@0> <br@1> <noscript@1> <template@2[lang=en]> \"y z\""
            );
        yield return () => ("<!DOCTYPE foo><title><colgroup>\n", "<head@0> <title@1> \"<colgroup>\n\" <body@0>");
        yield return () =>
            (
                "<colgroup></base><![CDATA[q]]><![CDATA[q]]><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">",
                "<head@0> <body@0> <!--[CDATA[q]]--> <!--[CDATA[q]]-->"
            );
        yield return () => ("</br><body>", "<head@0> <body@0> <br@1>");
        yield return () =>
            (
                "<!x><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!DOCTYPE foo>",
                "<head@0> <body@0>"
            );
        yield return () => ("<h1><button><link>", "<head@0> <body@0> <h1@1> <button@2> <link@3>");
        yield return () =>
            (
                "<iframe><button><!-- c --></></title><select></head><!DOCTYPE>",
                "<head@0> <body@0> <iframe@1> \"<button><!-- c --></></title><select></head><!DOCTYPE>\""
            );
        yield return () => ("", "<head@0> <body@0>");
        yield return () =>
            (
                "x<template><title><input></button><style>",
                "<head@0> <body@0> \"x\" <template@1> <title@2> \"<input></button><style>\""
            );
        yield return () => ("</>y z<ul></a><html><svg><!x>", "<head@0> <body@0> \"y z\" <ul@1> <svg@2/svg> <!--x-->");
        yield return () => ("\n<meta><head><a><a><math>", "<head@0> <meta@1> <body@0> <a@1> <a@1> <math@2/math>");
        yield return () =>
            (
                "<!DOCTYPE html SYSTEM \"about:legacy-compat\"><span><!DOCTYPE foo><!x><caption><noscript><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><colgroup lang=en><!DOCTYPE html>",
                "<head@0> <body@0> <span@1> <!--x--> <noscript@2>"
            );
        yield return () =>
            (
                "<b>\n<body><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"></tbody><b>",
                "<head@0> <body@0> <b@1> \"\n\" <b@2>"
            );
        yield return () =>
            (
                "<!DOCTYPE html SYSTEM \"about:legacy-compat\">&amp;</link></button><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">",
                "<head@0> <body@0> \"&\""
            );
        yield return () =>
            (
                "</></><style><colgroup><span><!-- c -->y z",
                "<head@0> <style@1> \"<colgroup><span><!-- c -->y z\" <body@0>"
            );
        yield return () =>
            ("<h1>\n<html></template><img><form>x</math>", "<head@0> <body@0> <h1@1> \"\n\" <img@2> <form@2> \"x\"");
        yield return () => ("<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><p></>", "<head@0> <body@0> <p@1>");
        yield return () =>
            ("<!DOCTYPE foo><tr></template></meta><math><link>", "<head@0> <body@0> <math@1/math> <link@2/math>");
        yield return () =>
            (
                "<![CDATA[q]]><form><noscript><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!x>\n<option>",
                "<head@0> <body@0> <form@1> <noscript@2> <!--x--> \"\n\" <option@3>"
            );
        yield return () => ("</noscript></ul><b>\ny z", "<head@0> <body@0> <b@1> \"\ny z\"");
        yield return () =>
            (
                "</script><!DOCTYPE><!DOCTYPE html><meta><script></noscript><textarea>",
                "<head@0> <meta@1> <script@1> \"</noscript><textarea>\" <body@0>"
            );
        yield return () =>
            (
                "<title><![CDATA[q]]><p><p>y z<!DOCTYPE html SYSTEM \"about:legacy-compat\"><tbody lang=en><div></caption>",
                "<head@0> <title@1> \"<![CDATA[q]]><p><p>y z<!DOCTYPE html SYSTEM \"about:legacy-compat\"><tbody lang=en><div></caption>\" <body@0>"
            );
        yield return () => ("<nobr><!DOCTYPE html SYSTEM \"about:legacy-compat\">", "<head@0> <body@0> <nobr@1>");
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"></nobr>",
                "<head@0> <body@0>"
            );
        yield return () =>
            (
                " <!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"></colgroup><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><textarea><script>",
                "<head@0> <body@0> <textarea@1> \"<script>\""
            );
        yield return () => ("<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><ul></head>", "<head@0> <body@0> <ul@1>");
        yield return () => ("<object><!DOCTYPE foo>", "<head@0> <body@0> <object@1>");
        yield return () =>
            (
                "<!-- c --></span><!DOCTYPE html SYSTEM \"about:legacy-compat\"><button></b><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\">",
                "<head@0> <body@0> <button@1>"
            );
        yield return () =>
            (
                "</caption> x<textarea><td></option><!DOCTYPE html>\n<img>",
                "<head@0> <body@0> \"x\" <textarea@1> \"<td></option><!DOCTYPE html>\n<img>\""
            );
        yield return () =>
            (
                "<math><script>&amp;</p><!-- c --><form></h1>\n<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">",
                "<head@0> <body@0> <math@1/math> <script@2/math> \"&\" <p@1> <!-- c --> <form@1> \"\n\""
            );
        yield return () => ("</tr><!-- c --></></p><select>", "<head@0> <body@0> <select@1>");
        yield return () =>
            (
                "<noscript lang=en></colgroup><noscript><!DOCTYPE>\n</select>",
                "<head@0> <noscript@1[lang=en]> \"\n\" <body@0>"
            );
        yield return () =>
            (
                "<input><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"></tr></style>",
                "<head@0> <body@0> <input@1>"
            );
        yield return () =>
            (
                "<table><!DOCTYPE><!-- c --><!DOCTYPE foo><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"></>x</ul><!DOCTYPE html SYSTEM \"about:legacy-compat\">",
                "<head@0> <body@0> \"x\" <table@1> <!-- c -->"
            );
        yield return () =>
            (
                "</ul></template><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><![CDATA[q]]>",
                "<head@0> <body@0>"
            );
        yield return () =>
            (
                "<!DOCTYPE html><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"></><!DOCTYPE> <table><!DOCTYPE html>",
                "<head@0> <body@0> <table@1>"
            );
        yield return () =>
            (
                " &amp;<button></br><!-- c -->\n<!-- c -->",
                "<head@0> <body@0> \"&\" <button@1> <br@2> <!-- c --> \"\n\" <!-- c -->"
            );
        yield return () => ("<!DOCTYPE html SYSTEM \"about:legacy-compat\"></head>", "<head@0> <body@0>");
        yield return () =>
            (
                "</a><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><math><title>",
                "<head@0> <body@0> <math@1/math> <title@2/math>"
            );
        yield return () => ("x<!DOCTYPE>", "<head@0> <body@0> \"x\"");
        yield return () =>
            (
                "<b><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"></head><noscript>",
                "<head@0> <body@0> <b@1> <noscript@2>"
            );
        yield return () =>
            (
                "<![CDATA[q]]><template></style><ul lang=en></><!-- c --><!DOCTYPE html SYSTEM \"about:legacy-compat\"><link><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">",
                "<head@0> <template@1> <ul@2[lang=en]> <!-- c --> <link@3> <body@0>"
            );
        yield return () => ("<html><td>", "<head@0> <body@0>");
        yield return () =>
            (
                "<!DOCTYPE foo></meta></img>\n<b>&amp;</><template lang=en><!-- c --><ul>",
                "<head@0> <body@0> <b@1> \"&\" <template@2[lang=en]> <!-- c --> <ul@3>"
            );
        yield return () =>
            (
                "<caption></li><tr><caption><td><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><meta></html>",
                "<head@0> <body@0> <meta@1>"
            );
        yield return () =>
            (
                "<p></option><p>&amp;<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!DOCTYPE><tr><!DOCTYPE foo>",
                "<head@0> <body@0> <p@1> <p@1> \"&\""
            );
        yield return () => ("\n</ul></h1><!DOCTYPE html SYSTEM \"about:legacy-compat\">", "<head@0> <body@0>");
        yield return () =>
            ("</><!DOCTYPE foo><nobr>\nx<script><b>", "<head@0> <body@0> <nobr@1> \"\nx\" <script@2> \"<b>\"");
        yield return () =>
            ("<form><button><!x><!-- c -->\n", "<head@0> <body@0> <form@1> <button@2> <!--x--> <!-- c --> \"\n\"");
        yield return () => ("<![CDATA[q]]><object>", "<head@0> <body@0> <object@1>");
        yield return () =>
            (
                "</span><title><caption><!DOCTYPE foo><body>",
                "<head@0> <title@1> \"<caption><!DOCTYPE foo><body>\" <body@0>"
            );
        yield return () => ("</object></svg><!DOCTYPE></></a>", "<head@0> <body@0>");
        yield return () =>
            (
                "</svg> <!DOCTYPE html SYSTEM \"about:legacy-compat\"><iframe></img><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!DOCTYPE html></meta>",
                "<head@0> <body@0> <iframe@1> \"</img><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!DOCTYPE html></meta>\""
            );
        yield return () =>
            (
                "<ul><iframe></head></meta><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"> ",
                "<head@0> <body@0> <ul@1> <iframe@2> \"</head></meta><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"> \""
            );
        yield return () =>
            (
                "<!-- c --></option><!DOCTYPE html SYSTEM \"about:legacy-compat\"></svg><object><object>",
                "<head@0> <body@0> <object@1> <object@2>"
            );
        yield return () =>
            (
                "<!DOCTYPE html></a><!DOCTYPE html><meta><base><b><button>",
                "<head@0> <meta@1> <base@1> <body@0> <b@1> <button@2>"
            );
        yield return () =>
            ("</noscript><iframe><nobr></template>", "<head@0> <body@0> <iframe@1> \"<nobr></template>\"");
        yield return () =>
            (
                "<body><a><tr>&amp;<button></button><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"></>",
                "<head@0> <body@0> <a@1> \"&\" <button@2>"
            );
        yield return () => ("</tbody><!DOCTYPE>y z<svg></><tr>", "<head@0> <body@0> \"y z\" <svg@1/svg> <tr@2/svg>");
        yield return () =>
            (
                "</tr></form></span><math><!x><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><p><![CDATA[q]]></p><td>",
                "<head@0> <body@0> <math@1/math> <!--x--> <p@1> <!--[CDATA[q]]-->"
            );
        yield return () => ("<input><!-- c -->x<body>", "<head@0> <body@0> <input@1> <!-- c --> \"x\"");
        yield return () =>
            (
                "<button><style></template><meta></colgroup><select><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><form lang=en><!DOCTYPE html SYSTEM \"about:legacy-compat\">",
                "<head@0> <body@0> <button@1> <style@2> \"</template><meta></colgroup><select><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><form lang=en><!DOCTYPE html SYSTEM \"about:legacy-compat\">\""
            );
        yield return () => ("y z<td>", "<head@0> <body@0> \"y z\"");
        yield return () =>
            ("<!DOCTYPE html SYSTEM \"about:legacy-compat\">&amp;<h1>", "<head@0> <body@0> \"&\" <h1@1>");
        yield return () =>
            (
                "<style></>\n<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><object></body></textarea><table><!x>",
                "<head@0> <style@1> \"</>\n<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><object></body></textarea><table><!x>\" <body@0>"
            );
        yield return () =>
            (
                "<colgroup></noscript></template><colgroup></form><col><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><input lang=en>",
                "<head@0> <body@0> <input@1[lang=en]>"
            );
        yield return () =>
            (
                "</meta><select> <p lang=en><!DOCTYPE foo><style lang=en></iframe>",
                "<head@0> <body@0> <select@1> \" \" <p@2[lang=en]> <style@3[lang=en]> \"</iframe>\""
            );
        yield return () =>
            (
                "<!x><math lang=en><style><div>y z<tr></b><tr><object>",
                "<head@0> <body@0> <math@1/math[lang=en]> <style@2/math> <div@1> \"y z\" <object@2>"
            );
        yield return () =>
            (
                "</head><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><base><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\">",
                "<head@0> <base@1> <body@0>"
            );
        yield return () => ("<td><meta></colgroup></iframe><nobr><!x>", "<head@0> <body@0> <meta@1> <nobr@1> <!--x-->");
        yield return () => ("</math></tbody> ", "<head@0> <body@0>");
        yield return () =>
            ("<ul></base><!x><!DOCTYPE html SYSTEM \"about:legacy-compat\">", "<head@0> <body@0> <ul@1> <!--x-->");
        yield return () =>
            (
                "<textarea lang=en><!DOCTYPE html><!DOCTYPE html><![CDATA[q]]><!-- c -->",
                "<head@0> <body@0> <textarea@1[lang=en]> \"<!DOCTYPE html><!DOCTYPE html><![CDATA[q]]><!-- c -->\""
            );
        yield return () =>
            (
                "<!DOCTYPE foo></noscript><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">\n<span>&amp;",
                "<head@0> <body@0> <span@1> \"&\""
            );
        yield return () =>
            (
                "<caption><div><svg></head><!-- c --></p><tr><link>",
                "<head@0> <body@0> <div@1> <svg@2/svg> <!-- c --> <p@2> <link@2>"
            );
        yield return () =>
            (
                "&amp;<input lang=en><style>x</svg></colgroup>",
                "<head@0> <body@0> \"&\" <input@1[lang=en]> <style@1> \"x</svg></colgroup>\""
            );
        yield return () =>
            ("xx</p>x<textarea lang=en>x", "<head@0> <body@0> \"xx\" <p@1> \"x\" <textarea@1[lang=en]> \"x\"");
        yield return () => ("<head></colgroup>\n", "<head@0> \"\n\" <body@0>");
        yield return () =>
            (
                "\n<a><noscript><!DOCTYPE html SYSTEM \"about:legacy-compat\">&amp;<![CDATA[q]]><template></ul><select>",
                "<head@0> <body@0> <a@1> <noscript@2> \"&\" <!--[CDATA[q]]--> <template@3> <select@4>"
            );
        yield return () => ("<link><!DOCTYPE html SYSTEM \"about:legacy-compat\">", "<head@0> <link@1> <body@0>");
        yield return () => ("</ul>&amp;<![CDATA[q]]> ", "<head@0> <body@0> \"&\" <!--[CDATA[q]]--> \" \"");
        yield return () =>
            ("<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">xy z", "<head@0> <body@0> \"xy z\"");
        yield return () =>
            ("</ul></></p>y z<form></math><div lang=en>", "<head@0> <body@0> \"y z\" <form@1> <div@2[lang=en]>");
        yield return () => ("<b><!DOCTYPE foo>\n", "<head@0> <body@0> <b@1> \"\n\"");
        yield return () => ("<template>x\n", "<head@0> <template@1> \"x\n\" <body@0>");
        yield return () => ("<object><object>", "<head@0> <body@0> <object@1> <object@2>");
        yield return () => ("<!-- c --><span>", "<head@0> <body@0> <span@1>");
        yield return () => ("\n</link>", "<head@0> <body@0>");
        yield return () =>
            (
                "</img><head></nobr><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!DOCTYPE html SYSTEM \"about:legacy-compat\">\n",
                "<head@0> \"\n\" <body@0>"
            );
        yield return () =>
            (
                "</li><tbody>&amp;</b><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">",
                "<head@0> <body@0> \"&\""
            );
        yield return () =>
            (
                "\n<style><!DOCTYPE><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">",
                "<head@0> <style@1> \"<!DOCTYPE><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">\" <body@0>"
            );
        yield return () => ("<!DOCTYPE><form lang=en><link>", "<head@0> <body@0> <form@1[lang=en]> <link@2>");
        yield return () =>
            (
                "<ul><caption><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">",
                "<head@0> <body@0> <ul@1>"
            );
        yield return () => ("<input lang=en><base>", "<head@0> <body@0> <input@1[lang=en]> <base@1>");
        yield return () => ("</div><svg></option>", "<head@0> <body@0> <svg@1/svg>");
        yield return () =>
            (
                "<svg lang=en></ul><form><math><caption><b>",
                "<head@0> <body@0> <svg@1/svg[lang=en]> <form@2/svg> <math@3/svg> <caption@4/svg> <b@1>"
            );
        yield return () =>
            (
                "  <span lang=en>x</div><col><math><!x>",
                "<head@0> <body@0> <span@1[lang=en]> \"x\" <math@2/math> <!--x-->"
            );
        yield return () => ("<iframe>", "<head@0> <body@0> <iframe@1>");
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><!x>\n</p><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"></input></link><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"></h1>",
                "<head@0> <body@0>"
            );
        yield return () => ("<!x><li><iframe><div><form>", "<head@0> <body@0> <li@1> <iframe@2> \"<div><form>\"");
        yield return () => ("<!DOCTYPE foo>y z", "<head@0> <body@0> \"y z\"");
        yield return () =>
            (
                "<head><svg><img lang=en><title lang=en><!x><body><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"></object>",
                "<head@0> <body@0> <svg@1/svg> <img@1[lang=en]> <title@1[lang=en]> \"<!x><body><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"></object>\""
            );
        yield return () =>
            (
                "<math><textarea><option><tr lang=en>y z<noscript><!-- c -->",
                "<head@0> <body@0> <math@1/math> <textarea@2/math> <option@3/math> <tr@4/math[lang=en]> \"y z\" <noscript@5/math> <!-- c -->"
            );
        yield return () =>
            (
                "<textarea></style></><!DOCTYPE><!DOCTYPE><form lang=en>",
                "<head@0> <body@0> <textarea@1> \"</style></><!DOCTYPE><!DOCTYPE><form lang=en>\""
            );
        yield return () =>
            (
                "<!DOCTYPE foo><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><textarea>",
                "<head@0> <body@0> <textarea@1>"
            );
        yield return () =>
            (
                "<object><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><table><!DOCTYPE><div></head>",
                "<head@0> <body@0> <object@1> <div@2> <table@2>"
            );
        yield return () =>
            (
                "</style><li lang=en><!DOCTYPE html SYSTEM \"about:legacy-compat\"></button><b><!-- c --><!x>",
                "<head@0> <body@0> <li@1[lang=en]> <b@2> <!-- c --> <!--x-->"
            );
        yield return () => ("<meta><form><br></html>", "<head@0> <meta@1> <body@0> <form@1> <br@2>");
        yield return () =>
            (
                "<b lang=en><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><h1 lang=en>",
                "<head@0> <body@0> <b@1[lang=en]> <h1@2[lang=en]>"
            );
        yield return () => ("<col lang=en>", "<head@0> <body@0>");
        yield return () =>
            ("</iframe></iframe><!DOCTYPE><caption><form>x<nobr>", "<head@0> <body@0> <form@1> \"x\" <nobr@2>");
        yield return () =>
            (
                "<div>&amp;<br><img lang=en></img><link>",
                "<head@0> <body@0> <div@1> \"&\" <br@2> <img@2[lang=en]> <link@2>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><img></svg>&amp;",
                "<head@0> <body@0> <img@1> \"&\""
            );
        yield return () => ("<body>&amp;<!DOCTYPE html SYSTEM \"about:legacy-compat\">", "<head@0> <body@0> \"&\"");
        yield return () =>
            (
                " <script></>x<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!DOCTYPE html SYSTEM \"about:legacy-compat\">",
                "<head@0> <script@1> \"</>x<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!DOCTYPE html SYSTEM \"about:legacy-compat\">\" <body@0>"
            );
        yield return () => ("</>x</>", "<head@0> <body@0> \"x\"");
        yield return () =>
            (
                "</br><style><svg lang=en><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><select></input>",
                "<head@0> <body@0> <br@1> <style@1> \"<svg lang=en><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><select></input>\""
            );
        yield return () => ("<tbody lang=en>\n</svg><link><caption>", "<head@0> <body@0> \"\n\" <link@1>");
        yield return () => ("<head> <caption lang=en>", "<head@0> \" \" <body@0>");
        yield return () =>
            ("</><iframe></caption><math><script>", "<head@0> <body@0> <iframe@1> \"</caption><math><script>\"");
        yield return () => ("<![CDATA[q]]>", "<head@0> <body@0>");
        yield return () =>
            (
                "<iframe><a><option lang=en><template><title><iframe>y z</template><tr>",
                "<head@0> <body@0> <iframe@1> \"<a><option lang=en><template><title><iframe>y z</template><tr>\""
            );
        yield return () => (" <!DOCTYPE>", "<head@0> <body@0>");
        yield return () =>
            (
                "</textarea><option lang=en></meta><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><h1 lang=en>",
                "<head@0> <body@0> <option@1[lang=en]> <h1@2[lang=en]>"
            );
        yield return () => ("<a><!DOCTYPE foo>", "<head@0> <body@0> <a@1>");
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\">x<nobr><h1 lang=en></><select><!DOCTYPE>",
                "<head@0> <body@0> \"x\" <nobr@1> <h1@2[lang=en]> <select@3>"
            );
        yield return () => ("x</tr><!DOCTYPE html><h1></head></li><caption>", "<head@0> <body@0> \"x\" <h1@1>");
        yield return () =>
            (
                "<!DOCTYPE foo><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><caption>y z</></form>",
                "<head@0> <body@0> \"y z\""
            );
        yield return () =>
            ("<head><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><br></h1><col>", "<head@0> <body@0> <br@1>");
        yield return () =>
            (
                "<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><div><td>x<ul lang=en></textarea><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\">",
                "<head@0> <body@0> <div@1> \"x\" <ul@2[lang=en]>"
            );
        yield return () =>
            (
                "<colgroup></button></textarea></nobr><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><![CDATA[q]]><base lang=en>",
                "<head@0> <body@0> <!--[CDATA[q]]--> <base@1[lang=en]>"
            );
        yield return () =>
            (
                "</><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><!DOCTYPE><div><iframe><![CDATA[q]]></button>",
                "<head@0> <body@0> <div@1> <iframe@2> \"<![CDATA[q]]></button>\""
            );
        yield return () => ("\n<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">\n\n", "<head@0> <body@0>");
        yield return () =>
            (
                "<img><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"></nobr></><noscript></colgroup></a>",
                "<head@0> <body@0> <img@1> <noscript@1>"
            );
        yield return () => ("<![CDATA[q]]></style></form></>", "<head@0> <body@0>");
        yield return () =>
            (
                "<nobr> <svg><base>x<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"></nobr><h1><button><head>",
                "<head@0> <body@0> <nobr@1> \" \" <svg@2/svg> <base@3/svg> \"x\" <h1@1> <button@2>"
            );
        yield return () => ("</iframe></caption></><![CDATA[q]]><script>", "<head@0> <script@1> <body@0>");
        yield return () =>
            (
                "<script><noscript>&amp;<!DOCTYPE html></h1></colgroup><a><script><!DOCTYPE>",
                "<head@0> <script@1> \"<noscript>&amp;<!DOCTYPE html></h1></colgroup><a><script><!DOCTYPE>\" <body@0>"
            );
        yield return () =>
            (
                "<select lang=en><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">",
                "<head@0> <body@0> <select@1[lang=en]>"
            );
        yield return () =>
            (
                "</meta><li><!-- c --> y z<span><noscript><!x>",
                "<head@0> <body@0> <li@1> <!-- c --> \" y z\" <span@2> <noscript@3> <!--x-->"
            );
        yield return () =>
            (
                "<tr></svg><!x><html><title><select>y z<img><![CDATA[q]]>\n",
                "<head@0> <body@0> <!--x--> <title@1> \"<select>y z<img><![CDATA[q]]>\n\""
            );
        yield return () => ("<!DOCTYPE html> ", "<head@0> <body@0>");
        yield return () => ("x<head lang=en>", "<head@0> <body@0> \"x\"");
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><input></li><caption>\n",
                "<head@0> <body@0> <input@1> \"\n\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">x</col>\ny zy z</iframe><!DOCTYPE html SYSTEM \"about:legacy-compat\">",
                "<head@0> <body@0> \"x\ny zy z\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><iframe><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">y z<link>x</caption>",
                "<head@0> <body@0> <iframe@1> \"<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">y z<link>x</caption>\""
            );
        yield return () =>
            ("&amp;</meta>\n<b><nobr><script>y z", "<head@0> <body@0> \"&\n\" <b@1> <nobr@2> <script@3> \"y z\"");
        yield return () =>
            (
                "</a></head>&amp;<base>\n<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><select>&amp;",
                "<head@0> <body@0> \"&\" <base@1> \"\n\" <select@1> \"&\""
            );
        yield return () =>
            ("<button></object><li><svg></>y z</h1>", "<head@0> <body@0> <button@1> <li@2> <svg@3/svg> \"y z\"");
        yield return () => ("<noscript></nobr></iframe><h1>", "<head@0> <noscript@1> <body@0> <h1@1>");
        yield return () =>
            (
                "\n<!DOCTYPE foo><!DOCTYPE html SYSTEM \"about:legacy-compat\"><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">",
                "<head@0> <body@0>"
            );
        yield return () =>
            (
                "<tr><iframe><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">y z ",
                "<head@0> <body@0> <iframe@1> \"<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">y z \""
            );
        yield return () => ("x<option>", "<head@0> <body@0> \"x\" <option@1>");
        yield return () => ("<!DOCTYPE html><b></body><link lang=en><tr>", "<head@0> <body@0> <b@1> <link@2[lang=en]>");
        yield return () => ("</colgroup><html>", "<head@0> <body@0>");
        yield return () => ("<template><b lang=en>", "<head@0> <template@1> <b@2[lang=en]> <body@0>");
        yield return () => ("</li><!-- c --><li><style>", "<head@0> <body@0> <li@1> <style@2>");
        yield return () =>
            (
                "<a></style><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><colgroup><td>x",
                "<head@0> <body@0> <a@1> \"x\""
            );
        yield return () => ("</p><input><![CDATA[q]]>", "<head@0> <body@0> <input@1> <!--[CDATA[q]]-->");
        yield return () =>
            (
                "</link></math></table><br lang=en><img><select><!DOCTYPE html SYSTEM \"about:legacy-compat\">",
                "<head@0> <body@0> <br@1[lang=en]> <img@1> <select@1>"
            );
        yield return () =>
            (
                "<!DOCTYPE html>x<table><select><tbody><br><!DOCTYPE html SYSTEM \"about:legacy-compat\">",
                "<head@0> <body@0> \"x\" <select@1> <br@1> <table@1> <tbody@2>"
            );
        yield return () =>
            (
                "<math>y z&amp;<!DOCTYPE html><!DOCTYPE><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\">",
                "<head@0> <body@0> <math@1/math> \"y z&\""
            );
        yield return () =>
            ("</div></select><body></math><template></caption>x", "<head@0> <body@0> <template@1> \"x\"");
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><!DOCTYPE foo></noscript><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\">x<template>",
                "<head@0> <body@0> \"x\" <template@1>"
            );
        yield return () =>
            (
                "<form><![CDATA[q]]><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><script></ul></caption><!DOCTYPE><table>",
                "<head@0> <body@0> <form@1> <!--[CDATA[q]]--> <script@2> \"</ul></caption><!DOCTYPE><table>\""
            );
        yield return () => ("<base></> ", "<head@0> <base@1> \" \" <body@0>");
        yield return () => ("<a><body>", "<head@0> <body@0> <a@1>");
        yield return () => ("<colgroup><script>", "<head@0> <body@0> <script@1>");
        yield return () =>
            (
                "<table><svg><template lang=en></><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><noscript>y z<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\">",
                "<head@0> <body@0> <svg@1/svg> <template@2/svg[lang=en]> <noscript@3/svg> \"y z\" <table@1>"
            );
        yield return () =>
            (
                "<title><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><template><!-- c --><textarea><head>\n<!DOCTYPE foo></td>",
                "<head@0> <title@1> \"<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><template><!-- c --><textarea><head>\n<!DOCTYPE foo></td>\" <body@0>"
            );
        yield return () =>
            (
                "<h1><h1><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!DOCTYPE html SYSTEM \"about:legacy-compat\"></tr><option></meta></tbody></math>",
                "<head@0> <body@0> <h1@1> <h1@1> <option@2>"
            );
        yield return () =>
            (
                "<meta><div></table></nobr><tbody><![CDATA[q]]><br>",
                "<head@0> <meta@1> <body@0> <div@1> <!--[CDATA[q]]--> <br@2>"
            );
        yield return () =>
            (
                "<input></form><![CDATA[q]]><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">y z</textarea><form><colgroup><img>",
                "<head@0> <body@0> <input@1> <!--[CDATA[q]]--> \"y z\" <form@1> <img@2>"
            );
        yield return () =>
            (
                "<script><!DOCTYPE html></option><option lang=en>",
                "<head@0> <script@1> \"<!DOCTYPE html></option><option lang=en>\" <body@0>"
            );
        yield return () =>
            (
                "</tbody><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><tbody>\n<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"></nobr></caption>",
                "<head@0> <body@0> \"\n\""
            );
        yield return () => ("<noscript lang=en></select><br><head>", "<head@0> <noscript@1[lang=en]> <body@0> <br@1>");
        yield return () => ("<button><!-- c --><object>", "<head@0> <body@0> <button@1> <!-- c --> <object@2>");
        yield return () => ("<img></span>", "<head@0> <body@0> <img@1>");
        yield return () =>
            (
                "<!DOCTYPE></select><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><style><!DOCTYPE html SYSTEM \"about:legacy-compat\"><![CDATA[q]]></body>",
                "<head@0> <style@1> \"<!DOCTYPE html SYSTEM \"about:legacy-compat\"><![CDATA[q]]></body>\" <body@0>"
            );
        yield return () => ("<math><ul><button></img>", "<head@0> <body@0> <math@1/math> <ul@1> <button@2>");
        yield return () => ("</link></meta><table><table>", "<head@0> <body@0> <table@1> <table@1>");
        yield return () =>
            (
                "<nobr><table lang=en><p></b><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><button>y z",
                "<head@0> <body@0> <nobr@1> <p@2> <button@3> \"y z\" <table@2[lang=en]>"
            );
        yield return () =>
            (
                "</td><link><![CDATA[q]]><img>&amp;</span><option>",
                "<head@0> <link@1> <!--[CDATA[q]]--> <body@0> <img@1> \"&\" <option@1>"
            );
        yield return () =>
            (
                "<caption><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><td>",
                "<head@0> <body@0>"
            );
        yield return () =>
            (
                "<!DOCTYPE foo><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">x</span><object></noscript><select>",
                "<head@0> <body@0> \"x\" <object@1> <select@2>"
            );
        yield return () =>
            ("x\n<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><p></svg>", "<head@0> <body@0> \"x\n\" <p@1>");
        yield return () => (" <!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><ul>", "<head@0> <body@0> <ul@1>");
        yield return () => ("<colgroup><title><meta></ul></>", "<head@0> <body@0> <title@1> \"<meta></ul></>\"");
        yield return () =>
            (
                "<textarea><nobr><table>y z<base><li><!DOCTYPE html><!DOCTYPE foo><style>",
                "<head@0> <body@0> <textarea@1> \"<nobr><table>y z<base><li><!DOCTYPE html><!DOCTYPE foo><style>\""
            );
        yield return () =>
            (
                "<![CDATA[q]]><!-- c --><!-- c --><b> \n<!DOCTYPE html SYSTEM \"about:legacy-compat\">",
                "<head@0> <body@0> <b@1> \" \n\""
            );
        yield return () =>
            (
                "<![CDATA[q]]><b></colgroup><!x></title></><svg><!DOCTYPE html SYSTEM \"about:legacy-compat\"><tbody>",
                "<head@0> <body@0> <b@1> <!--x--> <svg@2/svg> <tbody@3/svg>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><head><li><input><p><svg>&amp;y z<img lang=en>",
                "<head@0> <body@0> <li@1> <input@2> <p@2> <svg@3/svg> \"&y z\" <img@3[lang=en]>"
            );
        yield return () =>
            (
                "<li><caption><table lang=en></b>\n<div></p>",
                "<head@0> <body@0> <li@1> <div@2> <p@3> <table@2[lang=en]> \"\n\""
            );
        yield return () =>
            (
                "<!-- c --><!DOCTYPE html SYSTEM \"about:legacy-compat\"><tbody></template><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><b><style></div>",
                "<head@0> <body@0> <b@1> <style@2> \"</div>\""
            );
        yield return () =>
            (
                "<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><body lang=en></tr><button><td><![CDATA[q]]><br>",
                "<head@0> <body@0[lang=en]> <button@1> <!--[CDATA[q]]--> <br@2>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><p lang=en><!DOCTYPE foo>\n<!DOCTYPE html SYSTEM \"about:legacy-compat\"><textarea><meta><nobr><caption lang=en>",
                "<head@0> <body@0> <p@1[lang=en]> \"\n\" <textarea@2> \"<meta><nobr><caption lang=en>\""
            );
        yield return () => ("<img><ul>", "<head@0> <body@0> <img@1> <ul@1>");
        yield return () =>
            (
                "<!-- c --><!x><math lang=en> <!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"></></script>",
                "<head@0> <body@0> <math@1/math[lang=en]> \" \""
            );
        yield return () =>
            (
                "</li><td><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\">y z",
                "<head@0> <body@0> \"y z\""
            );
        yield return () =>
            (
                "<!x></meta></tr></><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">",
                "<head@0> <body@0>"
            );
        yield return () => ("<html><span>", "<head@0> <body@0> <span@1>");
        yield return () =>
            (
                "<title><h1><link lang=en><!x><br><!DOCTYPE></nobr><noscript>",
                "<head@0> <title@1> \"<h1><link lang=en><!x><br><!DOCTYPE></nobr><noscript>\" <body@0>"
            );
        yield return () => ("<col></link>", "<head@0> <body@0>");
        yield return () =>
            (
                "<template></svg></textarea><table><!x><a></select>",
                "<head@0> <template@1> <a@2> <table@2> <!--x--> <body@0>"
            );
        yield return () => ("<div><tr>", "<head@0> <body@0> <div@1>");
        yield return () =>
            ("<ul>x<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"></a>\n", "<head@0> <body@0> <ul@1> \"x\n\"");
        yield return () =>
            (
                "<div><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"></ul></col><!DOCTYPE foo><li></select><style>",
                "<head@0> <body@0> <div@1> <li@2> <style@3>"
            );
        yield return () =>
            (
                "<svg></body><form></script></input><col></style><!-- c --><nobr>",
                "<head@0> <body@0> <svg@1/svg> <form@2/svg> <col@3/svg> <!-- c --> <nobr@1>"
            );
        yield return () =>
            (
                "<!DOCTYPE html SYSTEM \"about:legacy-compat\">\n<textarea><object><meta><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><!DOCTYPE><iframe>",
                "<head@0> <body@0> <textarea@1> \"<object><meta><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><!DOCTYPE><iframe>\""
            );
        yield return () =>
            (
                "<html><![CDATA[q]]><img><head><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">",
                "<!--[CDATA[q]]--> <head@0> <body@0> <img@1>"
            );
        yield return () =>
            (
                "<![CDATA[q]]></html><!DOCTYPE> </head><form></input><noscript><tr>",
                "<head@0> <body@0> \" \" <form@1> <noscript@2>"
            );
        yield return () =>
            (
                "<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><textarea><iframe lang=en><script>",
                "<head@0> <body@0> <textarea@1> \"<iframe lang=en><script>\""
            );
        yield return () =>
            (
                "<!DOCTYPE html SYSTEM \"about:legacy-compat\"></base><p></template></caption>",
                "<head@0> <body@0> <p@1>"
            );
        yield return () => ("<base><ul><!DOCTYPE foo>", "<head@0> <base@1> <body@0> <ul@1>");
        yield return () =>
            (
                "<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><a></b>xx<span><span></div>",
                "<head@0> <body@0> <a@1> \"xx\" <span@2> <span@3>"
            );
        yield return () =>
            (
                "<colgroup>y z<link><script><a></ul>&amp;",
                "<head@0> <body@0> \"y z\" <link@1> <script@1> \"<a></ul>&amp;\""
            );
        yield return () =>
            ("<p><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><head>", "<head@0> <body@0> <p@1>");
        yield return () =>
            (
                "<base lang=en></template><col></button><![CDATA[q]]><td>",
                "<head@0> <base@1[lang=en]> <body@0> <!--[CDATA[q]]-->"
            );
        yield return () => ("</><nobr></tbody>x", "<head@0> <body@0> <nobr@1> \"x\"");
        yield return () => ("<!DOCTYPE foo><a><td>", "<head@0> <body@0> <a@1>");
        yield return () => ("<noscript><html>", "<head@0> <noscript@1> <body@0>");
        yield return () =>
            (
                "</noscript>&amp;<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><button><!DOCTYPE html SYSTEM \"about:legacy-compat\">",
                "<head@0> <body@0> \"&\" <button@1>"
            );
        yield return () =>
            (
                "</title></form><b></span></style><colgroup><span><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">",
                "<head@0> <body@0> <b@1> <span@2>"
            );
        yield return () =>
            (
                "<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><svg><form></col><!DOCTYPE html><form><h1></colgroup><img><table>",
                "<head@0> <body@0> <svg@1/svg> <form@2/svg> <form@3/svg> <h1@1> <img@2> <table@2>"
            );
        yield return () =>
            ("x&amp;<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">\n<colgroup>", "<head@0> <body@0> \"x&\n\"");
        yield return () =>
            (
                "<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><textarea><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"></>",
                "<head@0> <body@0> <textarea@1> \"<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"></>\""
            );
        yield return () =>
            (
                "</select></colgroup><img>&amp;</script> </colgroup><title>",
                "<head@0> <body@0> <img@1> \"& \" <title@1>"
            );
        yield return () => ("<!DOCTYPE><head>", "<head@0> <body@0>");
        yield return () =>
            ("&amp;y z</td><style><![CDATA[q]]>", "<head@0> <body@0> \"&y z\" <style@1> \"<![CDATA[q]]>\"");
        yield return () => ("<a></><meta lang=en><svg>", "<head@0> <body@0> <a@1> <meta@2[lang=en]> <svg@2/svg>");
        yield return () => ("<meta><h1>", "<head@0> <meta@1> <body@0> <h1@1>");
        yield return () => ("</base>", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE foo><img><math>", "<head@0> <body@0> <img@1> <math@1/math>");
        yield return () => ("<h1></meta>", "<head@0> <body@0> <h1@1>");
        yield return () => ("<colgroup>", "<head@0> <body@0>");
        yield return () => ("&amp;<!x><select><!DOCTYPE html>", "<head@0> <body@0> \"&\" <!--x--> <select@1>");
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><![CDATA[q]]></svg></tbody><html><h1></option>",
                "<head@0> <body@0> <h1@1>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"> </li></nobr><script><script><html>",
                "<head@0> <script@1> \"<script><html>\" <body@0>"
            );
        yield return () => ("<a><!x></br>", "<head@0> <body@0> <a@1> <!--x--> <br@2>");
        yield return () =>
            (
                "</colgroup><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><h1>",
                "<head@0> <body@0> <h1@1>"
            );
        yield return () => ("</><!x>", "<head@0> <body@0>");
        yield return () =>
            (
                "<form><b><![CDATA[q]]><tr>y z<div>&amp;<option lang=en><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">",
                "<head@0> <body@0> <form@1> <b@2> <!--[CDATA[q]]--> \"y z\" <div@3> \"&\" <option@4[lang=en]>"
            );
        yield return () => ("<!x>x<col>", "<head@0> <body@0> \"x\"");
        yield return () =>
            ("</script><ul lang=en><html><!DOCTYPE foo><meta>", "<head@0> <body@0> <ul@1[lang=en]> <meta@2>");
        yield return () =>
            (
                "<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"></button><meta><script><ul><base><script>",
                "<head@0> <meta@1> <script@1> \"<ul><base><script>\" <body@0>"
            );
        yield return () =>
            ("</><b></div> <b><![CDATA[q]]>\n", "<head@0> <body@0> <b@1> \" \" <b@2> <!--[CDATA[q]]--> \"\n\"");
        yield return () =>
            (
                "<style><script><html><meta></a><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">",
                "<head@0> <style@1> \"<script><html><meta></a><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">\" <body@0>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"> <base><!DOCTYPE foo></title>",
                "<head@0> <base@1> <body@0>"
            );
        yield return () => ("<meta><object>", "<head@0> <meta@1> <body@0> <object@1>");
        yield return () => ("<button lang=en></table>", "<head@0> <body@0> <button@1[lang=en]>");
        yield return () =>
            (
                "<iframe lang=en><span><object><body><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!-- c -->",
                "<head@0> <body@0> <iframe@1[lang=en]> \"<span><object><body><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!-- c -->\""
            );
        yield return () =>
            ("<!-- c --><![CDATA[q]]><!DOCTYPE html SYSTEM \"about:legacy-compat\">", "<head@0> <body@0>");
        yield return () => ("<col>", "<head@0> <body@0>");
        yield return () => ("</head><!-- c -->x</title></option>", "<head@0> <!-- c --> <body@0> \"x\"");
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"></script><style></base></math>",
                "<head@0> <style@1> \"</base></math>\" <body@0>"
            );
        yield return () =>
            (
                "</noscript>y z<base><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><select><body></table>x",
                "<head@0> <body@0> \"y z\" <base@1> <select@1> \"x\""
            );
        yield return () =>
            (
                "<span><col><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"></img><!DOCTYPE><b><!DOCTYPE foo>",
                "<head@0> <body@0> <span@1> <b@2>"
            );
        yield return () =>
            (
                "<tr><table>x<!-- c --></img><br><option>\n",
                "<head@0> <body@0> \"x\" <br@1> <option@1> \"\n\" <table@1> <!-- c -->"
            );
        yield return () => (" </object></head><!DOCTYPE html SYSTEM \"about:legacy-compat\">", "<head@0> <body@0>");
        yield return () =>
            (
                "<![CDATA[q]]></head><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!DOCTYPE html>\n</math></script><body></>",
                "<head@0> \"\n\" <body@0>"
            );
        yield return () =>
            (
                "<caption></body><div><base><!DOCTYPE foo><script><br><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><span>",
                "<head@0> <body@0> <div@1> <base@2> <script@2> \"<br><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><span>\""
            );
        yield return () =>
            (
                "\n<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><meta><body>",
                "<head@0> <meta@1> <body@0>"
            );
        yield return () =>
            (
                "x<td lang=en><nobr>y z<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">\n<![CDATA[q]]><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">",
                "<head@0> <body@0> \"x\" <nobr@1> \"y z\n\" <!--[CDATA[q]]-->"
            );
        yield return () =>
            (
                "<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><table lang=en><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"></tr><span><!DOCTYPE foo><base>",
                "<head@0> <body@0> <span@1> <base@2> <table@1[lang=en]>"
            );
        yield return () =>
            ("&amp;<caption><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">", "<head@0> <body@0> \"&\"");
        yield return () => ("<!x><!-- c --></>", "<head@0> <body@0>");
        yield return () => ("x<ul>", "<head@0> <body@0> \"x\" <ul@1>");
        yield return () =>
            (
                "<form></meta><!x><!DOCTYPE><li></object><!DOCTYPE foo><tr lang=en><table>",
                "<head@0> <body@0> <form@1> <!--x--> <li@2> <table@3>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"></head></></link><!DOCTYPE html><caption><button>",
                "<head@0> <body@0> <button@1>"
            );
        yield return () => ("y z<option>", "<head@0> <body@0> \"y z\" <option@1>");
        yield return () =>
            (
                "<!DOCTYPE html><title>y z<![CDATA[q]]><textarea><![CDATA[q]]></br>x</><option>",
                "<head@0> <title@1> \"y z<![CDATA[q]]><textarea><![CDATA[q]]></br>x</><option>\" <body@0>"
            );
        yield return () => ("<caption>\n</script><option>", "<head@0> <body@0> \"\n\" <option@1>");
        yield return () =>
            (
                "<b><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><button><![CDATA[q]]><script></colgroup><tbody>",
                "<head@0> <body@0> <b@1> <button@2> <!--[CDATA[q]]--> <script@3> \"</colgroup><tbody>\""
            );
        yield return () =>
            (
                "<object><div lang=en></table><td><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">&amp;<![CDATA[q]]></br>&amp;",
                "<head@0> <body@0> <object@1> <div@2[lang=en]> \"&\" <!--[CDATA[q]]--> <br@3> \"&\""
            );
        yield return () =>
            (
                "</><ul lang=en><input><option><!DOCTYPE><!x><link><textarea>",
                "<head@0> <body@0> <ul@1[lang=en]> <input@2> <option@2> <!--x--> <link@3> <textarea@3>"
            );
        yield return () => ("<object><b>y z</template>", "<head@0> <body@0> <object@1> <b@2> \"y z\"");
        yield return () => ("<h1></h1>", "<head@0> <body@0> <h1@1>");
        yield return () =>
            (
                "<svg><!DOCTYPE html SYSTEM \"about:legacy-compat\"><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">\n<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><td>",
                "<head@0> <body@0> <svg@1/svg> \"\n\" <td@2/svg>"
            );
        yield return () => ("<!DOCTYPE foo>x<tr></noscript><!DOCTYPE>", "<head@0> <body@0> \"x\"");
        yield return () => ("<ul><body></table><!DOCTYPE></ul>", "<head@0> <body@0> <ul@1>");
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><a>x<!x><caption>",
                "<head@0> <body@0> <a@1> \"x\" <!--x-->"
            );
        yield return () =>
            ("<!DOCTYPE></iframe><!-- c --><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">", "<head@0> <body@0>");
        yield return () => ("<!-- c --><textarea>", "<head@0> <body@0> <textarea@1>");
        yield return () =>
            (
                "</tbody></style></option><object><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><input>",
                "<head@0> <body@0> <object@1> <input@2>"
            );
        yield return () => ("<form></form></meta>", "<head@0> <body@0> <form@1>");
        yield return () =>
            (
                "<!DOCTYPE html SYSTEM \"about:legacy-compat\"><noscript></img><!DOCTYPE html SYSTEM \"about:legacy-compat\"><link></p><style><button lang=en><script>",
                "<head@0> <noscript@1> <link@2> <style@2> \"<button lang=en><script>\" <body@0>"
            );
        yield return () =>
            (
                "<!DOCTYPE><!DOCTYPE foo><style><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">",
                "<head@0> <style@1> \"<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">\" <body@0>"
            );
        yield return () =>
            (
                "<noscript><input><html></body>&amp;<script>",
                "<head@0> <noscript@1> <body@0> <input@1> \"&\" <script@1>"
            );
        yield return () =>
            (
                "<math><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">",
                "<head@0> <body@0> <math@1/math>"
            );
        yield return () => ("<!DOCTYPE html SYSTEM \"about:legacy-compat\"><head>", "<head@0> <body@0>");
        yield return () =>
            (
                "<object><colgroup><p><base><math lang=en>",
                "<head@0> <body@0> <object@1> <p@2> <base@3> <math@3/math[lang=en]>"
            );
        yield return () =>
            ("<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><a>y z", "<head@0> <body@0> <a@1> \"y z\"");
        yield return () =>
            (
                "</svg><base><![CDATA[q]]><option>\n<tbody>",
                "<head@0> <base@1> <!--[CDATA[q]]--> <body@0> <option@1> \"\n\""
            );
        yield return () => (" </option>", "<head@0> <body@0>");
        yield return () =>
            (
                "<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"></object><div lang=en>",
                "<head@0> <body@0> <div@1[lang=en]>"
            );
        yield return () =>
            (
                "<!DOCTYPE foo></noscript><!DOCTYPE html SYSTEM \"about:legacy-compat\"><!DOCTYPE><math><![CDATA[q]]>",
                "<head@0> <body@0> <math@1/math> \"q\""
            );
        yield return () => ("<div></math>", "<head@0> <body@0> <div@1>");
        yield return () => (" <select><!DOCTYPE foo>\n", "<head@0> <body@0> <select@1> \"\n\"");
        yield return () => ("<input><span><col lang=en>", "<head@0> <body@0> <input@1> <span@1>");
        yield return () =>
            (
                " x<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!DOCTYPE html></>",
                "<head@0> <body@0> \"x\""
            );
        yield return () =>
            (
                "<select></head>x<li lang=en><!DOCTYPE foo><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><!DOCTYPE html>&amp;",
                "<head@0> <body@0> <select@1> \"x\" <li@2[lang=en]> \"&\""
            );
        yield return () =>
            (
                "<nobr></math><option lang=en><body></math><iframe><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">",
                "<head@0> <body@0> <nobr@1> <option@2[lang=en]> <iframe@3> \"<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">\""
            );
        yield return () =>
            (
                "<!DOCTYPE><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><style><!DOCTYPE html><link><!-- c --></base>",
                "<head@0> <style@1> \"<!DOCTYPE html><link><!-- c --></base>\" <body@0>"
            );
        yield return () => ("x</math><template><noscript>", "<head@0> <body@0> \"x\" <template@1> <noscript@2>");
        yield return () =>
            (
                "<style lang=en><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><!DOCTYPE></><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><html lang=en>&amp;&amp;",
                "<head@0> <style@1[lang=en]> \"<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><!DOCTYPE></><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><html lang=en>&amp;&amp;\" <body@0>"
            );
        yield return () =>
            (
                "<![CDATA[q]]><h1></noscript></button><a><noscript><a>",
                "<head@0> <body@0> <h1@1> <a@2> <noscript@2> <a@3> <a@3>"
            );
        yield return () => ("<nobr><b><svg>", "<head@0> <body@0> <nobr@1> <b@2> <svg@3/svg>");
        yield return () => ("</h1></style></></p><!DOCTYPE html SYSTEM \"about:legacy-compat\">", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE html><nobr></a></textarea><meta>", "<head@0> <body@0> <nobr@1> <meta@2>");
        yield return () =>
            (
                "<template><!x><link><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"></nobr><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"></script><h1>",
                "<head@0> <template@1> <!--x--> <link@2> <h1@2> <body@0>"
            );
        yield return () => ("<base><li>", "<head@0> <base@1> <body@0> <li@1>");
        yield return () =>
            (
                "<colgroup></tbody><colgroup><td></meta></link><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"></p></style>",
                "<head@0> <body@0> <p@1>"
            );
        yield return () =>
            (
                "x<noscript></script><!DOCTYPE><title lang=en><title><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">",
                "<head@0> <body@0> \"x\" <noscript@1> <title@2[lang=en]> \"<title><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">\""
            );
        yield return () =>
            (
                "<!DOCTYPE foo> <!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">",
                "<head@0> <body@0>"
            );
        yield return () =>
            (
                "<template><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">\n<table>",
                "<head@0> <template@1> \"\n\" <table@2> <body@0>"
            );
        yield return () =>
            (
                "<!DOCTYPE>&amp;<![CDATA[q]]></textarea></style><!DOCTYPE html>",
                "<head@0> <body@0> \"&\" <!--[CDATA[q]]-->"
            );
        yield return () =>
            (
                "<!-- c -->&amp;\n <tr> <!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">",
                "<head@0> <body@0> \"&\n  \""
            );
        yield return () => ("<img><!DOCTYPE html>", "<head@0> <body@0> <img@1>");
        yield return () => ("&amp;x</td><caption> ", "<head@0> <body@0> \"&x \"");
        yield return () =>
            ("</h1>y z<button><!DOCTYPE html SYSTEM \"about:legacy-compat\">", "<head@0> <body@0> \"y z\" <button@1>");
        yield return () => ("<!DOCTYPE foo></>", "<head@0> <body@0>");
        yield return () =>
            ("<!-- c --><svg><span lang=en></table>y z", "<head@0> <body@0> <svg@1/svg> <span@1[lang=en]> \"y z\"");
        yield return () =>
            (
                "<head><math><!DOCTYPE html SYSTEM \"about:legacy-compat\"><math>",
                "<head@0> <body@0> <math@1/math> <math@2/math>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"></base></textarea><img>x&amp;<!x><![CDATA[q]]><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><button>",
                "<head@0> <body@0> <img@1> \"x&\" <!--x--> <!--[CDATA[q]]--> <button@1>"
            );
        yield return () => ("</tbody><![CDATA[q]]>", "<head@0> <body@0>");
        yield return () =>
            (
                "<!DOCTYPE html><meta lang=en></colgroup></tr><h1><tbody><math></button><body>",
                "<head@0> <meta@1[lang=en]> <body@0> <h1@1> <math@2/math>"
            );
        yield return () =>
            (
                "</iframe><script><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><iframe><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">",
                "<head@0> <script@1> \"<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><iframe><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">\" <body@0>"
            );
        yield return () => ("y z<!DOCTYPE html><p><b></iframe>", "<head@0> <body@0> \"y z\" <p@1> <b@2>");
        yield return () =>
            ("<!x><!x><span><!x><br></head>\n<object>", "<head@0> <body@0> <span@1> <!--x--> <br@2> \"\n\" <object@2>");
        yield return () =>
            (
                "<!x><table><li lang=en>x<col lang=en><iframe><object><object><!DOCTYPE foo>",
                "<head@0> <body@0> <li@1[lang=en]> \"x\" <iframe@1> \"<object><object><!DOCTYPE foo>\" <table@1> <colgroup@2> <col@3[lang=en]>"
            );
        yield return () => ("y z<title><iframe><ul>", "<head@0> <body@0> \"y z\" <title@1> \"<iframe><ul>\"");
        yield return () => (" \n<template><button><!x>", "<head@0> <template@1> <button@2> <!--x--> <body@0>");
        yield return () =>
            (
                "<script><iframe><!DOCTYPE html SYSTEM \"about:legacy-compat\">",
                "<head@0> <script@1> \"<iframe><!DOCTYPE html SYSTEM \"about:legacy-compat\">\" <body@0>"
            );
        yield return () =>
            (
                "<p><meta><!DOCTYPE html>&amp;<a><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"></tr>",
                "<head@0> <body@0> <p@1> <meta@2> \"&\" <a@2>"
            );
        yield return () =>
            (
                "</option><textarea>\n <!x><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><noscript>",
                "<head@0> <body@0> <textarea@1> \" <!x><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><noscript>\""
            );
        yield return () =>
            (
                "<meta><base><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"></base>x</object>",
                "<head@0> <meta@1> <base@1> <body@0> \"x\""
            );
        yield return () => ("<!DOCTYPE>x<link></style></noscript></style>", "<head@0> <body@0> \"x\" <link@1>");
        yield return () =>
            (
                "<col><!DOCTYPE html SYSTEM \"about:legacy-compat\"><math></title><meta><object></style><head><![CDATA[q]]>",
                "<head@0> <body@0> <math@1/math> <meta@1> <object@1> <!--[CDATA[q]]-->"
            );
        yield return () =>
            ("<textarea><h1><select><button></textarea>", "<head@0> <body@0> <textarea@1> \"<h1><select><button>\"");
        yield return () => ("<table><b></template></iframe>", "<head@0> <body@0> <b@1> <table@1>");
        yield return () => ("</>\n<!DOCTYPE html>", "<head@0> <body@0>");
        yield return () => ("</td><!DOCTYPE html><b></img> <span>", "<head@0> <body@0> <b@1> \" \" <span@2>");
        yield return () =>
            ("<!-- c --> <!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">", "<head@0> <body@0>");
        yield return () => ("<head lang=en><p><tr>\n<style>", "<head@0[lang=en]> <body@0> <p@1> \"\n\" <style@2>");
        yield return () =>
            ("</form></><a><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><br>", "<head@0> <body@0> <a@1> <br@2>");
        yield return () =>
            (
                "<br><body><script></br></><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><li>&amp;<!DOCTYPE html>",
                "<head@0> <body@0> <br@1> <script@1> \"</br></><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><li>&amp;<!DOCTYPE html>\""
            );
        yield return () =>
            (
                "</img>\n<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">x</><head></tr></tbody><option>",
                "<head@0> <body@0> \"x\" <option@1>"
            );
        yield return () =>
            (
                "<!DOCTYPE><!DOCTYPE html SYSTEM \"about:legacy-compat\">y z</li><p></tbody>",
                "<head@0> <body@0> \"y z\" <p@1>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><form>",
                "<head@0> <body@0> <form@1>"
            );
        yield return () => ("<![CDATA[q]]><ul><tbody><style>", "<head@0> <body@0> <ul@1> <style@2>");
        yield return () =>
            (
                "x<!DOCTYPE html SYSTEM \"about:legacy-compat\"><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"></tr> <meta></meta>",
                "<head@0> <body@0> \"x \" <meta@1>"
            );
        yield return () => ("\n</math>", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE><tr>", "<head@0> <body@0>");
        yield return () => ("<input><colgroup>", "<head@0> <body@0> <input@1>");
        yield return () => ("<colgroup><head></b></svg> y z<body lang=en>\n", "<head@0> <body@0[lang=en]> \" y z\n\"");
        yield return () =>
            (
                "x<a><input><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">",
                "<head@0> <body@0> \"x\" <a@1> <input@2>"
            );
        yield return () => ("</input>&amp;<body><!x><!DOCTYPE>\n", "<head@0> <body@0> \"&\" <!--x--> \"\n\"");
        yield return () =>
            (
                "<html><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">&amp;<title>\nx",
                "<head@0> <body@0> \"&\" <title@1> \"\nx\""
            );
        yield return () => ("<colgroup><style>\n<math>", "<head@0> <body@0> <style@1> \"\n<math>\"");
        yield return () =>
            ("<![CDATA[q]]><noscript>y z <script><tr>", "<head@0> <noscript@1> <body@0> \"y z \" <script@1> \"<tr>\"");
        yield return () => ("<!x></template></><tbody><!DOCTYPE>x</object>x", "<head@0> <body@0> \"xx\"");
        yield return () =>
            ("<base></base>x</template><!DOCTYPE html></colgroup><!DOCTYPE>", "<head@0> <base@1> <body@0> \"x\"");
        yield return () =>
            (
                "<ul><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><caption> ",
                "<head@0> <body@0> <ul@1> \" \""
            );
        yield return () => ("\n\n&amp;</><!DOCTYPE foo><tr lang=en>&amp;</nobr>", "<head@0> <body@0> \"&&\"");
        yield return () =>
            ("\n<noscript><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"></style>", "<head@0> <noscript@1> <body@0>");
        yield return () =>
            ("<col><!DOCTYPE html SYSTEM \"about:legacy-compat\"><script>x", "<head@0> <body@0> <script@1> \"x\"");
        yield return () => ("</img>y z \n<br><table></>", "<head@0> <body@0> \"y z \n\" <br@1> <table@1>");
        yield return () => ("&amp;</colgroup>", "<head@0> <body@0> \"&\"");
        yield return () => ("</span><form><a></script>", "<head@0> <body@0> <form@1> <a@2>");
        yield return () => ("<img><!-- c --></></col><!DOCTYPE html>", "<head@0> <body@0> <img@1> <!-- c -->");
        yield return () => ("&amp;x<link lang=en>", "<head@0> <body@0> \"&x\" <link@1[lang=en]>");
        yield return () =>
            (
                "</style><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><body><script><head><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">",
                "<head@0> <body@0> <script@1> \"<head><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">\""
            );
        yield return () => ("</form>x<html><img><tbody>", "<head@0> <body@0> \"x\" <img@1>");
        yield return () => ("<select></html><noscript></>", "<head@0> <body@0> <select@1> <noscript@2>");
        yield return () =>
            (
                "</title><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><colgroup></li></iframe>y z<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">",
                "<head@0> <body@0> \"y z\""
            );
        yield return () =>
            ("<meta><!x>x</div><colgroup lang=en><math>", "<head@0> <meta@1> <!--x--> <body@0> \"x\" <math@1/math>");
        yield return () =>
            (
                "<meta><!-- c --><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><!x></>y z<head>",
                "<head@0> <meta@1> <!-- c --> <!--x--> <body@0> \"y z\""
            );
        yield return () =>
            (
                "<li>x<form><option lang=en><title>",
                "<head@0> <body@0> <li@1> \"x\" <form@2> <option@3[lang=en]> <title@4>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><col><td>",
                "<head@0> <body@0>"
            );
        yield return () =>
            (
                "</li><li><!DOCTYPE foo><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><!DOCTYPE>",
                "<head@0> <body@0> <li@1>"
            );
        yield return () =>
            (
                "<!x>\n</nobr><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><h1><tr><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><!-- c --></div>",
                "<head@0> <body@0> <h1@1> <!-- c -->"
            );
        yield return () =>
            (
                "<p lang=en><script><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><form><a></><html>",
                "<head@0> <body@0> <p@1[lang=en]> <script@2> \"<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\"><form><a></><html>\""
            );
        yield return () =>
            (
                "y z<form><!DOCTYPE html SYSTEM \"about:legacy-compat\"><!DOCTYPE><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">",
                "<head@0> <body@0> \"y z\" <form@1>"
            );
        yield return () => ("<form><td></colgroup>&amp;<tr><br><body>", "<head@0> <body@0> <form@1> \"&\" <br@2>");
        yield return () => ("</input></meta><caption><head>", "<head@0> <body@0>");
        yield return () =>
            ("y z<a><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">", "<head@0> <body@0> \"y z\" <a@1>");
        yield return () => ("</div><html><![CDATA[q]]></tr></script>", "<!--[CDATA[q]]--> <head@0> <body@0>");
        yield return () =>
            (
                "<table><iframe lang=en> </select> <!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">x",
                "<head@0> <body@0> <iframe@1[lang=en]> \" </select> <!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">x\" <table@1>"
            );
        yield return () =>
            (
                "<b lang=en><textarea><option><p></template>",
                "<head@0> <body@0> <b@1[lang=en]> <textarea@2> \"<option><p></template>\""
            );
        yield return () =>
            (
                "<body lang=en></option>&amp;<title></ul></noscript><!DOCTYPE></caption>",
                "<head@0> <body@0[lang=en]> \"&\" <title@1> \"</ul></noscript><!DOCTYPE></caption>\""
            );
        yield return () =>
            (
                "<html lang=en><br><option><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">x</>\n<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">",
                "<head@0> <body@0> <br@1> <option@1> \"x\n\""
            );
        yield return () =>
            (
                "<iframe><![CDATA[q]]></meta><body lang=en><input><!DOCTYPE foo>",
                "<head@0> <body@0> <iframe@1> \"<![CDATA[q]]></meta><body lang=en><input><!DOCTYPE foo>\""
            );
        yield return () =>
            (
                "<!-- c --><!DOCTYPE></br><!DOCTYPE html SYSTEM \"about:legacy-compat\"><textarea><object><button><tbody>",
                "<head@0> <body@0> <br@1> <textarea@1> \"<object><button><tbody>\""
            );
        yield return () =>
            (
                "<![CDATA[q]]><ul></a><table>&amp;<select><a>",
                "<head@0> <body@0> <ul@1> \"&\" <select@2> <a@3> <table@2>"
            );
        yield return () =>
            ("</noscript><meta><p><template><!DOCTYPE html>", "<head@0> <meta@1> <body@0> <p@1> <template@2>");
        yield return () =>
            (
                "</colgroup>&amp;<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><base>\nx<span>",
                "<head@0> <body@0> \"&\" <base@1> \"\nx\" <span@1>"
            );
        yield return () => ("<base><form></title>", "<head@0> <base@1> <body@0> <form@1>");
        yield return () => ("</input><a>", "<head@0> <body@0> <a@1>");
        yield return () =>
            (
                "<button><!DOCTYPE foo></iframe></tr><!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\" \"http://www.w3.org/TR/html4/frameset.dtd\">",
                "<head@0> <body@0> <button@1>"
            );
        yield return () =>
            (
                "<!DOCTYPE><h1><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><select><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">",
                "<head@0> <body@0> <h1@1> <select@2>"
            );
        yield return () =>
            ("<col></style></select><tbody><a></object><!-- c -->", "<head@0> <body@0> <a@1> <!-- c -->");
        yield return () => ("<col lang=en>y z<html>", "<head@0> <body@0> \"y z\"");
        yield return () =>
            (
                "<!DOCTYPE foo><select><img>x<ul><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><br><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">",
                "<head@0> <body@0> <select@1> <img@2> \"x\" <ul@2> <br@3>"
            );
        yield return () => ("<textarea><li><!DOCTYPE html>", "<head@0> <body@0> <textarea@1> \"<li><!DOCTYPE html>\"");
        yield return () => ("x ", "<head@0> <body@0> \"x \"");
        yield return () =>
            ("<!DOCTYPE html SYSTEM \"about:legacy-compat\"><h1><style>", "<head@0> <body@0> <h1@1> <style@2>");
        yield return () =>
            (
                "<math><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><head>",
                "<head@0> <body@0> <math@1/math>"
            );
        yield return () =>
            (
                "&amp;<!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\"><head><img>",
                "<head@0> <body@0> \"&\" <img@1>"
            );
        yield return () =>
            (
                "</caption><meta><h1><template><h1><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><meta lang=en><style><div lang=en>",
                "<head@0> <meta@1> <body@0> <h1@1> <template@2> <h1@3> <meta@4[lang=en]> <style@4> \"<div lang=en>\""
            );
        yield return () =>
            ("</template><td></img>y z<!x><object><!x>", "<head@0> <body@0> \"y z\" <!--x--> <object@1> <!--x-->");
        yield return () =>
            (
                "&amp;<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">&amp;<textarea><img><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">",
                "<head@0> <body@0> \"&&\" <textarea@1> \"<img><!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">\""
            );
        yield return () =>
            (
                "</span>&amp;</caption><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">x</li>",
                "<head@0> <body@0> \"&x\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"><h1><b><object><img>",
                "<head@0> <body@0> <h1@1> <b@2> <object@3> <img@4>"
            );
        yield return () =>
            ("</td><object><body><!DOCTYPE><col></col><svg>", "<head@0> <body@0> <object@1> <svg@2/svg>");
        yield return () =>
            (
                "<!-- c -->\n<textarea></img>\n</a><title></ul><base>",
                "<head@0> <body@0> <textarea@1> \"</img>\n</a><title></ul><base>\""
            );
        yield return () =>
            (
                "<!-- c --><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\"><colgroup><!DOCTYPE html SYSTEM \"about:legacy-compat\">",
                "<head@0> <body@0>"
            );
        yield return () =>
            ("</meta></html><!doctype html public \"-//W3C//DTD HTML 4.01 Transitional//EN\">", "<head@0> <body@0>");
        yield return () => ("<li><select>", "<head@0> <body@0> <li@1> <select@2>");
        yield return () =>
            (
                "</template></link><script></textarea><!DOCTYPE><link></select>",
                "<head@0> <script@1> \"</textarea><!DOCTYPE><link></select>\" <body@0>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\"></style><math></head><a><li><!DOCTYPE html SYSTEM \"about:legacy-compat\"><html>",
                "<head@0> <body@0> <math@1/math> <a@2/math> <li@1>"
            );
        yield return () =>
            ("<select><base></col></meta><!DOCTYPE html><img><td>", "<head@0> <body@0> <select@1> <base@2> <img@2>");
        yield return () =>
            (
                "<iframe></button><!x><br></option><option>",
                "<head@0> <body@0> <iframe@1> \"</button><!x><br></option><option>\""
            );
        yield return () => ("x<col><input><input></a>&amp;", "<head@0> <body@0> \"x\" <input@1> <input@1> \"&\"");
        yield return () => ("<h1><!x><![CDATA[q]]>", "<head@0> <body@0> <h1@1> <!--x--> <!--[CDATA[q]]-->");
        yield return () => ("</title></option><caption>", "<head@0> <body@0>");
        yield return () =>
            (
                "<col><!DOCTYPE html><li></li><!-- c --><caption><input></nobr>",
                "<head@0> <body@0> <li@1> <!-- c --> <input@1>"
            );
        yield return () => ("&amp; <tbody><![CDATA[q]]> ", "<head@0> <body@0> \"& \" <!--[CDATA[q]]--> \" \"");
        yield return () =>
            (
                "<tr lang=en></svg><!-- c --><!DOCTYPE html SYSTEM \"about:legacy-compat\">",
                "<head@0> <body@0> <!-- c -->"
            );
        yield return () => ("<noscript><p>", "<head@0> <noscript@1> <body@0> <p@1>");
        yield return () => ("</nobr><tbody><tr>x", "<head@0> <body@0> \"x\"");
        yield return () => ("<table><table>x", "<head@0> <body@0> <table@1> \"x\" <table@1>");
        yield return () => ("<table><td>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> \"x\"");
        yield return () => ("<table><tbody>x", "<head@0> <body@0> \"x\" <table@1> <tbody@2>");
        yield return () => ("<table><tfoot>x", "<head@0> <body@0> \"x\" <table@1> <tfoot@2>");
        yield return () => ("<table><colgroup>x", "<head@0> <body@0> \"x\" <table@1> <colgroup@2>");
        yield return () => ("<table><optgroup>x", "<head@0> <body@0> <optgroup@1> \"x\" <table@1>");
        yield return () => ("<table><form>x", "<head@0> <body@0> \"x\" <table@1> <form@2>");
        yield return () => ("<table><div>x", "<head@0> <body@0> <div@1> \"x\" <table@1>");
        yield return () => ("<table><b>x", "<head@0> <body@0> <b@1> \"x\" <table@1>");
        yield return () => ("<table><body>x", "<head@0> <body@0> \"x\" <table@1>");
        yield return () => ("<table><head>x", "<head@0> <body@0> \"x\" <table@1>");
        yield return () => ("<table><dd>x", "<head@0> <body@0> <dd@1> \"x\" <table@1>");
        yield return () => ("<table><br>x", "<head@0> <body@0> <br@1> \"x\" <table@1>");
        yield return () => ("<table><svg>x", "<head@0> <body@0> <svg@1/svg> \"x\" <table@1>");
        yield return () => ("<table><textarea>x", "<head@0> <body@0> <textarea@1> \"x\" <table@1>");
        yield return () => ("<table><style>x", "<head@0> <body@0> <table@1> <style@2> \"x\"");
        yield return () => ("<table><button>x", "<head@0> <body@0> <button@1> \"x\" <table@1>");
        yield return () => ("<table><ruby>x", "<head@0> <body@0> <ruby@1> \"x\" <table@1>");
        yield return () => ("<table><applet>x", "<head@0> <body@0> <applet@1> \"x\" <table@1>");
        yield return () => ("<table><image>x", "<head@0> <body@0> <img@1> \"x\" <table@1>");
        yield return () => ("<table><caption><table>x", "<head@0> <body@0> <table@1> <caption@2> \"x\" <table@3>");
        yield return () =>
            ("<table><caption><td>x", "<head@0> <body@0> <table@1> <caption@2> <tbody@2> <tr@3> <td@4> \"x\"");
        yield return () => ("<table><caption><tbody>x", "<head@0> <body@0> \"x\" <table@1> <caption@2> <tbody@2>");
        yield return () => ("<table><caption><tfoot>x", "<head@0> <body@0> \"x\" <table@1> <caption@2> <tfoot@2>");
        yield return () =>
            ("<table><caption><colgroup>x", "<head@0> <body@0> \"x\" <table@1> <caption@2> <colgroup@2>");
        yield return () => ("<table><caption><select>x", "<head@0> <body@0> <table@1> <caption@2> <select@3> \"x\"");
        yield return () =>
            ("<table><caption><optgroup>x", "<head@0> <body@0> <table@1> <caption@2> <optgroup@3> \"x\"");
        yield return () => ("<table><caption><form>x", "<head@0> <body@0> <table@1> <caption@2> <form@3> \"x\"");
        yield return () => ("<table><caption><div>x", "<head@0> <body@0> <table@1> <caption@2> <div@3> \"x\"");
        yield return () => ("<table><caption><b>x", "<head@0> <body@0> <table@1> <caption@2> <b@3> \"x\"");
        yield return () => ("<table><caption><body>x", "<head@0> <body@0> <table@1> <caption@2> \"x\"");
        yield return () => ("<table><caption><head>x", "<head@0> <body@0> <table@1> <caption@2> \"x\"");
        yield return () => ("<table><caption><dd>x", "<head@0> <body@0> <table@1> <caption@2> <dd@3> \"x\"");
        yield return () => ("<table><caption><br>x", "<head@0> <body@0> <table@1> <caption@2> <br@3> \"x\"");
        yield return () => ("<table><caption><svg>x", "<head@0> <body@0> <table@1> <caption@2> <svg@3/svg> \"x\"");
        yield return () =>
            ("<table><caption><textarea>x", "<head@0> <body@0> <table@1> <caption@2> <textarea@3> \"x\"");
        yield return () => ("<table><caption><style>x", "<head@0> <body@0> <table@1> <caption@2> <style@3> \"x\"");
        yield return () => ("<table><caption><button>x", "<head@0> <body@0> <table@1> <caption@2> <button@3> \"x\"");
        yield return () => ("<table><caption><ruby>x", "<head@0> <body@0> <table@1> <caption@2> <ruby@3> \"x\"");
        yield return () => ("<table><caption><applet>x", "<head@0> <body@0> <table@1> <caption@2> <applet@3> \"x\"");
        yield return () => ("<table><caption><image>x", "<head@0> <body@0> <table@1> <caption@2> <img@3> \"x\"");
        yield return () => ("<table><colgroup><table>x", "<head@0> <body@0> <table@1> <colgroup@2> \"x\" <table@1>");
        yield return () =>
            ("<table><colgroup><td>x", "<head@0> <body@0> <table@1> <colgroup@2> <tbody@2> <tr@3> <td@4> \"x\"");
        yield return () => ("<table><colgroup><tbody>x", "<head@0> <body@0> \"x\" <table@1> <colgroup@2> <tbody@2>");
        yield return () => ("<table><colgroup><tfoot>x", "<head@0> <body@0> \"x\" <table@1> <colgroup@2> <tfoot@2>");
        yield return () =>
            ("<table><colgroup><colgroup>x", "<head@0> <body@0> \"x\" <table@1> <colgroup@2> <colgroup@2>");
        yield return () => ("<table><colgroup><select>x", "<head@0> <body@0> <select@1> \"x\" <table@1> <colgroup@2>");
        yield return () =>
            ("<table><colgroup><optgroup>x", "<head@0> <body@0> <optgroup@1> \"x\" <table@1> <colgroup@2>");
        yield return () => ("<table><colgroup><form>x", "<head@0> <body@0> \"x\" <table@1> <colgroup@2> <form@2>");
        yield return () => ("<table><colgroup><div>x", "<head@0> <body@0> <div@1> \"x\" <table@1> <colgroup@2>");
        yield return () => ("<table><colgroup><b>x", "<head@0> <body@0> <b@1> \"x\" <table@1> <colgroup@2>");
        yield return () => ("<table><colgroup><body>x", "<head@0> <body@0> \"x\" <table@1> <colgroup@2>");
        yield return () => ("<table><colgroup><head>x", "<head@0> <body@0> \"x\" <table@1> <colgroup@2>");
        yield return () => ("<table><colgroup><dd>x", "<head@0> <body@0> <dd@1> \"x\" <table@1> <colgroup@2>");
        yield return () => ("<table><colgroup><br>x", "<head@0> <body@0> <br@1> \"x\" <table@1> <colgroup@2>");
        yield return () => ("<table><colgroup><svg>x", "<head@0> <body@0> <svg@1/svg> \"x\" <table@1> <colgroup@2>");
        yield return () =>
            ("<table><colgroup><textarea>x", "<head@0> <body@0> <textarea@1> \"x\" <table@1> <colgroup@2>");
        yield return () => ("<table><colgroup><style>x", "<head@0> <body@0> <table@1> <colgroup@2> <style@2> \"x\"");
        yield return () => ("<table><colgroup><button>x", "<head@0> <body@0> <button@1> \"x\" <table@1> <colgroup@2>");
        yield return () => ("<table><colgroup><ruby>x", "<head@0> <body@0> <ruby@1> \"x\" <table@1> <colgroup@2>");
        yield return () => ("<table><colgroup><applet>x", "<head@0> <body@0> <applet@1> \"x\" <table@1> <colgroup@2>");
        yield return () => ("<table><colgroup><image>x", "<head@0> <body@0> <img@1> \"x\" <table@1> <colgroup@2>");
        yield return () => ("<table><tbody><table>x", "<head@0> <body@0> <table@1> <tbody@2> \"x\" <table@1>");
        yield return () => ("<table><tbody><td>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> \"x\"");
        yield return () => ("<table><tbody><tbody>x", "<head@0> <body@0> \"x\" <table@1> <tbody@2> <tbody@2>");
        yield return () => ("<table><tbody><tfoot>x", "<head@0> <body@0> \"x\" <table@1> <tbody@2> <tfoot@2>");
        yield return () => ("<table><tbody><colgroup>x", "<head@0> <body@0> \"x\" <table@1> <tbody@2> <colgroup@2>");
        yield return () => ("<table><tbody><select>x", "<head@0> <body@0> <select@1> \"x\" <table@1> <tbody@2>");
        yield return () => ("<table><tbody><optgroup>x", "<head@0> <body@0> <optgroup@1> \"x\" <table@1> <tbody@2>");
        yield return () => ("<table><tbody><form>x", "<head@0> <body@0> \"x\" <table@1> <tbody@2> <form@3>");
        yield return () => ("<table><tbody><div>x", "<head@0> <body@0> <div@1> \"x\" <table@1> <tbody@2>");
        yield return () => ("<table><tbody><b>x", "<head@0> <body@0> <b@1> \"x\" <table@1> <tbody@2>");
        yield return () => ("<table><tbody><body>x", "<head@0> <body@0> \"x\" <table@1> <tbody@2>");
        yield return () => ("<table><tbody><head>x", "<head@0> <body@0> \"x\" <table@1> <tbody@2>");
        yield return () => ("<table><tbody><dd>x", "<head@0> <body@0> <dd@1> \"x\" <table@1> <tbody@2>");
        yield return () => ("<table><tbody><br>x", "<head@0> <body@0> <br@1> \"x\" <table@1> <tbody@2>");
        yield return () => ("<table><tbody><svg>x", "<head@0> <body@0> <svg@1/svg> \"x\" <table@1> <tbody@2>");
        yield return () => ("<table><tbody><textarea>x", "<head@0> <body@0> <textarea@1> \"x\" <table@1> <tbody@2>");
        yield return () => ("<table><tbody><style>x", "<head@0> <body@0> <table@1> <tbody@2> <style@3> \"x\"");
        yield return () => ("<table><tbody><button>x", "<head@0> <body@0> <button@1> \"x\" <table@1> <tbody@2>");
        yield return () => ("<table><tbody><ruby>x", "<head@0> <body@0> <ruby@1> \"x\" <table@1> <tbody@2>");
        yield return () => ("<table><tbody><applet>x", "<head@0> <body@0> <applet@1> \"x\" <table@1> <tbody@2>");
        yield return () => ("<table><tbody><image>x", "<head@0> <body@0> <img@1> \"x\" <table@1> <tbody@2>");
        yield return () => ("<table><tr><table>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> \"x\" <table@1>");
        yield return () => ("<table><tr><td>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> \"x\"");
        yield return () => ("<table><tr><tbody>x", "<head@0> <body@0> \"x\" <table@1> <tbody@2> <tr@3> <tbody@2>");
        yield return () => ("<table><tr><tfoot>x", "<head@0> <body@0> \"x\" <table@1> <tbody@2> <tr@3> <tfoot@2>");
        yield return () =>
            ("<table><tr><colgroup>x", "<head@0> <body@0> \"x\" <table@1> <tbody@2> <tr@3> <colgroup@2>");
        yield return () => ("<table><tr><select>x", "<head@0> <body@0> <select@1> \"x\" <table@1> <tbody@2> <tr@3>");
        yield return () =>
            ("<table><tr><optgroup>x", "<head@0> <body@0> <optgroup@1> \"x\" <table@1> <tbody@2> <tr@3>");
        yield return () => ("<table><tr><form>x", "<head@0> <body@0> \"x\" <table@1> <tbody@2> <tr@3> <form@4>");
        yield return () => ("<table><tr><div>x", "<head@0> <body@0> <div@1> \"x\" <table@1> <tbody@2> <tr@3>");
        yield return () => ("<table><tr><b>x", "<head@0> <body@0> <b@1> \"x\" <table@1> <tbody@2> <tr@3>");
        yield return () => ("<table><tr><body>x", "<head@0> <body@0> \"x\" <table@1> <tbody@2> <tr@3>");
        yield return () => ("<table><tr><head>x", "<head@0> <body@0> \"x\" <table@1> <tbody@2> <tr@3>");
        yield return () => ("<table><tr><dd>x", "<head@0> <body@0> <dd@1> \"x\" <table@1> <tbody@2> <tr@3>");
        yield return () => ("<table><tr><br>x", "<head@0> <body@0> <br@1> \"x\" <table@1> <tbody@2> <tr@3>");
        yield return () => ("<table><tr><svg>x", "<head@0> <body@0> <svg@1/svg> \"x\" <table@1> <tbody@2> <tr@3>");
        yield return () =>
            ("<table><tr><textarea>x", "<head@0> <body@0> <textarea@1> \"x\" <table@1> <tbody@2> <tr@3>");
        yield return () => ("<table><tr><style>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <style@4> \"x\"");
        yield return () => ("<table><tr><button>x", "<head@0> <body@0> <button@1> \"x\" <table@1> <tbody@2> <tr@3>");
        yield return () => ("<table><tr><ruby>x", "<head@0> <body@0> <ruby@1> \"x\" <table@1> <tbody@2> <tr@3>");
        yield return () => ("<table><tr><applet>x", "<head@0> <body@0> <applet@1> \"x\" <table@1> <tbody@2> <tr@3>");
        yield return () => ("<table><tr><image>x", "<head@0> <body@0> <img@1> \"x\" <table@1> <tbody@2> <tr@3>");
        yield return () =>
            ("<table><tr><td><table>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> \"x\" <table@5>");
        yield return () => ("<table><tr><td><td>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> <td@4> \"x\"");
        yield return () =>
            ("<table><tr><td><tbody>x", "<head@0> <body@0> \"x\" <table@1> <tbody@2> <tr@3> <td@4> <tbody@2>");
        yield return () =>
            ("<table><tr><td><tfoot>x", "<head@0> <body@0> \"x\" <table@1> <tbody@2> <tr@3> <td@4> <tfoot@2>");
        yield return () =>
            ("<table><tr><td><colgroup>x", "<head@0> <body@0> \"x\" <table@1> <tbody@2> <tr@3> <td@4> <colgroup@2>");
        yield return () =>
            ("<table><tr><td><optgroup>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> <optgroup@5> \"x\"");
        yield return () =>
            ("<table><tr><td><form>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> <form@5> \"x\"");
        yield return () =>
            ("<table><tr><td><div>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> <div@5> \"x\"");
        yield return () => ("<table><tr><td><b>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> <b@5> \"x\"");
        yield return () => ("<table><tr><td><body>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> \"x\"");
        yield return () => ("<table><tr><td><head>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> \"x\"");
        yield return () => ("<table><tr><td><dd>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> <dd@5> \"x\"");
        yield return () => ("<table><tr><td><br>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> <br@5> \"x\"");
        yield return () =>
            ("<table><tr><td><svg>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> <svg@5/svg> \"x\"");
        yield return () =>
            ("<table><tr><td><textarea>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> <textarea@5> \"x\"");
        yield return () =>
            ("<table><tr><td><style>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> <style@5> \"x\"");
        yield return () =>
            ("<table><tr><td><button>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> <button@5> \"x\"");
        yield return () =>
            ("<table><tr><td><ruby>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> <ruby@5> \"x\"");
        yield return () =>
            ("<table><tr><td><applet>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> <applet@5> \"x\"");
        yield return () =>
            ("<table><tr><td><image>x", "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> <img@5> \"x\"");
        yield return () =>
            ("<table><thead><tr><th><table>x", "<head@0> <body@0> <table@1> <thead@2> <tr@3> <th@4> \"x\" <table@5>");
        yield return () =>
            ("<table><thead><tr><th><td>x", "<head@0> <body@0> <table@1> <thead@2> <tr@3> <th@4> <td@4> \"x\"");
        yield return () =>
            ("<table><thead><tr><th><tbody>x", "<head@0> <body@0> \"x\" <table@1> <thead@2> <tr@3> <th@4> <tbody@2>");
        yield return () =>
            ("<table><thead><tr><th><tfoot>x", "<head@0> <body@0> \"x\" <table@1> <thead@2> <tr@3> <th@4> <tfoot@2>");
        yield return () =>
            (
                "<table><thead><tr><th><colgroup>x",
                "<head@0> <body@0> \"x\" <table@1> <thead@2> <tr@3> <th@4> <colgroup@2>"
            );
        yield return () =>
            ("<table><thead><tr><th><select>x", "<head@0> <body@0> <table@1> <thead@2> <tr@3> <th@4> <select@5> \"x\"");
        yield return () =>
            (
                "<table><thead><tr><th><optgroup>x",
                "<head@0> <body@0> <table@1> <thead@2> <tr@3> <th@4> <optgroup@5> \"x\""
            );
        yield return () =>
            ("<table><thead><tr><th><form>x", "<head@0> <body@0> <table@1> <thead@2> <tr@3> <th@4> <form@5> \"x\"");
        yield return () =>
            ("<table><thead><tr><th><div>x", "<head@0> <body@0> <table@1> <thead@2> <tr@3> <th@4> <div@5> \"x\"");
        yield return () =>
            ("<table><thead><tr><th><b>x", "<head@0> <body@0> <table@1> <thead@2> <tr@3> <th@4> <b@5> \"x\"");
        yield return () =>
            ("<table><thead><tr><th><body>x", "<head@0> <body@0> <table@1> <thead@2> <tr@3> <th@4> \"x\"");
        yield return () =>
            ("<table><thead><tr><th><head>x", "<head@0> <body@0> <table@1> <thead@2> <tr@3> <th@4> \"x\"");
        yield return () =>
            ("<table><thead><tr><th><dd>x", "<head@0> <body@0> <table@1> <thead@2> <tr@3> <th@4> <dd@5> \"x\"");
        yield return () =>
            ("<table><thead><tr><th><br>x", "<head@0> <body@0> <table@1> <thead@2> <tr@3> <th@4> <br@5> \"x\"");
        yield return () =>
            ("<table><thead><tr><th><svg>x", "<head@0> <body@0> <table@1> <thead@2> <tr@3> <th@4> <svg@5/svg> \"x\"");
        yield return () =>
            (
                "<table><thead><tr><th><textarea>x",
                "<head@0> <body@0> <table@1> <thead@2> <tr@3> <th@4> <textarea@5> \"x\""
            );
        yield return () =>
            ("<table><thead><tr><th><style>x", "<head@0> <body@0> <table@1> <thead@2> <tr@3> <th@4> <style@5> \"x\"");
        yield return () =>
            ("<table><thead><tr><th><button>x", "<head@0> <body@0> <table@1> <thead@2> <tr@3> <th@4> <button@5> \"x\"");
        yield return () =>
            ("<table><thead><tr><th><ruby>x", "<head@0> <body@0> <table@1> <thead@2> <tr@3> <th@4> <ruby@5> \"x\"");
        yield return () =>
            ("<table><thead><tr><th><applet>x", "<head@0> <body@0> <table@1> <thead@2> <tr@3> <th@4> <applet@5> \"x\"");
        yield return () =>
            ("<table><thead><tr><th><image>x", "<head@0> <body@0> <table@1> <thead@2> <tr@3> <th@4> <img@5> \"x\"");
        yield return () => ("<select><table>x", "<head@0> <body@0> <select@1> \"x\" <table@2>");
        yield return () => ("<select><td>x", "<head@0> <body@0> <select@1> \"x\"");
        yield return () => ("<select><tbody>x", "<head@0> <body@0> <select@1> \"x\"");
        yield return () => ("<select><tfoot>x", "<head@0> <body@0> <select@1> \"x\"");
        yield return () => ("<select><colgroup>x", "<head@0> <body@0> <select@1> \"x\"");
        yield return () => ("<select><select>x", "<head@0> <body@0> <select@1> \"x\"");
        yield return () => ("<select><optgroup>x", "<head@0> <body@0> <select@1> <optgroup@2> \"x\"");
        yield return () => ("<select><form>x", "<head@0> <body@0> <select@1> <form@2> \"x\"");
        yield return () => ("<select><div>x", "<head@0> <body@0> <select@1> <div@2> \"x\"");
        yield return () => ("<select><b>x", "<head@0> <body@0> <select@1> <b@2> \"x\"");
        yield return () => ("<select><body>x", "<head@0> <body@0> <select@1> \"x\"");
        yield return () => ("<select><head>x", "<head@0> <body@0> <select@1> \"x\"");
        yield return () => ("<select><dd>x", "<head@0> <body@0> <select@1> <dd@2> \"x\"");
        yield return () => ("<select><br>x", "<head@0> <body@0> <select@1> <br@2> \"x\"");
        yield return () => ("<select><svg>x", "<head@0> <body@0> <select@1> <svg@2/svg> \"x\"");
        yield return () => ("<select><textarea>x", "<head@0> <body@0> <select@1> <textarea@2> \"x\"");
        yield return () => ("<select><style>x", "<head@0> <body@0> <select@1> <style@2> \"x\"");
        yield return () => ("<select><button>x", "<head@0> <body@0> <select@1> <button@2> \"x\"");
        yield return () => ("<select><ruby>x", "<head@0> <body@0> <select@1> <ruby@2> \"x\"");
        yield return () => ("<select><applet>x", "<head@0> <body@0> <select@1> <applet@2> \"x\"");
        yield return () => ("<select><image>x", "<head@0> <body@0> <select@1> <img@2> \"x\"");
        yield return () => ("<select><option><table>x", "<head@0> <body@0> <select@1> <option@2> \"x\" <table@3>");
        yield return () => ("<select><option><td>x", "<head@0> <body@0> <select@1> <option@2> \"x\"");
        yield return () => ("<select><option><tbody>x", "<head@0> <body@0> <select@1> <option@2> \"x\"");
        yield return () => ("<select><option><tfoot>x", "<head@0> <body@0> <select@1> <option@2> \"x\"");
        yield return () => ("<select><option><colgroup>x", "<head@0> <body@0> <select@1> <option@2> \"x\"");
        yield return () => ("<select><option><select>x", "<head@0> <body@0> <select@1> <option@2> \"x\"");
        yield return () =>
            ("<select><option><optgroup>x", "<head@0> <body@0> <select@1> <option@2> <optgroup@2> \"x\"");
        yield return () => ("<select><option><form>x", "<head@0> <body@0> <select@1> <option@2> <form@3> \"x\"");
        yield return () => ("<select><option><div>x", "<head@0> <body@0> <select@1> <option@2> <div@3> \"x\"");
        yield return () => ("<select><option><b>x", "<head@0> <body@0> <select@1> <option@2> <b@3> \"x\"");
        yield return () => ("<select><option><body>x", "<head@0> <body@0> <select@1> <option@2> \"x\"");
        yield return () => ("<select><option><head>x", "<head@0> <body@0> <select@1> <option@2> \"x\"");
        yield return () => ("<select><option><dd>x", "<head@0> <body@0> <select@1> <option@2> <dd@3> \"x\"");
        yield return () => ("<select><option><br>x", "<head@0> <body@0> <select@1> <option@2> <br@3> \"x\"");
        yield return () => ("<select><option><svg>x", "<head@0> <body@0> <select@1> <option@2> <svg@3/svg> \"x\"");
        yield return () =>
            ("<select><option><textarea>x", "<head@0> <body@0> <select@1> <option@2> <textarea@3> \"x\"");
        yield return () => ("<select><option><style>x", "<head@0> <body@0> <select@1> <option@2> <style@3> \"x\"");
        yield return () => ("<select><option><button>x", "<head@0> <body@0> <select@1> <option@2> <button@3> \"x\"");
        yield return () => ("<select><option><ruby>x", "<head@0> <body@0> <select@1> <option@2> <ruby@3> \"x\"");
        yield return () => ("<select><option><applet>x", "<head@0> <body@0> <select@1> <option@2> <applet@3> \"x\"");
        yield return () => ("<select><option><image>x", "<head@0> <body@0> <select@1> <option@2> <img@3> \"x\"");
        yield return () =>
            (
                "<select><optgroup><option><table>x",
                "<head@0> <body@0> <select@1> <optgroup@2> <option@3> \"x\" <table@4>"
            );
        yield return () =>
            ("<select><optgroup><option><td>x", "<head@0> <body@0> <select@1> <optgroup@2> <option@3> \"x\"");
        yield return () =>
            ("<select><optgroup><option><tbody>x", "<head@0> <body@0> <select@1> <optgroup@2> <option@3> \"x\"");
        yield return () =>
            ("<select><optgroup><option><tfoot>x", "<head@0> <body@0> <select@1> <optgroup@2> <option@3> \"x\"");
        yield return () =>
            ("<select><optgroup><option><colgroup>x", "<head@0> <body@0> <select@1> <optgroup@2> <option@3> \"x\"");
        yield return () =>
            ("<select><optgroup><option><select>x", "<head@0> <body@0> <select@1> <optgroup@2> <option@3> \"x\"");
        yield return () =>
            (
                "<select><optgroup><option><optgroup>x",
                "<head@0> <body@0> <select@1> <optgroup@2> <option@3> <optgroup@2> \"x\""
            );
        yield return () =>
            (
                "<select><optgroup><option><form>x",
                "<head@0> <body@0> <select@1> <optgroup@2> <option@3> <form@4> \"x\""
            );
        yield return () =>
            ("<select><optgroup><option><div>x", "<head@0> <body@0> <select@1> <optgroup@2> <option@3> <div@4> \"x\"");
        yield return () =>
            ("<select><optgroup><option><b>x", "<head@0> <body@0> <select@1> <optgroup@2> <option@3> <b@4> \"x\"");
        yield return () =>
            ("<select><optgroup><option><body>x", "<head@0> <body@0> <select@1> <optgroup@2> <option@3> \"x\"");
        yield return () =>
            ("<select><optgroup><option><head>x", "<head@0> <body@0> <select@1> <optgroup@2> <option@3> \"x\"");
        yield return () =>
            ("<select><optgroup><option><dd>x", "<head@0> <body@0> <select@1> <optgroup@2> <option@3> <dd@4> \"x\"");
        yield return () =>
            ("<select><optgroup><option><br>x", "<head@0> <body@0> <select@1> <optgroup@2> <option@3> <br@4> \"x\"");
        yield return () =>
            (
                "<select><optgroup><option><svg>x",
                "<head@0> <body@0> <select@1> <optgroup@2> <option@3> <svg@4/svg> \"x\""
            );
        yield return () =>
            (
                "<select><optgroup><option><textarea>x",
                "<head@0> <body@0> <select@1> <optgroup@2> <option@3> <textarea@4> \"x\""
            );
        yield return () =>
            (
                "<select><optgroup><option><style>x",
                "<head@0> <body@0> <select@1> <optgroup@2> <option@3> <style@4> \"x\""
            );
        yield return () =>
            (
                "<select><optgroup><option><button>x",
                "<head@0> <body@0> <select@1> <optgroup@2> <option@3> <button@4> \"x\""
            );
        yield return () =>
            (
                "<select><optgroup><option><ruby>x",
                "<head@0> <body@0> <select@1> <optgroup@2> <option@3> <ruby@4> \"x\""
            );
        yield return () =>
            (
                "<select><optgroup><option><applet>x",
                "<head@0> <body@0> <select@1> <optgroup@2> <option@3> <applet@4> \"x\""
            );
        yield return () =>
            (
                "<select><optgroup><option><image>x",
                "<head@0> <body@0> <select@1> <optgroup@2> <option@3> <img@4> \"x\""
            );
        yield return () => ("<template><table>x", "<head@0> <template@1> \"x\" <table@2> <body@0>");
        yield return () => ("<template><td>x", "<head@0> <template@1> <td@2> \"x\" <body@0>");
        yield return () => ("<template><tbody>x", "<head@0> <template@1> <tbody@2> \"x\" <body@0>");
        yield return () => ("<template><tfoot>x", "<head@0> <template@1> <tfoot@2> \"x\" <body@0>");
        yield return () => ("<template><colgroup>x", "<head@0> <template@1> <colgroup@2> \"x\" <body@0>");
        yield return () => ("<template><select>x", "<head@0> <template@1> <select@2> \"x\" <body@0>");
        yield return () => ("<template><optgroup>x", "<head@0> <template@1> <optgroup@2> \"x\" <body@0>");
        yield return () => ("<template><form>x", "<head@0> <template@1> <form@2> \"x\" <body@0>");
        yield return () => ("<template><div>x", "<head@0> <template@1> <div@2> \"x\" <body@0>");
        yield return () => ("<template><b>x", "<head@0> <template@1> <b@2> \"x\" <body@0>");
        yield return () => ("<template><body>x", "<head@0> <template@1> \"x\" <body@0>");
        yield return () => ("<template><head>x", "<head@0> <template@1> \"x\" <body@0>");
        yield return () => ("<template><dd>x", "<head@0> <template@1> <dd@2> \"x\" <body@0>");
        yield return () => ("<template><br>x", "<head@0> <template@1> <br@2> \"x\" <body@0>");
        yield return () => ("<template><svg>x", "<head@0> <template@1> <svg@2/svg> \"x\" <body@0>");
        yield return () => ("<template><textarea>x", "<head@0> <template@1> <textarea@2> \"x\" <body@0>");
        yield return () => ("<template><style>x", "<head@0> <template@1> <style@2> \"x\" <body@0>");
        yield return () => ("<template><button>x", "<head@0> <template@1> <button@2> \"x\" <body@0>");
        yield return () => ("<template><ruby>x", "<head@0> <template@1> <ruby@2> \"x\" <body@0>");
        yield return () => ("<template><applet>x", "<head@0> <template@1> <applet@2> \"x\" <body@0>");
        yield return () => ("<template><image>x", "<head@0> <template@1> <img@2> \"x\" <body@0>");
        yield return () => ("<template><tr><table>x", "<head@0> <template@1> <tr@2> \"x\" <body@0>");
        yield return () => ("<template><tr><td>x", "<head@0> <template@1> <tr@2> <td@3> \"x\" <body@0>");
        yield return () => ("<template><tr><tbody>x", "<head@0> <template@1> <tr@2> \"x\" <body@0>");
        yield return () => ("<template><tr><tfoot>x", "<head@0> <template@1> <tr@2> \"x\" <body@0>");
        yield return () => ("<template><tr><colgroup>x", "<head@0> <template@1> <tr@2> \"x\" <body@0>");
        yield return () => ("<template><tr><select>x", "<head@0> <template@1> <tr@2> <select@2> \"x\" <body@0>");
        yield return () => ("<template><tr><optgroup>x", "<head@0> <template@1> <tr@2> <optgroup@2> \"x\" <body@0>");
        yield return () => ("<template><tr><form>x", "<head@0> <template@1> <tr@2> <form@3> \"x\" <body@0>");
        yield return () => ("<template><tr><div>x", "<head@0> <template@1> <tr@2> <div@2> \"x\" <body@0>");
        yield return () => ("<template><tr><b>x", "<head@0> <template@1> <tr@2> <b@2> \"x\" <body@0>");
        yield return () => ("<template><tr><body>x", "<head@0> <template@1> <tr@2> \"x\" <body@0>");
        yield return () => ("<template><tr><head>x", "<head@0> <template@1> <tr@2> \"x\" <body@0>");
        yield return () => ("<template><tr><dd>x", "<head@0> <template@1> <tr@2> <dd@2> \"x\" <body@0>");
        yield return () => ("<template><tr><br>x", "<head@0> <template@1> <tr@2> <br@2> \"x\" <body@0>");
        yield return () => ("<template><tr><svg>x", "<head@0> <template@1> <tr@2> <svg@2/svg> \"x\" <body@0>");
        yield return () => ("<template><tr><textarea>x", "<head@0> <template@1> <tr@2> <textarea@2> \"x\" <body@0>");
        yield return () => ("<template><tr><style>x", "<head@0> <template@1> <tr@2> <style@3> \"x\" <body@0>");
        yield return () => ("<template><tr><button>x", "<head@0> <template@1> <tr@2> <button@2> \"x\" <body@0>");
        yield return () => ("<template><tr><ruby>x", "<head@0> <template@1> <tr@2> <ruby@2> \"x\" <body@0>");
        yield return () => ("<template><tr><applet>x", "<head@0> <template@1> <tr@2> <applet@2> \"x\" <body@0>");
        yield return () => ("<template><tr><image>x", "<head@0> <template@1> <tr@2> <img@2> \"x\" <body@0>");
        yield return () => ("<template><col><table>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><td>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><tbody>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><tfoot>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><colgroup>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><select>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><optgroup>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><form>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><div>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><b>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><body>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><head>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><dd>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><br>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><svg>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><textarea>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><style>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><button>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><ruby>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><applet>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><col><image>x", "<head@0> <template@1> <col@2> <body@0>");
        yield return () => ("<template><td><table>x", "<head@0> <template@1> <td@2> \"x\" <table@3> <body@0>");
        yield return () => ("<template><td><td>x", "<head@0> <template@1> <td@2> <td@2> \"x\" <body@0>");
        yield return () => ("<template><td><tbody>x", "<head@0> <template@1> <td@2> \"x\" <body@0>");
        yield return () => ("<template><td><tfoot>x", "<head@0> <template@1> <td@2> \"x\" <body@0>");
        yield return () => ("<template><td><colgroup>x", "<head@0> <template@1> <td@2> \"x\" <body@0>");
        yield return () => ("<template><td><select>x", "<head@0> <template@1> <td@2> <select@3> \"x\" <body@0>");
        yield return () => ("<template><td><optgroup>x", "<head@0> <template@1> <td@2> <optgroup@3> \"x\" <body@0>");
        yield return () => ("<template><td><form>x", "<head@0> <template@1> <td@2> <form@3> \"x\" <body@0>");
        yield return () => ("<template><td><div>x", "<head@0> <template@1> <td@2> <div@3> \"x\" <body@0>");
        yield return () => ("<template><td><b>x", "<head@0> <template@1> <td@2> <b@3> \"x\" <body@0>");
        yield return () => ("<template><td><body>x", "<head@0> <template@1> <td@2> \"x\" <body@0>");
        yield return () => ("<template><td><head>x", "<head@0> <template@1> <td@2> \"x\" <body@0>");
        yield return () => ("<template><td><dd>x", "<head@0> <template@1> <td@2> <dd@3> \"x\" <body@0>");
        yield return () => ("<template><td><br>x", "<head@0> <template@1> <td@2> <br@3> \"x\" <body@0>");
        yield return () => ("<template><td><svg>x", "<head@0> <template@1> <td@2> <svg@3/svg> \"x\" <body@0>");
        yield return () => ("<template><td><textarea>x", "<head@0> <template@1> <td@2> <textarea@3> \"x\" <body@0>");
        yield return () => ("<template><td><style>x", "<head@0> <template@1> <td@2> <style@3> \"x\" <body@0>");
        yield return () => ("<template><td><button>x", "<head@0> <template@1> <td@2> <button@3> \"x\" <body@0>");
        yield return () => ("<template><td><ruby>x", "<head@0> <template@1> <td@2> <ruby@3> \"x\" <body@0>");
        yield return () => ("<template><td><applet>x", "<head@0> <template@1> <td@2> <applet@3> \"x\" <body@0>");
        yield return () => ("<template><td><image>x", "<head@0> <template@1> <td@2> <img@3> \"x\" <body@0>");
        yield return () =>
            ("<template><caption><table>x", "<head@0> <template@1> <caption@2> \"x\" <table@3> <body@0>");
        yield return () =>
            ("<template><caption><td>x", "<head@0> <template@1> <caption@2> <tbody@2> <tr@3> <td@4> \"x\" <body@0>");
        yield return () =>
            ("<template><caption><tbody>x", "<head@0> <template@1> <caption@2> <tbody@2> \"x\" <body@0>");
        yield return () =>
            ("<template><caption><tfoot>x", "<head@0> <template@1> <caption@2> <tfoot@2> \"x\" <body@0>");
        yield return () =>
            ("<template><caption><colgroup>x", "<head@0> <template@1> <caption@2> <colgroup@2> \"x\" <body@0>");
        yield return () =>
            ("<template><caption><select>x", "<head@0> <template@1> <caption@2> <select@3> \"x\" <body@0>");
        yield return () =>
            ("<template><caption><optgroup>x", "<head@0> <template@1> <caption@2> <optgroup@3> \"x\" <body@0>");
        yield return () => ("<template><caption><form>x", "<head@0> <template@1> <caption@2> <form@3> \"x\" <body@0>");
        yield return () => ("<template><caption><div>x", "<head@0> <template@1> <caption@2> <div@3> \"x\" <body@0>");
        yield return () => ("<template><caption><b>x", "<head@0> <template@1> <caption@2> <b@3> \"x\" <body@0>");
        yield return () => ("<template><caption><body>x", "<head@0> <template@1> <caption@2> \"x\" <body@0>");
        yield return () => ("<template><caption><head>x", "<head@0> <template@1> <caption@2> \"x\" <body@0>");
        yield return () => ("<template><caption><dd>x", "<head@0> <template@1> <caption@2> <dd@3> \"x\" <body@0>");
        yield return () => ("<template><caption><br>x", "<head@0> <template@1> <caption@2> <br@3> \"x\" <body@0>");
        yield return () =>
            ("<template><caption><svg>x", "<head@0> <template@1> <caption@2> <svg@3/svg> \"x\" <body@0>");
        yield return () =>
            ("<template><caption><textarea>x", "<head@0> <template@1> <caption@2> <textarea@3> \"x\" <body@0>");
        yield return () =>
            ("<template><caption><style>x", "<head@0> <template@1> <caption@2> <style@3> \"x\" <body@0>");
        yield return () =>
            ("<template><caption><button>x", "<head@0> <template@1> <caption@2> <button@3> \"x\" <body@0>");
        yield return () => ("<template><caption><ruby>x", "<head@0> <template@1> <caption@2> <ruby@3> \"x\" <body@0>");
        yield return () =>
            ("<template><caption><applet>x", "<head@0> <template@1> <caption@2> <applet@3> \"x\" <body@0>");
        yield return () => ("<template><caption><image>x", "<head@0> <template@1> <caption@2> <img@3> \"x\" <body@0>");
        yield return () => ("<svg><table>x", "<head@0> <body@0> <svg@1/svg> \"x\" <table@1>");
        yield return () => ("<svg><td>x", "<head@0> <body@0> <svg@1/svg> <td@2/svg> \"x\"");
        yield return () => ("<svg><tbody>x", "<head@0> <body@0> <svg@1/svg> <tbody@2/svg> \"x\"");
        yield return () => ("<svg><tfoot>x", "<head@0> <body@0> <svg@1/svg> <tfoot@2/svg> \"x\"");
        yield return () => ("<svg><colgroup>x", "<head@0> <body@0> <svg@1/svg> <colgroup@2/svg> \"x\"");
        yield return () => ("<svg><select>x", "<head@0> <body@0> <svg@1/svg> <select@2/svg> \"x\"");
        yield return () => ("<svg><optgroup>x", "<head@0> <body@0> <svg@1/svg> <optgroup@2/svg> \"x\"");
        yield return () => ("<svg><form>x", "<head@0> <body@0> <svg@1/svg> <form@2/svg> \"x\"");
        yield return () => ("<svg><div>x", "<head@0> <body@0> <svg@1/svg> <div@1> \"x\"");
        yield return () => ("<svg><b>x", "<head@0> <body@0> <svg@1/svg> <b@1> \"x\"");
        yield return () => ("<svg><body>x", "<head@0> <body@0> <svg@1/svg> \"x\"");
        yield return () => ("<svg><head>x", "<head@0> <body@0> <svg@1/svg> \"x\"");
        yield return () => ("<svg><dd>x", "<head@0> <body@0> <svg@1/svg> <dd@1> \"x\"");
        yield return () => ("<svg><br>x", "<head@0> <body@0> <svg@1/svg> <br@1> \"x\"");
        yield return () => ("<svg><svg>x", "<head@0> <body@0> <svg@1/svg> <svg@2/svg> \"x\"");
        yield return () => ("<svg><textarea>x", "<head@0> <body@0> <svg@1/svg> <textarea@2/svg> \"x\"");
        yield return () => ("<svg><style>x", "<head@0> <body@0> <svg@1/svg> <style@2/svg> \"x\"");
        yield return () => ("<svg><button>x", "<head@0> <body@0> <svg@1/svg> <button@2/svg> \"x\"");
        yield return () => ("<svg><ruby>x", "<head@0> <body@0> <svg@1/svg> <ruby@1> \"x\"");
        yield return () => ("<svg><applet>x", "<head@0> <body@0> <svg@1/svg> <applet@2/svg> \"x\"");
        yield return () => ("<svg><image>x", "<head@0> <body@0> <svg@1/svg> <image@2/svg> \"x\"");
        yield return () =>
            ("<svg><foreignObject><table>x", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> \"x\" <table@3>");
        yield return () => ("<svg><foreignObject><td>x", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> \"x\"");
        yield return () =>
            ("<svg><foreignObject><tbody>x", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> \"x\"");
        yield return () =>
            ("<svg><foreignObject><tfoot>x", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> \"x\"");
        yield return () =>
            ("<svg><foreignObject><colgroup>x", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> \"x\"");
        yield return () =>
            ("<svg><foreignObject><select>x", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> <select@3> \"x\"");
        yield return () =>
            (
                "<svg><foreignObject><optgroup>x",
                "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> <optgroup@3> \"x\""
            );
        yield return () =>
            ("<svg><foreignObject><form>x", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> <form@3> \"x\"");
        yield return () =>
            ("<svg><foreignObject><div>x", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> <div@3> \"x\"");
        yield return () =>
            ("<svg><foreignObject><b>x", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> <b@3> \"x\"");
        yield return () => ("<svg><foreignObject><body>x", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> \"x\"");
        yield return () => ("<svg><foreignObject><head>x", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> \"x\"");
        yield return () =>
            ("<svg><foreignObject><dd>x", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> <dd@3> \"x\"");
        yield return () =>
            ("<svg><foreignObject><br>x", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> <br@3> \"x\"");
        yield return () =>
            ("<svg><foreignObject><svg>x", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> <svg@3/svg> \"x\"");
        yield return () =>
            (
                "<svg><foreignObject><textarea>x",
                "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> <textarea@3> \"x\""
            );
        yield return () =>
            ("<svg><foreignObject><style>x", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> <style@3> \"x\"");
        yield return () =>
            ("<svg><foreignObject><button>x", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> <button@3> \"x\"");
        yield return () =>
            ("<svg><foreignObject><ruby>x", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> <ruby@3> \"x\"");
        yield return () =>
            ("<svg><foreignObject><applet>x", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> <applet@3> \"x\"");
        yield return () =>
            ("<svg><foreignObject><image>x", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> <img@3> \"x\"");
        yield return () => ("<math><mi><table>x", "<head@0> <body@0> <math@1/math> <mi@2/math> \"x\" <table@3>");
        yield return () => ("<math><mi><td>x", "<head@0> <body@0> <math@1/math> <mi@2/math> \"x\"");
        yield return () => ("<math><mi><tbody>x", "<head@0> <body@0> <math@1/math> <mi@2/math> \"x\"");
        yield return () => ("<math><mi><tfoot>x", "<head@0> <body@0> <math@1/math> <mi@2/math> \"x\"");
        yield return () => ("<math><mi><colgroup>x", "<head@0> <body@0> <math@1/math> <mi@2/math> \"x\"");
        yield return () => ("<math><mi><select>x", "<head@0> <body@0> <math@1/math> <mi@2/math> <select@3> \"x\"");
        yield return () => ("<math><mi><optgroup>x", "<head@0> <body@0> <math@1/math> <mi@2/math> <optgroup@3> \"x\"");
        yield return () => ("<math><mi><form>x", "<head@0> <body@0> <math@1/math> <mi@2/math> <form@3> \"x\"");
        yield return () => ("<math><mi><div>x", "<head@0> <body@0> <math@1/math> <mi@2/math> <div@3> \"x\"");
        yield return () => ("<math><mi><b>x", "<head@0> <body@0> <math@1/math> <mi@2/math> <b@3> \"x\"");
        yield return () => ("<math><mi><body>x", "<head@0> <body@0> <math@1/math> <mi@2/math> \"x\"");
        yield return () => ("<math><mi><head>x", "<head@0> <body@0> <math@1/math> <mi@2/math> \"x\"");
        yield return () => ("<math><mi><dd>x", "<head@0> <body@0> <math@1/math> <mi@2/math> <dd@3> \"x\"");
        yield return () => ("<math><mi><br>x", "<head@0> <body@0> <math@1/math> <mi@2/math> <br@3> \"x\"");
        yield return () => ("<math><mi><svg>x", "<head@0> <body@0> <math@1/math> <mi@2/math> <svg@3/svg> \"x\"");
        yield return () => ("<math><mi><textarea>x", "<head@0> <body@0> <math@1/math> <mi@2/math> <textarea@3> \"x\"");
        yield return () => ("<math><mi><style>x", "<head@0> <body@0> <math@1/math> <mi@2/math> <style@3> \"x\"");
        yield return () => ("<math><mi><button>x", "<head@0> <body@0> <math@1/math> <mi@2/math> <button@3> \"x\"");
        yield return () => ("<math><mi><ruby>x", "<head@0> <body@0> <math@1/math> <mi@2/math> <ruby@3> \"x\"");
        yield return () => ("<math><mi><applet>x", "<head@0> <body@0> <math@1/math> <mi@2/math> <applet@3> \"x\"");
        yield return () => ("<math><mi><image>x", "<head@0> <body@0> <math@1/math> <mi@2/math> <img@3> \"x\"");
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><table>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> \"x\" <table@3>"
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><td>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> \"x\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><tbody>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> \"x\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><tfoot>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> \"x\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><colgroup>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> \"x\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><select>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> <select@3> \"x\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><optgroup>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> <optgroup@3> \"x\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><form>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> <form@3> \"x\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><div>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> <div@3> \"x\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><b>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> <b@3> \"x\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><body>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> \"x\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><head>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> \"x\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><dd>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> <dd@3> \"x\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><br>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> <br@3> \"x\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><svg>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> <svg@3/svg> \"x\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><textarea>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> <textarea@3> \"x\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><style>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> <style@3> \"x\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><button>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> <button@3> \"x\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><ruby>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> <ruby@3> \"x\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><applet>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> <applet@3> \"x\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><image>x",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> <img@3> \"x\""
            );
        yield return () => ("<a><table>x", "<head@0> <body@0> <a@1> \"x\" <table@2>");
        yield return () => ("<a><td>x", "<head@0> <body@0> <a@1> \"x\"");
        yield return () => ("<a><tbody>x", "<head@0> <body@0> <a@1> \"x\"");
        yield return () => ("<a><tfoot>x", "<head@0> <body@0> <a@1> \"x\"");
        yield return () => ("<a><colgroup>x", "<head@0> <body@0> <a@1> \"x\"");
        yield return () => ("<a><select>x", "<head@0> <body@0> <a@1> <select@2> \"x\"");
        yield return () => ("<a><optgroup>x", "<head@0> <body@0> <a@1> <optgroup@2> \"x\"");
        yield return () => ("<a><form>x", "<head@0> <body@0> <a@1> <form@2> \"x\"");
        yield return () => ("<a><div>x", "<head@0> <body@0> <a@1> <div@2> \"x\"");
        yield return () => ("<a><b>x", "<head@0> <body@0> <a@1> <b@2> \"x\"");
        yield return () => ("<a><body>x", "<head@0> <body@0> <a@1> \"x\"");
        yield return () => ("<a><head>x", "<head@0> <body@0> <a@1> \"x\"");
        yield return () => ("<a><dd>x", "<head@0> <body@0> <a@1> <dd@2> \"x\"");
        yield return () => ("<a><br>x", "<head@0> <body@0> <a@1> <br@2> \"x\"");
        yield return () => ("<a><svg>x", "<head@0> <body@0> <a@1> <svg@2/svg> \"x\"");
        yield return () => ("<a><textarea>x", "<head@0> <body@0> <a@1> <textarea@2> \"x\"");
        yield return () => ("<a><style>x", "<head@0> <body@0> <a@1> <style@2> \"x\"");
        yield return () => ("<a><button>x", "<head@0> <body@0> <a@1> <button@2> \"x\"");
        yield return () => ("<a><ruby>x", "<head@0> <body@0> <a@1> <ruby@2> \"x\"");
        yield return () => ("<a><applet>x", "<head@0> <body@0> <a@1> <applet@2> \"x\"");
        yield return () => ("<a><image>x", "<head@0> <body@0> <a@1> <img@2> \"x\"");
        yield return () => ("<b><p><table>x", "<head@0> <body@0> <b@1> <p@2> \"x\" <table@3>");
        yield return () => ("<b><p><td>x", "<head@0> <body@0> <b@1> <p@2> \"x\"");
        yield return () => ("<b><p><tbody>x", "<head@0> <body@0> <b@1> <p@2> \"x\"");
        yield return () => ("<b><p><tfoot>x", "<head@0> <body@0> <b@1> <p@2> \"x\"");
        yield return () => ("<b><p><colgroup>x", "<head@0> <body@0> <b@1> <p@2> \"x\"");
        yield return () => ("<b><p><select>x", "<head@0> <body@0> <b@1> <p@2> <select@3> \"x\"");
        yield return () => ("<b><p><optgroup>x", "<head@0> <body@0> <b@1> <p@2> <optgroup@3> \"x\"");
        yield return () => ("<b><p><form>x", "<head@0> <body@0> <b@1> <p@2> <form@2> \"x\"");
        yield return () => ("<b><p><div>x", "<head@0> <body@0> <b@1> <p@2> <div@2> \"x\"");
        yield return () => ("<b><p><b>x", "<head@0> <body@0> <b@1> <p@2> <b@3> \"x\"");
        yield return () => ("<b><p><body>x", "<head@0> <body@0> <b@1> <p@2> \"x\"");
        yield return () => ("<b><p><head>x", "<head@0> <body@0> <b@1> <p@2> \"x\"");
        yield return () => ("<b><p><dd>x", "<head@0> <body@0> <b@1> <p@2> <dd@2> \"x\"");
        yield return () => ("<b><p><br>x", "<head@0> <body@0> <b@1> <p@2> <br@3> \"x\"");
        yield return () => ("<b><p><svg>x", "<head@0> <body@0> <b@1> <p@2> <svg@3/svg> \"x\"");
        yield return () => ("<b><p><textarea>x", "<head@0> <body@0> <b@1> <p@2> <textarea@3> \"x\"");
        yield return () => ("<b><p><style>x", "<head@0> <body@0> <b@1> <p@2> <style@3> \"x\"");
        yield return () => ("<b><p><button>x", "<head@0> <body@0> <b@1> <p@2> <button@3> \"x\"");
        yield return () => ("<b><p><ruby>x", "<head@0> <body@0> <b@1> <p@2> <ruby@3> \"x\"");
        yield return () => ("<b><p><applet>x", "<head@0> <body@0> <b@1> <p@2> <applet@3> \"x\"");
        yield return () => ("<b><p><image>x", "<head@0> <body@0> <b@1> <p@2> <img@3> \"x\"");
        yield return () => ("<ruby><table>x", "<head@0> <body@0> <ruby@1> \"x\" <table@2>");
        yield return () => ("<ruby><td>x", "<head@0> <body@0> <ruby@1> \"x\"");
        yield return () => ("<ruby><tbody>x", "<head@0> <body@0> <ruby@1> \"x\"");
        yield return () => ("<ruby><tfoot>x", "<head@0> <body@0> <ruby@1> \"x\"");
        yield return () => ("<ruby><colgroup>x", "<head@0> <body@0> <ruby@1> \"x\"");
        yield return () => ("<ruby><select>x", "<head@0> <body@0> <ruby@1> <select@2> \"x\"");
        yield return () => ("<ruby><optgroup>x", "<head@0> <body@0> <ruby@1> <optgroup@2> \"x\"");
        yield return () => ("<ruby><form>x", "<head@0> <body@0> <ruby@1> <form@2> \"x\"");
        yield return () => ("<ruby><div>x", "<head@0> <body@0> <ruby@1> <div@2> \"x\"");
        yield return () => ("<ruby><b>x", "<head@0> <body@0> <ruby@1> <b@2> \"x\"");
        yield return () => ("<ruby><body>x", "<head@0> <body@0> <ruby@1> \"x\"");
        yield return () => ("<ruby><head>x", "<head@0> <body@0> <ruby@1> \"x\"");
        yield return () => ("<ruby><dd>x", "<head@0> <body@0> <ruby@1> <dd@2> \"x\"");
        yield return () => ("<ruby><br>x", "<head@0> <body@0> <ruby@1> <br@2> \"x\"");
        yield return () => ("<ruby><svg>x", "<head@0> <body@0> <ruby@1> <svg@2/svg> \"x\"");
        yield return () => ("<ruby><textarea>x", "<head@0> <body@0> <ruby@1> <textarea@2> \"x\"");
        yield return () => ("<ruby><style>x", "<head@0> <body@0> <ruby@1> <style@2> \"x\"");
        yield return () => ("<ruby><button>x", "<head@0> <body@0> <ruby@1> <button@2> \"x\"");
        yield return () => ("<ruby><ruby>x", "<head@0> <body@0> <ruby@1> <ruby@2> \"x\"");
        yield return () => ("<ruby><applet>x", "<head@0> <body@0> <ruby@1> <applet@2> \"x\"");
        yield return () => ("<ruby><image>x", "<head@0> <body@0> <ruby@1> <img@2> \"x\"");
        yield return () => ("<button><table>x", "<head@0> <body@0> <button@1> \"x\" <table@2>");
        yield return () => ("<button><td>x", "<head@0> <body@0> <button@1> \"x\"");
        yield return () => ("<button><tbody>x", "<head@0> <body@0> <button@1> \"x\"");
        yield return () => ("<button><tfoot>x", "<head@0> <body@0> <button@1> \"x\"");
        yield return () => ("<button><colgroup>x", "<head@0> <body@0> <button@1> \"x\"");
        yield return () => ("<button><select>x", "<head@0> <body@0> <button@1> <select@2> \"x\"");
        yield return () => ("<button><optgroup>x", "<head@0> <body@0> <button@1> <optgroup@2> \"x\"");
        yield return () => ("<button><form>x", "<head@0> <body@0> <button@1> <form@2> \"x\"");
        yield return () => ("<button><div>x", "<head@0> <body@0> <button@1> <div@2> \"x\"");
        yield return () => ("<button><b>x", "<head@0> <body@0> <button@1> <b@2> \"x\"");
        yield return () => ("<button><body>x", "<head@0> <body@0> <button@1> \"x\"");
        yield return () => ("<button><head>x", "<head@0> <body@0> <button@1> \"x\"");
        yield return () => ("<button><dd>x", "<head@0> <body@0> <button@1> <dd@2> \"x\"");
        yield return () => ("<button><br>x", "<head@0> <body@0> <button@1> <br@2> \"x\"");
        yield return () => ("<button><svg>x", "<head@0> <body@0> <button@1> <svg@2/svg> \"x\"");
        yield return () => ("<button><textarea>x", "<head@0> <body@0> <button@1> <textarea@2> \"x\"");
        yield return () => ("<button><style>x", "<head@0> <body@0> <button@1> <style@2> \"x\"");
        yield return () => ("<button><button>x", "<head@0> <body@0> <button@1> <button@1> \"x\"");
        yield return () => ("<button><ruby>x", "<head@0> <body@0> <button@1> <ruby@2> \"x\"");
        yield return () => ("<button><applet>x", "<head@0> <body@0> <button@1> <applet@2> \"x\"");
        yield return () => ("<button><image>x", "<head@0> <body@0> <button@1> <img@2> \"x\"");
        yield return () => ("<p><table>x", "<head@0> <body@0> <p@1> \"x\" <table@2>");
        yield return () => ("<p><td>x", "<head@0> <body@0> <p@1> \"x\"");
        yield return () => ("<p><tbody>x", "<head@0> <body@0> <p@1> \"x\"");
        yield return () => ("<p><tfoot>x", "<head@0> <body@0> <p@1> \"x\"");
        yield return () => ("<p><colgroup>x", "<head@0> <body@0> <p@1> \"x\"");
        yield return () => ("<p><select>x", "<head@0> <body@0> <p@1> <select@2> \"x\"");
        yield return () => ("<p><optgroup>x", "<head@0> <body@0> <p@1> <optgroup@2> \"x\"");
        yield return () => ("<p><form>x", "<head@0> <body@0> <p@1> <form@1> \"x\"");
        yield return () => ("<p><div>x", "<head@0> <body@0> <p@1> <div@1> \"x\"");
        yield return () => ("<p><b>x", "<head@0> <body@0> <p@1> <b@2> \"x\"");
        yield return () => ("<p><body>x", "<head@0> <body@0> <p@1> \"x\"");
        yield return () => ("<p><head>x", "<head@0> <body@0> <p@1> \"x\"");
        yield return () => ("<p><dd>x", "<head@0> <body@0> <p@1> <dd@1> \"x\"");
        yield return () => ("<p><br>x", "<head@0> <body@0> <p@1> <br@2> \"x\"");
        yield return () => ("<p><svg>x", "<head@0> <body@0> <p@1> <svg@2/svg> \"x\"");
        yield return () => ("<p><textarea>x", "<head@0> <body@0> <p@1> <textarea@2> \"x\"");
        yield return () => ("<p><style>x", "<head@0> <body@0> <p@1> <style@2> \"x\"");
        yield return () => ("<p><button>x", "<head@0> <body@0> <p@1> <button@2> \"x\"");
        yield return () => ("<p><ruby>x", "<head@0> <body@0> <p@1> <ruby@2> \"x\"");
        yield return () => ("<p><applet>x", "<head@0> <body@0> <p@1> <applet@2> \"x\"");
        yield return () => ("<p><image>x", "<head@0> <body@0> <p@1> <img@2> \"x\"");
        yield return () => ("<dl><dd><table>x", "<head@0> <body@0> <dl@1> <dd@2> \"x\" <table@3>");
        yield return () => ("<dl><dd><td>x", "<head@0> <body@0> <dl@1> <dd@2> \"x\"");
        yield return () => ("<dl><dd><tbody>x", "<head@0> <body@0> <dl@1> <dd@2> \"x\"");
        yield return () => ("<dl><dd><tfoot>x", "<head@0> <body@0> <dl@1> <dd@2> \"x\"");
        yield return () => ("<dl><dd><colgroup>x", "<head@0> <body@0> <dl@1> <dd@2> \"x\"");
        yield return () => ("<dl><dd><select>x", "<head@0> <body@0> <dl@1> <dd@2> <select@3> \"x\"");
        yield return () => ("<dl><dd><optgroup>x", "<head@0> <body@0> <dl@1> <dd@2> <optgroup@3> \"x\"");
        yield return () => ("<dl><dd><form>x", "<head@0> <body@0> <dl@1> <dd@2> <form@3> \"x\"");
        yield return () => ("<dl><dd><div>x", "<head@0> <body@0> <dl@1> <dd@2> <div@3> \"x\"");
        yield return () => ("<dl><dd><b>x", "<head@0> <body@0> <dl@1> <dd@2> <b@3> \"x\"");
        yield return () => ("<dl><dd><body>x", "<head@0> <body@0> <dl@1> <dd@2> \"x\"");
        yield return () => ("<dl><dd><head>x", "<head@0> <body@0> <dl@1> <dd@2> \"x\"");
        yield return () => ("<dl><dd><dd>x", "<head@0> <body@0> <dl@1> <dd@2> <dd@2> \"x\"");
        yield return () => ("<dl><dd><br>x", "<head@0> <body@0> <dl@1> <dd@2> <br@3> \"x\"");
        yield return () => ("<dl><dd><svg>x", "<head@0> <body@0> <dl@1> <dd@2> <svg@3/svg> \"x\"");
        yield return () => ("<dl><dd><textarea>x", "<head@0> <body@0> <dl@1> <dd@2> <textarea@3> \"x\"");
        yield return () => ("<dl><dd><style>x", "<head@0> <body@0> <dl@1> <dd@2> <style@3> \"x\"");
        yield return () => ("<dl><dd><button>x", "<head@0> <body@0> <dl@1> <dd@2> <button@3> \"x\"");
        yield return () => ("<dl><dd><ruby>x", "<head@0> <body@0> <dl@1> <dd@2> <ruby@3> \"x\"");
        yield return () => ("<dl><dd><applet>x", "<head@0> <body@0> <dl@1> <dd@2> <applet@3> \"x\"");
        yield return () => ("<dl><dd><image>x", "<head@0> <body@0> <dl@1> <dd@2> <img@3> \"x\"");
        yield return () => ("<ul><li><table>x", "<head@0> <body@0> <ul@1> <li@2> \"x\" <table@3>");
        yield return () => ("<ul><li><td>x", "<head@0> <body@0> <ul@1> <li@2> \"x\"");
        yield return () => ("<ul><li><tbody>x", "<head@0> <body@0> <ul@1> <li@2> \"x\"");
        yield return () => ("<ul><li><tfoot>x", "<head@0> <body@0> <ul@1> <li@2> \"x\"");
        yield return () => ("<ul><li><colgroup>x", "<head@0> <body@0> <ul@1> <li@2> \"x\"");
        yield return () => ("<ul><li><select>x", "<head@0> <body@0> <ul@1> <li@2> <select@3> \"x\"");
        yield return () => ("<ul><li><optgroup>x", "<head@0> <body@0> <ul@1> <li@2> <optgroup@3> \"x\"");
        yield return () => ("<ul><li><form>x", "<head@0> <body@0> <ul@1> <li@2> <form@3> \"x\"");
        yield return () => ("<ul><li><div>x", "<head@0> <body@0> <ul@1> <li@2> <div@3> \"x\"");
        yield return () => ("<ul><li><b>x", "<head@0> <body@0> <ul@1> <li@2> <b@3> \"x\"");
        yield return () => ("<ul><li><body>x", "<head@0> <body@0> <ul@1> <li@2> \"x\"");
        yield return () => ("<ul><li><head>x", "<head@0> <body@0> <ul@1> <li@2> \"x\"");
        yield return () => ("<ul><li><dd>x", "<head@0> <body@0> <ul@1> <li@2> <dd@3> \"x\"");
        yield return () => ("<ul><li><br>x", "<head@0> <body@0> <ul@1> <li@2> <br@3> \"x\"");
        yield return () => ("<ul><li><svg>x", "<head@0> <body@0> <ul@1> <li@2> <svg@3/svg> \"x\"");
        yield return () => ("<ul><li><textarea>x", "<head@0> <body@0> <ul@1> <li@2> <textarea@3> \"x\"");
        yield return () => ("<ul><li><style>x", "<head@0> <body@0> <ul@1> <li@2> <style@3> \"x\"");
        yield return () => ("<ul><li><button>x", "<head@0> <body@0> <ul@1> <li@2> <button@3> \"x\"");
        yield return () => ("<ul><li><ruby>x", "<head@0> <body@0> <ul@1> <li@2> <ruby@3> \"x\"");
        yield return () => ("<ul><li><applet>x", "<head@0> <body@0> <ul@1> <li@2> <applet@3> \"x\"");
        yield return () => ("<ul><li><image>x", "<head@0> <body@0> <ul@1> <li@2> <img@3> \"x\"");
        yield return () => ("<h1><table>x", "<head@0> <body@0> <h1@1> \"x\" <table@2>");
        yield return () => ("<h1><td>x", "<head@0> <body@0> <h1@1> \"x\"");
        yield return () => ("<h1><tbody>x", "<head@0> <body@0> <h1@1> \"x\"");
        yield return () => ("<h1><tfoot>x", "<head@0> <body@0> <h1@1> \"x\"");
        yield return () => ("<h1><colgroup>x", "<head@0> <body@0> <h1@1> \"x\"");
        yield return () => ("<h1><select>x", "<head@0> <body@0> <h1@1> <select@2> \"x\"");
        yield return () => ("<h1><optgroup>x", "<head@0> <body@0> <h1@1> <optgroup@2> \"x\"");
        yield return () => ("<h1><form>x", "<head@0> <body@0> <h1@1> <form@2> \"x\"");
        yield return () => ("<h1><div>x", "<head@0> <body@0> <h1@1> <div@2> \"x\"");
        yield return () => ("<h1><b>x", "<head@0> <body@0> <h1@1> <b@2> \"x\"");
        yield return () => ("<h1><body>x", "<head@0> <body@0> <h1@1> \"x\"");
        yield return () => ("<h1><head>x", "<head@0> <body@0> <h1@1> \"x\"");
        yield return () => ("<h1><dd>x", "<head@0> <body@0> <h1@1> <dd@2> \"x\"");
        yield return () => ("<h1><br>x", "<head@0> <body@0> <h1@1> <br@2> \"x\"");
        yield return () => ("<h1><svg>x", "<head@0> <body@0> <h1@1> <svg@2/svg> \"x\"");
        yield return () => ("<h1><textarea>x", "<head@0> <body@0> <h1@1> <textarea@2> \"x\"");
        yield return () => ("<h1><style>x", "<head@0> <body@0> <h1@1> <style@2> \"x\"");
        yield return () => ("<h1><button>x", "<head@0> <body@0> <h1@1> <button@2> \"x\"");
        yield return () => ("<h1><ruby>x", "<head@0> <body@0> <h1@1> <ruby@2> \"x\"");
        yield return () => ("<h1><applet>x", "<head@0> <body@0> <h1@1> <applet@2> \"x\"");
        yield return () => ("<h1><image>x", "<head@0> <body@0> <h1@1> <img@2> \"x\"");
        yield return () => ("<form><table>x", "<head@0> <body@0> <form@1> \"x\" <table@2>");
        yield return () => ("<form><td>x", "<head@0> <body@0> <form@1> \"x\"");
        yield return () => ("<form><tbody>x", "<head@0> <body@0> <form@1> \"x\"");
        yield return () => ("<form><tfoot>x", "<head@0> <body@0> <form@1> \"x\"");
        yield return () => ("<form><colgroup>x", "<head@0> <body@0> <form@1> \"x\"");
        yield return () => ("<form><select>x", "<head@0> <body@0> <form@1> <select@2> \"x\"");
        yield return () => ("<form><optgroup>x", "<head@0> <body@0> <form@1> <optgroup@2> \"x\"");
        yield return () => ("<form><form>x", "<head@0> <body@0> <form@1> \"x\"");
        yield return () => ("<form><div>x", "<head@0> <body@0> <form@1> <div@2> \"x\"");
        yield return () => ("<form><b>x", "<head@0> <body@0> <form@1> <b@2> \"x\"");
        yield return () => ("<form><body>x", "<head@0> <body@0> <form@1> \"x\"");
        yield return () => ("<form><head>x", "<head@0> <body@0> <form@1> \"x\"");
        yield return () => ("<form><dd>x", "<head@0> <body@0> <form@1> <dd@2> \"x\"");
        yield return () => ("<form><br>x", "<head@0> <body@0> <form@1> <br@2> \"x\"");
        yield return () => ("<form><svg>x", "<head@0> <body@0> <form@1> <svg@2/svg> \"x\"");
        yield return () => ("<form><textarea>x", "<head@0> <body@0> <form@1> <textarea@2> \"x\"");
        yield return () => ("<form><style>x", "<head@0> <body@0> <form@1> <style@2> \"x\"");
        yield return () => ("<form><button>x", "<head@0> <body@0> <form@1> <button@2> \"x\"");
        yield return () => ("<form><ruby>x", "<head@0> <body@0> <form@1> <ruby@2> \"x\"");
        yield return () => ("<form><applet>x", "<head@0> <body@0> <form@1> <applet@2> \"x\"");
        yield return () => ("<form><image>x", "<head@0> <body@0> <form@1> <img@2> \"x\"");
        yield return () => ("<table><form><table>x", "<head@0> <body@0> <table@1> <form@2> \"x\" <table@1>");
        yield return () => ("<table><form><td>x", "<head@0> <body@0> <table@1> <form@2> <tbody@2> <tr@3> <td@4> \"x\"");
        yield return () => ("<table><form><tbody>x", "<head@0> <body@0> \"x\" <table@1> <form@2> <tbody@2>");
        yield return () => ("<table><form><tfoot>x", "<head@0> <body@0> \"x\" <table@1> <form@2> <tfoot@2>");
        yield return () => ("<table><form><colgroup>x", "<head@0> <body@0> \"x\" <table@1> <form@2> <colgroup@2>");
        yield return () => ("<table><form><select>x", "<head@0> <body@0> <select@1> \"x\" <table@1> <form@2>");
        yield return () => ("<table><form><optgroup>x", "<head@0> <body@0> <optgroup@1> \"x\" <table@1> <form@2>");
        yield return () => ("<table><form><form>x", "<head@0> <body@0> \"x\" <table@1> <form@2>");
        yield return () => ("<table><form><div>x", "<head@0> <body@0> <div@1> \"x\" <table@1> <form@2>");
        yield return () => ("<table><form><b>x", "<head@0> <body@0> <b@1> \"x\" <table@1> <form@2>");
        yield return () => ("<table><form><body>x", "<head@0> <body@0> \"x\" <table@1> <form@2>");
        yield return () => ("<table><form><head>x", "<head@0> <body@0> \"x\" <table@1> <form@2>");
        yield return () => ("<table><form><dd>x", "<head@0> <body@0> <dd@1> \"x\" <table@1> <form@2>");
        yield return () => ("<table><form><br>x", "<head@0> <body@0> <br@1> \"x\" <table@1> <form@2>");
        yield return () => ("<table><form><svg>x", "<head@0> <body@0> <svg@1/svg> \"x\" <table@1> <form@2>");
        yield return () => ("<table><form><textarea>x", "<head@0> <body@0> <textarea@1> \"x\" <table@1> <form@2>");
        yield return () => ("<table><form><style>x", "<head@0> <body@0> <table@1> <form@2> <style@2> \"x\"");
        yield return () => ("<table><form><button>x", "<head@0> <body@0> <button@1> \"x\" <table@1> <form@2>");
        yield return () => ("<table><form><ruby>x", "<head@0> <body@0> <ruby@1> \"x\" <table@1> <form@2>");
        yield return () => ("<table><form><applet>x", "<head@0> <body@0> <applet@1> \"x\" <table@1> <form@2>");
        yield return () => ("<table><form><image>x", "<head@0> <body@0> <img@1> \"x\" <table@1> <form@2>");
        yield return () => ("<table>text", "<head@0> <body@0> \"text\" <table@1>");
        yield return () => ("<table><!DOCTYPE html>t", "<head@0> <body@0> \"t\" <table@1>");
        yield return () =>
            (
                "<table><caption><input type=hidden>t",
                "<head@0> <body@0> <table@1> <caption@2> <input@3[type=hidden]> \"t\""
            );
        yield return () => ("<table><colgroup><!--c-->t", "<head@0> <body@0> \"t\" <table@1> <colgroup@2> <!--c-->");
        yield return () => ("<table><tbody> ", "<head@0> <body@0> <table@1> <tbody@2> \" \"");
        yield return () => ("<table><tr>text", "<head@0> <body@0> \"text\" <table@1> <tbody@2> <tr@3>");
        yield return () => ("<table><tr><!DOCTYPE html>t", "<head@0> <body@0> \"t\" <table@1> <tbody@2> <tr@3>");
        yield return () =>
            (
                "<table><tr><td><input type=hidden>t",
                "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> <input@5[type=hidden]> \"t\""
            );
        yield return () =>
            ("<table><thead><tr><th><!--c-->t", "<head@0> <body@0> <table@1> <thead@2> <tr@3> <th@4> <!--c--> \"t\"");
        yield return () => ("<select> ", "<head@0> <body@0> <select@1> \" \"");
        yield return () => ("<select><option>text", "<head@0> <body@0> <select@1> <option@2> \"text\"");
        yield return () => ("<select><option><!DOCTYPE html>t", "<head@0> <body@0> <select@1> <option@2> \"t\"");
        yield return () =>
            (
                "<select><optgroup><option><input type=hidden>t",
                "<head@0> <body@0> <select@1> <optgroup@2> <option@3> <input@1[type=hidden]> \"t\""
            );
        yield return () => ("<template>text", "<head@0> <template@1> \"text\" <body@0>");
        yield return () => ("<template><!DOCTYPE html>t", "<head@0> <template@1> \"t\" <body@0>");
        yield return () =>
            (
                "<template><tr><input type=hidden>t",
                "<head@0> <template@1> <tr@2> <input@3[type=hidden]> \"t\" <body@0>"
            );
        yield return () => ("<template><col><!--c-->t", "<head@0> <template@1> <col@2> <!--c--> <body@0>");
        yield return () => ("<template><td> ", "<head@0> <template@1> <td@2> \" \" <body@0>");
        yield return () => ("<template><caption>text", "<head@0> <template@1> <caption@2> \"text\" <body@0>");
        yield return () => ("<template><caption><!DOCTYPE html>t", "<head@0> <template@1> <caption@2> \"t\" <body@0>");
        yield return () =>
            ("<svg><input type=hidden>t", "<head@0> <body@0> <svg@1/svg> <input@2/svg[type=hidden]> \"t\"");
        yield return () =>
            ("<svg><foreignObject><!--c-->t", "<head@0> <body@0> <svg@1/svg> <foreignObject@2/svg> <!--c--> \"t\"");
        yield return () => ("<math><mi> ", "<head@0> <body@0> <math@1/math> <mi@2/math> \" \"");
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\">text",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> \"text\""
            );
        yield return () =>
            (
                "<math><annotation-xml encoding=\"text/html\"><!DOCTYPE html>t",
                "<head@0> <body@0> <math@1/math> <annotation-xml@2/math[encoding=text/html]> \"t\""
            );
        yield return () => ("<a><input type=hidden>t", "<head@0> <body@0> <a@1> <input@2[type=hidden]> \"t\"");
        yield return () => ("<b><p><!--c-->t", "<head@0> <body@0> <b@1> <p@2> <!--c--> \"t\"");
        yield return () => ("<ruby> ", "<head@0> <body@0> <ruby@1> \" \"");
        yield return () => ("<button>text", "<head@0> <body@0> <button@1> \"text\"");
        yield return () => ("<button><!DOCTYPE html>t", "<head@0> <body@0> <button@1> \"t\"");
        yield return () => ("<p><input type=hidden>t", "<head@0> <body@0> <p@1> <input@2[type=hidden]> \"t\"");
        yield return () => ("<dl><dd><!--c-->t", "<head@0> <body@0> <dl@1> <dd@2> <!--c--> \"t\"");
        yield return () => ("<ul><li> ", "<head@0> <body@0> <ul@1> <li@2> \" \"");
        yield return () => ("<h1>text", "<head@0> <body@0> <h1@1> \"text\"");
        yield return () => ("<h1><!DOCTYPE html>t", "<head@0> <body@0> <h1@1> \"t\"");
        yield return () => ("<form><input type=hidden>t", "<head@0> <body@0> <form@1> <input@2[type=hidden]> \"t\"");
        yield return () => ("<table><form><!--c-->t", "<head@0> <body@0> \"t\" <table@1> <form@2> <!--c-->");
        yield return () => ("<", "<head@0> <body@0> \"<\"");
        yield return () => ("<!DOC", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE htm", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE html PU", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE html PUBLIC", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE html PUBLIC \"-/", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE html PUBLIC \"-//W3C", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE html PUBLIC \"-//W3C//DT", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE html PUBLIC \"-//W3C//DTD HT", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01/", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\"", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><ht", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a", "<head@0> <body@0>");
        yield return () =>
            ("<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><", "<head@0> <body@0> \"<\"");
        yield return () =>
            ("<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head", "<head@0> <body@0>");
        yield return () =>
            ("<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><ti", "<head@0> <body@0>");
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>",
                "<head@0> <title@1> <body@0>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&am",
                "<head@0> <title@1> \"t&am\" <body@0>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</",
                "<head@0> <title@1> \"t&</\" <body@0>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</titl",
                "<head@0> <title@1> \"t&</titl\" <body@0>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></",
                "<head@0> <title@1> \"t&\" <body@0> \"</\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head",
                "<head@0> <title@1> \"t&\" <body@0>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><bo",
                "<head@0> <title@1> \"t&\" <body@0>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c",
                "<head@0> <title@1> \"t&\" <body@0>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d'",
                "<head@0> <title@1> \"t&\" <body@0>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"",
                "<head@0> <title@1> \"t&\" <body@0>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&co",
                "<head@0> <title@1> \"t&\" <body@0>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\"",
                "<head@0> <title@1> \"t&\" <body@0>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> \"<\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c-->"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> \"<\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg>",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![C",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> <!--[C-->"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> <!--[CDATA-->"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z]]\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><pa",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/>",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></sv",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg>"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"x&#\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xA&\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&#x42",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xAB\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&#x42;&lt",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xAB<\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&#x42;&lt<![C",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xAB<\" <!--[C-->"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&#x42;&lt<![CDATA",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xAB<\" <!--[CDATA-->"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&#x42;&lt<![CDATA[y]]",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xAB<\" <!--[CDATA[y]]-->"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&#x42;&lt<![CDATA[y]]></p",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xAB<\" <!--[CDATA[y]]-->"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&#x42;&lt<![CDATA[y]]></p><sc",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xAB<\" <!--[CDATA[y]]-->"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&#x42;&lt<![CDATA[y]]></p><script",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xAB<\" <!--[CDATA[y]]-->"
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&#x42;&lt<![CDATA[y]]></p><script>a</",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xAB<\" <!--[CDATA[y]]--> <script@1> \"a</\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&#x42;&lt<![CDATA[y]]></p><script>a</scri",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xAB<\" <!--[CDATA[y]]--> <script@1> \"a</scri\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&#x42;&lt<![CDATA[y]]></p><script>a</script><",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xAB<\" <!--[CDATA[y]]--> <script@1> \"a\" \"<\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&#x42;&lt<![CDATA[y]]></p><script>a</script><text",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xAB<\" <!--[CDATA[y]]--> <script@1> \"a\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&#x42;&lt<![CDATA[y]]></p><script>a</script><textarea",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xAB<\" <!--[CDATA[y]]--> <script@1> \"a\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&#x42;&lt<![CDATA[y]]></p><script>a</script><textarea>q</",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xAB<\" <!--[CDATA[y]]--> <script@1> \"a\" <textarea@1> \"q</\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&#x42;&lt<![CDATA[y]]></p><script>a</script><textarea>q</text",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xAB<\" <!--[CDATA[y]]--> <script@1> \"a\" <textarea@1> \"q</text\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&#x42;&lt<![CDATA[y]]></p><script>a</script><textarea>q</textarea",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xAB<\" <!--[CDATA[y]]--> <script@1> \"a\" <textarea@1> \"q</textarea\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&#x42;&lt<![CDATA[y]]></p><script>a</script><textarea>q</textarea></b",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xAB<\" <!--[CDATA[y]]--> <script@1> \"a\" <textarea@1> \"q\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&#x42;&lt<![CDATA[y]]></p><script>a</script><textarea>q</textarea></body>",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xAB<\" <!--[CDATA[y]]--> <script@1> \"a\" <textarea@1> \"q\""
            );
        yield return () =>
            (
                "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"x\"><html a=b><head><title>t&amp;</title></head><body c='d' e=\"f&copy;\" g><!--c--><svg><![CDATA[z]]><path/></svg><p>x&#65;&#x42;&lt<![CDATA[y]]></p><script>a</script><textarea>q</textarea></body></ht",
                "<head@0> <title@1> \"t&\" <body@0[c=d,e=f\u00a9,g=]> <!--c--> <svg@1/svg> \"z\" <path@2/svg> <p@1> \"xAB<\" <!--[CDATA[y]]--> <script@1> \"a\" <textarea@1> \"q\""
            );
        yield return () => ("<a b=\"c", "<head@0> <body@0>");
        yield return () => ("<a", "<head@0> <body@0>");
        yield return () => ("</a ", "<head@0> <body@0>");
        yield return () => ("<!--", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE html PUBLIC \"a", "<head@0> <body@0>");
        yield return () => ("<!DOCTYPE html bogus>", "<head@0> <body@0>");
        yield return () => ("&#", "<head@0> <body@0> \"&#\"");
        yield return () => ("&amp", "<head@0> <body@0> \"&\"");
        yield return () => ("<p a=&amp", "<head@0> <body@0>");
        yield return () => ("<svg><![CDATA[a", "<head@0> <body@0> <svg@1/svg> \"a\"");
        yield return () => ("<script></scri", "<head@0> <script@1> \"</scri\" <body@0>");
        yield return () => ("<textarea></textarea", "<head@0> <body@0> <textarea@1> \"</textarea\"");
        yield return () => ("<p / >", "<head@0> <body@0> <p@1>");
        yield return () => ("<a b=c=d>", "<head@0> <body@0> <a@1[b=c=d]>");
        yield return () => ("<!-- <!-- -->", "<head@0> <body@0>");
        yield return () => ("<?xml version=1.0?>", "<head@0> <body@0>");
        yield return () => ("<textarea>\nx</textarea>", "<head@0> <body@0> <textarea@1> \"x\"");
        yield return () =>
            (
                "<!--c--><div> <svg></a><select></nobr><b><b>x<em></s>",
                "<head@0> <body@0> <div@1> \" \" <svg@2/svg> <select@3/svg> <b@2> <b@3> \"x\" <em@4>"
            );
        yield return () =>
            (
                "<b> </blockquote><b><blockquote k=1></h1></b><b><ul><u>",
                "<head@0> <body@0> <b@1> \" \" <b@2> <blockquote@2[k=1]> <b@3> <b@3> <ul@4> <u@5>"
            );
        yield return () =>
            (
                "</td></b></colgroup><b k=0><em k=0></ul><u><tr></table>",
                "<head@0> <body@0> <b@1[k=0]> <em@2[k=0]> <u@3>"
            );
        yield return () =>
            (
                "<big></select> <pre></center></pre></em><font><i></table></code></a><i k=1></u>",
                "<head@0> <body@0> <big@1> \" \" <pre@2> <font@2> <i@3> <i@4[k=1]>"
            );
        yield return () => ("<!--c--></i><i>x<pre k=0>x</s>", "<head@0> <body@0> <i@1> \"x\" <pre@2[k=0]> \"x\"");
        yield return () => ("</b></th></b><h1><b><ul>", "<head@0> <body@0> <h1@1> <b@2> <ul@3>");
        yield return () =>
            (
                "<table>y</strong></s><div><s></b>a=1<b><div></b></b></b></body>",
                "<head@0> <body@0> \"y\" <div@1> <s@2> \"a=1\" <b@3> <div@3> <b@4> <table@1>"
            );
        yield return () => ("</option></object><!--c--></hr><strong>", "<head@0> <body@0> <strong@1>");
        yield return () =>
            (
                "<font> <img>x</pre>x</li><ruby k=0><em></caption></tr>",
                "<head@0> <body@0> <font@1> \" \" <img@2> \"xx\" <ruby@2[k=0]> <em@3>"
            );
        yield return () =>
            (
                "y</title><b><h1><p k=0><ul><b><b></blockquote>y<b></td><b>",
                "<head@0> <body@0> \"y\" <b@1> <h1@2> <p@3[k=0]> <ul@3> <b@4> <b@5> \"y\" <b@6> <b@7>"
            );
        yield return () => ("<table><b></pre></hr><b>a=1<b>", "<head@0> <body@0> <b@1> <b@2> \"a=1\" <b@3> <table@1>");
        yield return () =>
            ("a=1</b>a=1<b><div></html></b>a=1", "<head@0> <body@0> \"a=1a=1\" <b@1> <div@1> <b@2> \"a=1\"");
        yield return () => ("</caption></table>x ", "<head@0> <body@0> \"x \"");
        yield return () =>
            (
                "<u><template><u></p><big></b><body></b><em><p></option><em></td></b>",
                "<head@0> <body@0> <u@1> <template@2> <u@3> <p@4> <big@4> <em@5> <p@6> <em@7>"
            );
        yield return () =>
            (
                "<li></blockquote><b><caption></em></h1></nobr>a=1<h1>x</b></h1></h1></b><p k=1>",
                "<head@0> <body@0> <li@1> <b@2> \"a=1\" <h1@2> <b@3> \"x\" <p@2[k=1]>"
            );
        yield return () => ("<p><b><big k=1><ul></strong>", "<head@0> <body@0> <p@1> <b@2> <big@3[k=1]> <ul@1>");
        yield return () =>
            (
                "a=1<strong><template><nobr><s></h1></i><b><svg><b> <p></nobr><u>",
                "<head@0> <body@0> \"a=1\" <strong@1> <template@2> <nobr@3> <s@4> <b@5> <svg@6/svg> <b@6> \" \" <s@3> <b@4> <b@5> <p@6> <nobr@7> <u@7>"
            );
        yield return () => ("<input></b><s></font></nobr></big><a>", "<head@0> <body@0> <input@1> <s@1> <a@2>");
        yield return () => ("</i></input></h1></i>", "<head@0> <body@0>");
        yield return () =>
            (
                "</blockquote></td></b><li></i><b></b></tr>y <b></b></ul><b>",
                "<head@0> <body@0> <li@1> <b@2> \"y \" <b@2> <b@2>"
            );
        yield return () =>
            ("<u><b></a><caption></strong>a=1<pre><b k=1>", "<head@0> <body@0> <u@1> <b@2> \"a=1\" <pre@3> <b@4[k=1]>");
        yield return () =>
            (
                "a=1</a></font><tbody></td><code k=1><b><rt></p><colgroup>",
                "<head@0> <body@0> \"a=1\" <code@1[k=1]> <b@2> <rt@3> <p@4>"
            );
        yield return () =>
            (
                "<p></font><font></ul><b>x<button></ul></s><b><u><pre></b><s></a>",
                "<head@0> <body@0> <p@1> <font@2> <b@3> \"x\" <button@4> <b@5> <u@6> <u@5> <pre@6> <b@7> <s@7>"
            );
        yield return () => ("<tr><b><b></div>", "<head@0> <body@0> <b@1> <b@2>");
        yield return () =>
            (
                "<nobr></tbody></nobr>y</i><img></strong></b>y<big> </applet><h1>y</p>",
                "<head@0> <body@0> <nobr@1> \"y\" <img@1> \"y\" <big@1> \" \" <h1@2> \"y\" <p@3>"
            );
        yield return () =>
            (
                "y<table><blockquote></hr><font></b><code><h1><dd>",
                "<head@0> <body@0> \"y\" <blockquote@1> <font@2> <code@3> <h1@4> <dd@5> <table@1>"
            );
        yield return () =>
            (
                "<big k=1></h1><p></template></col>ya=1<div></body><a><center><ul><!--c--><b>",
                "<head@0> <body@0> <big@1[k=1]> <p@2> \"ya=1\" <div@2> <a@3> <center@4> <ul@5> <!--c--> <b@6>"
            );
        yield return () =>
            (
                "<b><h1><nobr><em></table></s><i></blockquote></input>",
                "<head@0> <body@0> <b@1> <h1@2> <nobr@3> <em@4> <i@5>"
            );
        yield return () => ("y<blockquote><b><strong>", "<head@0> <body@0> \"y\" <blockquote@1> <b@2> <strong@3>");
        yield return () => ("</table></b></nobr><b k=1></i><!--c--></nobr>", "<head@0> <body@0> <b@1[k=1]> <!--c-->");
        yield return () =>
            (
                " </b>y<big><!--c--></applet></head><td></s><font></table><b>x</tr>",
                "<head@0> <body@0> \"y\" <big@1> <!--c--> <font@2> <b@3> \"x\""
            );
        yield return () =>
            (
                "<b><b></nobr><form><tr></strong><b><b><!--c--><applet>a=1a=1</big></tbody><code><nobr><ul>",
                "<head@0> <body@0> <b@1> <b@2> <form@3> <b@4> <b@5> <!--c--> <applet@6> \"a=1a=1\" <code@7> <nobr@8> <ul@9>"
            );
        yield return () =>
            ("</strong><u k=0><big></ul><td>a=1</s>x</b>", "<head@0> <body@0> <u@1[k=0]> <big@2> \"a=1x\"");
        yield return () =>
            (
                "a=1</b><font><em>a=1</td></a><i><b></b></template><u><b></i><b>",
                "<head@0> <body@0> \"a=1\" <font@1> <em@2> \"a=1\" <i@3> <b@4> <u@4> <b@5> <u@3> <b@4> <b@5>"
            );
        yield return () =>
            ("</blockquote><strong><strong><!--c--><i>", "<head@0> <body@0> <strong@1> <strong@2> <!--c--> <i@3>");
        yield return () => ("</b>x<pre><em k=0>a=1", "<head@0> <body@0> \"x\" <pre@1> <em@2[k=0]> \"a=1\"");
        yield return () =>
            (
                "<blockquote><strong></body> <nobr><h1></dt></td><b><b><table k=0><b k=1></em><strong>a=1",
                "<head@0> <body@0> <blockquote@1> <strong@2> \" \" <nobr@3> <h1@4> <b@5> <b@6> <b@7[k=1]> <strong@8> \"a=1\" <table@7[k=0]>"
            );
        yield return () =>
            (
                "<option> <select><button></b></h1><big><tr></s><big k=1>",
                "<head@0> <body@0> <option@1> \" \" <select@2> <button@3> <big@4> <big@5[k=1]>"
            );
        yield return () => ("</td><i><head><font k=1><td></nobr></big>", "<head@0> <body@0> <i@1> <font@2[k=1]>");
        yield return () =>
            (
                "</td></em><tr></b><b><b><font k=0></b><s><code>",
                "<head@0> <body@0> <b@1> <b@2> <font@3[k=0]> <font@2[k=0]> <s@3> <code@4>"
            );
        yield return () =>
            (
                "</b><blockquote><center><pre></li></h1>y<b>a=1<h1><strong>",
                "<head@0> <body@0> <blockquote@1> <center@2> <pre@3> \"y\" <b@4> \"a=1\" <h1@5> <strong@6>"
            );
        yield return () => ("a=1</b></tr></s><font><code></select>", "<head@0> <body@0> \"a=1\" <font@1> <code@2>");
        yield return () =>
            (
                "<td><option><table></colgroup><!--c--><pre k=0><code><big><a><code>",
                "<head@0> <body@0> <option@1> <pre@2[k=0]> <code@3> <big@4> <a@5> <code@6> <table@2> <!--c-->"
            );
        yield return () =>
            (
                "</em><u></b> </hr></s><foreignObject><!--c-->",
                "<head@0> <body@0> <u@1> \" \" <foreignobject@2> <!--c-->"
            );
        yield return () =>
            (
                "y</a><foreignObject> <tr k=1></s>y<b><!--c--><h1></td><ul><!--c--></s>x</table></ul>",
                "<head@0> <body@0> \"y\" <foreignobject@1> \" y\" <b@2> <!--c--> <h1@3> <ul@4> <!--c--> \"x\""
            );
        yield return () => ("<b><font><code><b><i>", "<head@0> <body@0> <b@1> <font@2> <code@3> <b@4> <i@5>");
        yield return () =>
            (
                "<applet k=0><u><em><b></b><pre></marquee>y<em><!--c-->xa=1</ul>",
                "<head@0> <body@0> <applet@1[k=0]> <u@2> <em@3> <b@4> <pre@4> \"y\" <em@5> <!--c--> \"xa=1\""
            );
        yield return () => ("</u><!--c--></pre></html>y</button>", "<head@0> <body@0> \"y\"");
        yield return () =>
            (
                "</blockquote>x<b k=0>a=1a=1</i>x<strong><li></code><table></u></marquee><p></i></dd><b>",
                "<head@0> <body@0> \"x\" <b@1[k=0]> \"a=1a=1x\" <strong@2> <li@3> <p@4> <b@5> <table@4>"
            );
        yield return () =>
            (
                "</div> </textarea>a=1<blockquote></tr></h1><b><b><!--c--></u><i></b>a=1",
                "<head@0> <body@0> \"a=1\" <blockquote@1> <b@2> <b@3> <!--c--> <i@4> <i@3> \"a=1\""
            );
        yield return () => ("</a>xa=1a=1<b></ul>", "<head@0> <body@0> \"xa=1a=1\" <b@1>");
        yield return () => ("y<s></code><u k=0>a=1", "<head@0> <body@0> \"y\" <s@1> <u@2[k=0]> \"a=1\"");
        yield return () =>
            (
                "<div k=1> y</p></nobr>y<b><b><tr></b></div><a k=1>  <option>",
                "<head@0> <body@0> <div@1[k=1]> \" y\" <p@2> \"y\" <b@2> <b@3> <b@1> <a@2[k=1]> \"  \" <option@3>"
            );
        yield return () => ("</h1> </b><big></tbody></b>", "<head@0> <body@0> <big@1>");
        yield return () =>
            (
                "<p k=1><td k=0><em></em></applet><b k=1><strong>y</b><b><li></b><u>",
                "<head@0> <body@0> <p@1[k=1]> <em@2> <b@2[k=1]> <strong@3> \"y\" <strong@2> <b@3> <li@1> <strong@2> <u@3>"
            );
        yield return () =>
            (
                "a=1</b><applet><i></table><!--c--></i><tr></div><a><b k=1></em>",
                "<head@0> <body@0> \"a=1\" <applet@1> <i@2> <!--c--> <a@2> <b@3[k=1]>"
            );
        yield return () => ("<b></u>xx<li></i></a></table>", "<head@0> <body@0> <b@1> \"xx\" <li@2>");
        yield return () => ("</blockquote><tr><nobr>a=1", "<head@0> <body@0> <nobr@1> \"a=1\"");
        yield return () =>
            ("</tr><ul><nobr>y</select></div></i></td><b></u>", "<head@0> <body@0> <ul@1> <nobr@2> \"y\" <b@3>");
        yield return () => ("</td><nobr><b> <s k=0>", "<head@0> <body@0> <nobr@1> <b@2> \" \" <s@3[k=0]>");
        yield return () =>
            (
                "</u></i></strong><dt><ul></li><img></marquee><foreignObject k=0><b><b></b></strong></blockquote>",
                "<head@0> <body@0> <dt@1> <ul@2> <img@3> <foreignobject@3[k=0]> <b@4> <b@5>"
            );
        yield return () =>
            (
                "</font><pre><svg>y<marquee></img><strong><code><nobr></pre><!--c-->a=1<font>",
                "<head@0> <body@0> <pre@1> <svg@2/svg> \"y\" <marquee@3/svg> <strong@2> <code@3> <nobr@4> <!--c--> <strong@1> <code@2> <nobr@3> \"a=1\" <font@4>"
            );
        yield return () =>
            (
                "<em></code><applet></blockquote><blockquote><b><code><html k=1><b></html><font> <!--c-->",
                "<head@0> <body@0> <em@1> <applet@2> <blockquote@3> <b@4> <code@5> <b@6> <font@7> \" \" <!--c-->"
            );
        yield return () =>
            (
                "<div><a>x</i><colgroup k=0><select></strong></rt></b>",
                "<head@0> <body@0> <div@1> <a@2> \"x\" <select@3>"
            );
        yield return () => ("</b><li></svg><b>y</i></u>y x ", "<head@0> <body@0> <li@1> <b@2> \"yy x \"");
        yield return () =>
            (
                "</code>y</b></font><a></table>xa=1<font></b></li><th k=0>y</i>",
                "<head@0> <body@0> \"y\" <a@1> \"xa=1\" <font@2> \"y\""
            );
        yield return () =>
            (
                " <li>y<div><!--c--><title><b><caption k=0></nobr>",
                "<head@0> <body@0> <li@1> \"y\" <div@2> <!--c--> <title@3> \"<b><caption k=0></nobr>\""
            );
        yield return () =>
            (
                "</b>x</pre><big></b>y<!--c--><!--c--><code><b></tr><p>y</p><blockquote>",
                "<head@0> <body@0> \"x\" <big@1> \"y\" <!--c--> <!--c--> <code@2> <b@3> <p@4> \"y\" <blockquote@4>"
            );
        yield return () =>
            ("<!--c--></b>y<u><i> </b>a=1<tr>a=1<big>", "<head@0> <body@0> \"y\" <u@1> <i@2> \" a=1a=1\" <big@3>");
        yield return () => ("</code></ul> </font><caption></caption><dt><li>", "<head@0> <body@0> <dt@1> <li@2>");
        yield return () =>
            (
                "</em></tr>y</b><table></p></font>y</ul><pre k=1></body></nobr>",
                "<head@0> <body@0> \"y\" <p@1> \"y\" <pre@1[k=1]> <table@1>"
            );
        yield return () => ("<b><caption></ul>x</b><!--c--></div></font>", "<head@0> <body@0> <b@1> \"x\" <!--c-->");
        yield return () =>
            (
                "</blockquote><b k=0><li><b><html></blockquote><title><b k=0><b>a=1</form><input></td>a=1</b><b>",
                "<head@0> <body@0> <b@1[k=0]> <li@2> <b@3> <title@4> \"<b k=0><b>a=1</form><input></td>a=1</b><b>\""
            );
        yield return () =>
            (
                "</dt></div><h1> <!--c--><tr k=0></li></b><i></b><b> </marquee></b>x",
                "<head@0> <body@0> <h1@1> \" \" <!--c--> <i@2> <b@3> \" \" \"x\""
            );
        yield return () =>
            ("<input><code></a><b></b></b><div></blockquote>", "<head@0> <body@0> <input@1> <code@1> <b@2> <div@2>");
        yield return () =>
            ("</a>a=1</i><pre><i k=1><caption><big>", "<head@0> <body@0> \"a=1\" <pre@1> <i@2[k=1]> <big@3>");
        yield return () =>
            (
                "<!--c--><tr>x</pre></center></big><b></big></li></b>x</blockquote>",
                "<head@0> <body@0> \"x\" <b@1> \"x\""
            );
        yield return () =>
            (
                "<table></button>y</ul>a=1</tr>y<h1></big><b><!--c--></pre> ",
                "<head@0> <body@0> \"ya=1y\" <h1@1> <b@2> <!--c--> \" \" <table@1>"
            );
        yield return () =>
            (
                "x<!--c--><pre><div><li></td></nobr><b></font><table></b>y</b></b>",
                "<head@0> <body@0> \"x\" <!--c--> <pre@1> <div@2> <li@3> <b@4> \"y\" <table@5>"
            );
        yield return () => ("<!--c-->a=1<code><b><div></pre></hr>", "<head@0> <body@0> \"a=1\" <code@1> <b@2> <div@3>");
        yield return () =>
            (
                "</font></blockquote><s><pre k=1><b k=0><b></h1>y<b><big> </tbody><nobr></pre> </foreignObject>",
                "<head@0> <body@0> <s@1> <pre@2[k=1]> <b@3[k=0]> <b@4> \"y\" <b@5> <big@6> \" \" <nobr@7> <b@2[k=0]> <b@3> <b@4> <big@5> <nobr@6> \" \""
            );
        yield return () =>
            (
                "y<!--c--><!--c--></hr><b><u k=1></strong><template></p><h1 k=0>x<td></em><center><caption k=1>",
                "<head@0> <body@0> \"y\" <!--c--> <!--c--> <b@1> <u@2[k=1]> <template@3> <h1@4[k=0]> \"x\" <center@5>"
            );
        yield return () =>
            (
                "</pre></em><p><b><!--c--><th><marquee></nobr></blockquote><b></li></h1></col></big></b>",
                "<head@0> <body@0> <p@1> <b@2> <!--c--> <marquee@3> <b@4>"
            );
        yield return () =>
            (
                "<pre><ul><nobr><blockquote></b><s><div><h1></div></b> </a>",
                "<head@0> <body@0> <pre@1> <ul@2> <nobr@3> <blockquote@4> <s@5> <div@6> <h1@7> \" \""
            );
        yield return () => ("</ul></a></big><caption>xx ", "<head@0> <body@0> \"xx \"");
        yield return () => ("</td></b></u><!--c--></code>", "<head@0> <body@0>");
        yield return () =>
            (
                "<b><rt></a><!--c--></tr><td><nobr>x<!--c--> </select>a=1",
                "<head@0> <body@0> <b@1> <rt@2> <!--c--> <nobr@3> \"x\" <!--c--> \" a=1\""
            );
        yield return () => ("a=1<b><em></b></td><s></div>", "<head@0> <body@0> \"a=1\" <b@1> <em@2> <em@1> <s@2>");
        yield return () =>
            ("<p>y<caption><strong><i></b></h1>x</title></h1>", "<head@0> <body@0> <p@1> \"y\" <strong@2> <i@3> \"x\"");
        yield return () => ("y</i><ul><td></a><nobr></big></nobr></b></u>", "<head@0> <body@0> \"y\" <ul@1> <nobr@2>");
        yield return () =>
            (
                "<b></strong><b><s k=1></a><b></colgroup><caption> </img>",
                "<head@0> <body@0> <b@1> <b@2> <s@3[k=1]> <b@4> \" \""
            );
        yield return () => ("<table></em><b>a=1<div>", "<head@0> <body@0> <b@1> \"a=1\" <div@2> <table@1>");
        yield return () => ("</strong><div></b><b></strong>", "<head@0> <body@0> <div@1> <b@2>");
        yield return () =>
            (
                "</input>a=1</caption></i><p k=0></center><!--c--></big><b>",
                "<head@0> <body@0> \"a=1\" <p@1[k=0]> <!--c--> <b@2>"
            );
        yield return () => ("</b></i></table></s>y</b><blockquote>", "<head@0> <body@0> \"y\" <blockquote@1>");
        yield return () => ("</thead><b></p></blockquote><tr k=1>a=1", "<head@0> <body@0> <b@1> <p@2> \"a=1\"");
        yield return () =>
            (
                "</h1></a>y</i><a></b></b><b><title>y</body><ul><a>",
                "<head@0> <body@0> \"y\" <a@1> <b@2> <title@3> \"y</body><ul><a>\""
            );
        yield return () =>
            ("</p>x</em></h1>a=1<thead k=0></pre><h1><b></applet>", "<head@0> <body@0> \"xa=1\" <h1@1> <b@2>");
        yield return () =>
            (
                "y<li><caption></u></pre></b><b></tr></caption><div> <div>",
                "<head@0> <body@0> \"y\" <li@1> <b@2> <div@3> \" \" <div@4>"
            );
        yield return () =>
            (
                "<u><!--c--></table><center></u>y<s><em> </caption></s></p>",
                "<head@0> <body@0> <u@1> <!--c--> <center@1> <u@2> \"y\" <s@2> <em@3> \" \" <p@2>"
            );
        yield return () =>
            (
                "<em></strong><!--c--><a></table>x</code></b><b></big></b></a>",
                "<head@0> <body@0> <em@1> <!--c--> <a@2> \"x\" <b@3>"
            );
        yield return () =>
            ("</u><thead><b><table></rt><table k=1> ", "<head@0> <body@0> <b@1> <table@2> <table@2[k=1]> \" \"");
        yield return () =>
            (
                "<table></b><table><pre></strong></blockquote>a=1</select>a=1<b k=1></i></b><h1></b></div>",
                "<head@0> <body@0> <table@1> <pre@1> \"a=1a=1\" <b@2[k=1]> <h1@2> <table@1>"
            );
        yield return () =>
            (
                "<p><i><li> <b></nobr></td> <nobr></caption><a><s>",
                "<head@0> <body@0> <p@1> <i@2> <li@1> <i@2> \" \" <b@3> \" \" <nobr@4> <a@5> <s@6>"
            );
        yield return () => ("</b> a=1<s></br>", "<head@0> <body@0> \"a=1\" <s@1> <br@2>");
        yield return () =>
            (
                " y<pre></font><b k=0><code><b><u><td><h1></caption></b></b></i><!--c-->",
                "<head@0> <body@0> \"y\" <pre@1> <b@2[k=0]> <code@3> <b@4> <u@5> <u@4> <code@2> <u@3> <h1@4> <b@5[k=0]> <b@6> <!--c-->"
            );
        yield return () =>
            (
                "<table>a=1</i></div><p></p><blockquote></b></b></b><code>a=1</h1><b></code></a>y",
                "<head@0> <body@0> \"a=1\" <p@1> <blockquote@1> <code@2> \"a=1\" <b@3> <b@2> \"y\" <table@1>"
            );
        yield return () => ("<font>x</tr></u></tr>", "<head@0> <body@0> <font@1> \"x\"");
        yield return () =>
            (
                "</table></tr><strong></big><p></b></u></code></s></td><code><pre>",
                "<head@0> <body@0> <strong@1> <p@2> <code@3> <pre@2>"
            );
        yield return () => ("<!--c--><s><tr><font></em><p><div></b>", "<head@0> <body@0> <s@1> <font@2> <p@3> <div@3>");
        yield return () =>
            (
                "</b></nobr></caption><b></em> <nobr><tr>y <ul><b k=1><s>",
                "<head@0> <body@0> <b@1> \" \" <nobr@2> \"y \" <ul@3> <b@4[k=1]> <s@5>"
            );
        yield return () =>
            (
                "<th></td></table><table><form><select>a=1</li>y<font> </strong><b><pre>",
                "<head@0> <body@0> <select@1> \"a=1y\" <font@2> \" \" <b@3> <pre@4> <table@1> <form@2>"
            );
        yield return () => ("</b> <u></big>", "<head@0> <body@0> <u@1>");
        yield return () =>
            (
                "<th></body></b><div></table></caption><tr><td></blockquote><table>",
                "<head@0> <body@0> <div@1> <table@2>"
            );
        yield return () =>
            (
                "<blockquote><h1><th k=0>a=1</i>a=1</blockquote><em><div k=1><html>",
                "<head@0> <body@0> <blockquote@1> <h1@2> \"a=1a=1\" <em@1> <div@2[k=1]>"
            );
        yield return () => ("<div><code>y</textarea>", "<head@0> <body@0> <div@1> <code@2> \"y\"");
        yield return () =>
            (
                "</li></marquee><b><b><td><pre><dd><h1 k=0><nobr><b><b><h1></thead><p k=0>",
                "<head@0> <body@0> <b@1> <b@2> <pre@3> <dd@4> <h1@5[k=0]> <nobr@6> <b@7> <b@8> <h1@9> <p@10[k=0]>"
            );
        yield return () =>
            (
                "</table></marquee></b><em>y<p>a=1<textarea></form><font><h1><u>x<b></ul>",
                "<head@0> <body@0> <em@1> \"y\" <p@2> \"a=1\" <textarea@3> \"</form><font><h1><u>x<b></ul>\""
            );
        yield return () =>
            (
                "<b></li><ul k=0><h1><s></i><!--c--></p><u k=1><b>y<nobr k=1></a><font></i><s>",
                "<head@0> <body@0> <b@1> <ul@2[k=0]> <h1@3> <s@4> <!--c--> <p@5> <u@5[k=1]> <b@6> \"y\" <nobr@7[k=1]> <font@8> <s@9>"
            );
        yield return () =>
            (
                "<strong>x</b><b><!--c--><b></b><ul> <tr></b>",
                "<head@0> <body@0> <strong@1> \"x\" <b@2> <!--c--> <b@3> <ul@2> <b@3> \" \""
            );
        yield return () =>
            (
                "<font></b></ul></b></pre>x<em><object k=0>y</form></b></applet></dd></big>",
                "<head@0> <body@0> <font@1> \"x\" <em@2> <object@3[k=0]> \"y\""
            );
        yield return () =>
            ("</u><!--c--></blockquote></li>y<ul><!--c--></u>", "<head@0> <body@0> \"y\" <ul@1> <!--c-->");
        yield return () =>
            (
                "<td></s></blockquote></table></img><colgroup></thead> </td><blockquote>a=1<form>",
                "<head@0> <body@0> \" \" <blockquote@1> \"a=1\" <form@2>"
            );
        yield return () =>
            ("<!--c--><u><code>xy</s><i k=0><s>", "<head@0> <body@0> <u@1> <code@2> \"xy\" <i@3[k=0]> <s@4>");
        yield return () => (" </ul>x</hr><caption>", "<head@0> <body@0> \"x\"");
        yield return () =>
            (
                "</a></li></tr>a=1</b></template>a=1<strong><b><s><font></head><strong></b>x",
                "<head@0> <body@0> \"a=1a=1\" <strong@1> <b@2> <s@3> <font@4> <strong@5> <s@2> <font@3> <strong@4> \"x\""
            );
        yield return () =>
            (
                "<b></b><big><input></a></p>x</code><font><i></pre><li></nobr>",
                "<head@0> <body@0> <b@1> <big@1> <input@2> <p@2> \"x\" <font@2> <i@3> <li@4>"
            );
        yield return () =>
            (
                "<!--c--></thead>x</b></font></li><table k=1></a></b></blockquote><blockquote><pre><u><div k=1></b>",
                "<head@0> <body@0> \"x\" <blockquote@1> <pre@2> <u@3> <div@4[k=1]> <table@1[k=1]>"
            );
        yield return () => ("y<button></code><b>", "<head@0> <body@0> \"y\" <button@1> <b@2>");
        yield return () => ("</a>x</strong> </textarea><nobr></col></p>", "<head@0> <body@0> \"x \" <nobr@1> <p@2>");
        yield return () =>
            (
                "<option k=0><b></img><b k=1><em><!--c--></font><big></i><blockquote>x",
                "<head@0> <body@0> <option@1[k=0]> <b@2> <b@3[k=1]> <em@4> <!--c--> <big@5> <blockquote@6> \"x\""
            );
        yield return () =>
            ("<!--c--></big></p>a=1</option><blockquote></s>a=1", "<head@0> <body@0> \"a=1\" <blockquote@1> \"a=1\"");
        yield return () =>
            ("</s><a><ul></a></b><b><table k=1>", "<head@0> <body@0> <a@1> <ul@1> <a@2> <b@2> <table@3[k=1]>");
        yield return () =>
            (
                "</blockquote><table><td><font> <code></em><code></br></b>",
                "<head@0> <body@0> <table@1> <tbody@2> <tr@3> <td@4> <font@5> \" \" <code@6> <code@7> <br@8>"
            );
        yield return () =>
            (
                "</blockquote><b><blockquote k=1><h1><a><b>",
                "<head@0> <body@0> <b@1> <blockquote@2[k=1]> <h1@3> <a@4> <b@5>"
            );
        yield return () => ("</strong></b></select><b>", "<head@0> <body@0> <b@1>");
        yield return () =>
            (
                "</ul><font></li><pre><code>  </div></b><b k=0><!--c--><a k=0></select><p><div k=0><tr k=1> ",
                "<head@0> <body@0> <font@1> <pre@2> <code@3> \"  \" <b@4[k=0]> <!--c--> <a@5[k=0]> <p@6> <div@6[k=0]> \" \""
            );
        yield return () =>
            (
                "</li></pre><!--c--></b></object><u><s><u k=0>a=1<b></ul>",
                "<head@0> <body@0> <u@1> <s@2> <u@3[k=0]> \"a=1\" <b@4>"
            );
        yield return () =>
            (
                "</blockquote></b><textarea><object><strong><table><nobr><td>y</div>a=1<code k=1></font></big></tr></button>",
                "<head@0> <body@0> <textarea@1> \"<object><strong><table><nobr><td>y</div>a=1<code k=1></font></big></tr></button>\""
            );
        yield return () =>
            ("<p k=1></b><h1><em><b><center>", "<head@0> <body@0> <p@1[k=1]> <h1@1> <em@2> <b@3> <center@4>");
        yield return () =>
            (
                "<font></big><dd><div></big><td>y<u><marquee><a></b>y<div><b></em>",
                "<head@0> <body@0> <font@1> <dd@2> <div@3> \"y\" <u@4> <marquee@5> <a@6> \"y\" <div@7> <b@8>"
            );
        yield return () =>
            (
                "x<td k=1><!--c--> <table><big></div><b><textarea></tbody>",
                "<head@0> <body@0> \"x\" <!--c--> \" \" <big@1> <b@2> <textarea@3> \"</tbody>\" <table@1>"
            );
        yield return () => (" xx</textarea>", "<head@0> <body@0> \"xx\"");
        yield return () => ("<u><option></u><img k=1>", "<head@0> <body@0> <u@1> <option@2> <img@1[k=1]>");
        yield return () =>
            (
                "<b></a><object k=0><p k=0><b>x<pre></h1><big><blockquote>xa=1<svg></h1>",
                "<head@0> <body@0> <b@1> <object@2[k=0]> <p@3[k=0]> <b@4> \"x\" <pre@3> <b@4> <big@5> <blockquote@6> \"xa=1\" <svg@7/svg>"
            );
        yield return () =>
            (
                "<td> </div><br></font><p></ul><svg><u></p><strong>",
                "<head@0> <body@0> \" \" <br@1> <p@1> <svg@2/svg> <u@2> <u@1> <strong@2>"
            );
        yield return () =>
            (
                "</em><pre> </a>a=1</code><nobr k=1></b><table></div>",
                "<head@0> <body@0> <pre@1> \" a=1\" <nobr@2[k=1]> <table@3>"
            );
        yield return () =>
            (
                "<pre><template k=1><blockquote k=0><caption></a><u>x<u></h1><b><b></b><b></select><ruby><b><i>",
                "<head@0> <body@0> <pre@1> <template@2[k=1]> <blockquote@3[k=0]> <u@4> \"x\" <u@5> <b@6> <b@7> <b@7> <ruby@8> <b@9> <i@10>"
            );
        yield return () =>
            (" <b><b></button><i k=0></b></u></i><b><nobr>", "<head@0> <body@0> <b@1> <b@2> <i@3[k=0]> <b@2> <nobr@3>");
        yield return () => ("<b><dt></div></textarea>", "<head@0> <body@0> <b@1> <dt@2>");
        yield return () => ("<u><b></ul>a=1", "<head@0> <body@0> <u@1> <b@2> \"a=1\"");
        yield return () =>
            (
                "<h1></i></a><blockquote k=0></tbody>y<div></blockquote><!--c--><s k=1><b k=0><tr><div> ",
                "<head@0> <body@0> <h1@1> <blockquote@2[k=0]> \"y\" <div@3> <!--c--> <s@2[k=1]> <b@3[k=0]> <div@4> \" \""
            );
        yield return () => ("x</u><font></li></b>", "<head@0> <body@0> \"x\" <font@1>");
        yield return () => ("</td>a=1<big></font></i><pre>", "<head@0> <body@0> \"a=1\" <big@1> <pre@2>");
        yield return () =>
            (
                "xa=1<li><input></body><b>x<b>x<option>xa=1y <nobr></td><u k=1>",
                "<head@0> <body@0> \"xa=1\" <li@1> <input@2> <b@2> \"x\" <b@3> \"x\" <option@4> \"xa=1y \" <nobr@5> <u@6[k=1]>"
            );
        yield return () => ("</option></blockquote></hr></td></svg>", "<head@0> <body@0>");
        yield return () =>
            ("<b><pre>y</em><nobr k=1></div><u k=1>", "<head@0> <body@0> <b@1> <pre@2> \"y\" <nobr@3[k=1]> <u@4[k=1]>");
        yield return () =>
            (" <pre></template>x<a><foreignObject>", "<head@0> <body@0> <pre@1> \"x\" <a@2> <foreignobject@3>");
        yield return () =>
            (
                "y<caption><!--c--><b></b><blockquote><b>y</u><code><tr><!--c--><!--c--><big></form>",
                "<head@0> <body@0> \"y\" <!--c--> <b@1> <blockquote@1> <b@2> \"y\" <code@3> <!--c--> <!--c--> <big@4>"
            );
        yield return () => ("<li><b></form> </a><em><b><b>", "<head@0> <body@0> <li@1> <b@2> \" \" <em@3> <b@4> <b@5>");
        yield return () =>
            (
                "<font></font><big></ul><a>yx<em></li><dd><p k=1><p>a=1</option>",
                "<head@0> <body@0> <font@1> <big@1> <a@2> \"yx\" <em@3> <dd@4> <p@5[k=1]> <p@5> \"a=1\""
            );
        yield return () =>
            (
                "</tr></i><b><h1></col></p><table><u></nobr></b></p></font></li><p></td><table><!--c-->",
                "<head@0> <body@0> <b@1> <h1@2> <p@3> <u@3> <p@4> <p@4> <table@3> <table@3> <!--c-->"
            );
        yield return () =>
            (
                "<code><div>y<b><a></select></u><i><ul></u></strong><s><b><u><p><big></div>",
                "<head@0> <body@0> <code@1> <div@2> \"y\" <b@3> <a@4> <i@5> <ul@6> <s@7> <b@8> <u@9> <p@10> <big@11>"
            );
        yield return () =>
            (
                "<b></strong></button>x<applet></nobr><tr></blockquote></b> <b k=1><tr><div><li k=1>",
                "<head@0> <body@0> <b@1> \"x\" <applet@2> \" \" <b@3[k=1]> <div@4> <li@5[k=1]>"
            );
        yield return () =>
            ("<caption>yy</h1><b></b>y<b></head></div><tr></b></rt>", "<head@0> <body@0> \"yy\" <b@1> \"y\" <b@1>");
        yield return () =>
            (
                "x</b><strong><i></code><strong><u></a></b><div></li>",
                "<head@0> <body@0> \"x\" <strong@1> <i@2> <strong@3> <u@4> <div@5>"
            );
        yield return () =>
            (
                "</table>x</b><b>a=1</template><code></em><b><font></dt>y",
                "<head@0> <body@0> \"x\" <b@1> \"a=1\" <code@2> <b@3> <font@4> \"y\""
            );
        yield return () => (" <s><p></em>x</strong> <b>", "<head@0> <body@0> <s@1> <p@2> \"x \" <b@3>");
        yield return () =>
            (
                "</i><i></title>x<b k=1></li></b></li><caption>a=1</h1></caption><p>y<font></p>",
                "<head@0> <body@0> <i@1> \"x\" <b@2[k=1]> \"a=1\" <p@2> \"y\" <font@3>"
            );
        yield return () =>
            ("xy<td><b><!--c--></font></body><b> </b>x", "<head@0> <body@0> \"xy\" <b@1> <!--c--> <b@2> \" \" \"x\"");
        yield return () =>
            ("</body><!--c-->a=1</caption>y<b>y<h1>", "<head@0> <body@0> \"a=1y\" <b@1> \"y\" <h1@2> <!--c-->");
        yield return () => ("x<s><b></code></em></tr>", "<head@0> <body@0> \"x\" <s@1> <b@2>");
        yield return () => ("x</caption>a=1</nobr></html><b></s></a>x", "<head@0> <body@0> \"xa=1\" <b@1> \"x\"");
        yield return () =>
            (
                " </strong></caption></div></rt></body> <em>a=1</s>y</strong><!--c-->y ",
                "<head@0> <body@0> \" \" <em@1> \"a=1y\" <!--c--> \"y \""
            );
        yield return () =>
            (
                "</u></pre><b k=0></b><b><big></tr></b><td k=1>a=1<strong></tr><b><li></b><b></b>",
                "<head@0> <body@0> <b@1[k=0]> <b@1> <big@2> <big@1> \"a=1\" <strong@2> <b@3> <li@3> <b@4> <b@4>"
            );
        yield return () =>
            (
                "<!--c--><!--c--><code></u><applet k=0><textarea><div> ",
                "<head@0> <body@0> <code@1> <applet@2[k=0]> <textarea@3> \"<div> \""
            );
        yield return () =>
            (
                "<object> <em></b></table></a><!--c--><table><blockquote><b><nobr><div>",
                "<head@0> <body@0> <object@1> \" \" <em@2> <!--c--> <blockquote@3> <b@4> <nobr@5> <div@6> <table@3>"
            );
        yield return () => ("<td>x<b></p><b>x<b>x", "<head@0> <body@0> \"x\" <b@1> <p@2> <b@2> \"x\" <b@3> \"x\"");
        yield return () =>
            (
                "<em><caption><form k=0><li></u><dd k=0><b k=0><table k=0></div><!--c--></s>",
                "<head@0> <body@0> <em@1> <form@2[k=0]> <li@3> <dd@4[k=0]> <b@5[k=0]> <table@6[k=0]> <!--c-->"
            );
        yield return () =>
            (
                "<table></caption><div><big k=0></b></b>x<!--c--><strong>x<nobr><b><h1>",
                "<head@0> <body@0> <div@1> <big@2[k=0]> \"x\" <!--c--> <strong@3> \"x\" <nobr@4> <b@5> <h1@6> <table@1>"
            );
        yield return () =>
            ("<b k=1></ul> </i><b k=0></code><table></em>", "<head@0> <body@0> <b@1[k=1]> \" \" <b@2[k=0]> <table@3>");
        yield return () => ("<pre><code><li><code>", "<head@0> <body@0> <pre@1> <code@2> <li@3> <code@4>");
        yield return () => (" a=1</td><caption k=1><svg></table>", "<head@0> <body@0> \"a=1\" <svg@1/svg>");
        yield return () =>
            ("</caption><u>a=1</h1><s> </option><i>", "<head@0> <body@0> <u@1> \"a=1\" <s@2> \" \" <i@3>");
        yield return () =>
            (
                "<s><applet><!--c--><ul k=0>x<a><big></b>",
                "<head@0> <body@0> <s@1> <applet@2> <!--c--> <ul@3[k=0]> \"x\" <a@4> <big@5>"
            );
        yield return () =>
            ("<b><strong k=1><em>a=1</s><strong>", "<head@0> <body@0> <b@1> <strong@2[k=1]> <em@3> \"a=1\" <strong@4>");
        yield return () =>
            (
                "<u>x<li k=0><li k=1></code><big></i><b>",
                "<head@0> <body@0> <u@1> \"x\" <li@2[k=0]> <li@2[k=1]> <big@3> <b@4>"
            );
        yield return () =>
            (
                "</s></u><code></font><i><h1></p><s><font></blockquote></u></blockquote><i><h1></b></dd></a>",
                "<head@0> <body@0> <code@1> <i@2> <h1@3> <p@4> <s@4> <font@5> <i@6> <h1@7>"
            );
        yield return () =>
            (
                "<code><rt>a=1</b></blockquote></table></tr>a=1 <b></applet></b><a>y</b></em>",
                "<head@0> <body@0> <code@1> <rt@2> \"a=1a=1 \" <b@3> <a@3> \"y\""
            );
        yield return () =>
            (
                "</center></b></template></b></blockquote> <!--c--><table>x </i></head> y<code></h1></ul>",
                "<head@0> <body@0> \"x  y\" <code@1> <table@1>"
            );
        yield return () =>
            (
                "<br k=1></nobr><a></h1></input><textarea><td><b k=1></h1></s><!--c--> </b><b></pre>y<td>",
                "<head@0> <body@0> <br@1[k=1]> <a@1> <textarea@2> \"<td><b k=1></h1></s><!--c--> </b><b></pre>y<td>\""
            );
        yield return () => ("x<u k=1>a=1<strong>a=1", "<head@0> <body@0> \"x\" <u@1[k=1]> \"a=1\" <strong@2> \"a=1\"");
        yield return () =>
            (
                "<font>x</strong></tbody>x</ul><!--c--></s><div></nobr><b k=0><td><strong></code>",
                "<head@0> <body@0> <font@1> \"xx\" <!--c--> <div@2> <b@3[k=0]> <strong@4>"
            );
        yield return () => ("<!--c--></li><em></a></big><!--c-->y", "<head@0> <body@0> <em@1> <!--c--> \"y\"");
        yield return () =>
            (
                "<a><b><ruby>a=1</dd></body>a=1y</b><i><li><b></tr>",
                "<head@0> <body@0> <a@1> <b@2> <ruby@3> \"a=1a=1y\" <i@2> <li@3> <b@4>"
            );
        yield return () =>
            (
                "y<b k=1>a=1<input></u></em></u></dt><s><caption><li><p></u><s k=1></td>",
                "<head@0> <body@0> \"y\" <b@1[k=1]> \"a=1\" <input@2> <s@2> <li@3> <p@4> <s@5[k=1]>"
            );
        yield return () => ("<nobr>y<head><object>", "<head@0> <body@0> <nobr@1> \"y\" <object@2>");
        yield return () => ("</pre><col><!--c-->x</b></b><div></em>", "<head@0> <body@0> <!--c--> \"x\" <div@1>");
        yield return () =>
            (
                "</u><table><b></nobr><strong k=0><blockquote k=1></h1><object></nobr><b>",
                "<head@0> <body@0> <b@1> <strong@2[k=0]> <blockquote@3[k=1]> <object@4> <b@5> <table@1>"
            );
        yield return () =>
            (
                "<s></th></em></u><b><!--c--></h1><i><!--c--><li></tbody><!--c-->",
                "<head@0> <body@0> <s@1> <b@2> <!--c--> <i@3> <!--c--> <li@4> <!--c-->"
            );
        yield return () => ("</b>y</ul>a=1</td>", "<head@0> <body@0> \"ya=1\"");
        yield return () => ("a=1<caption k=0></strong><code><td>", "<head@0> <body@0> \"a=1\" <code@1>");
        yield return () =>
            (
                "</ul></i><strong></th></font>y<strong><b k=0><b><b>a=1</nobr><blockquote>",
                "<head@0> <body@0> <strong@1> \"y\" <strong@2> <b@3[k=0]> <b@4> <b@5> \"a=1\" <blockquote@6>"
            );
        yield return () => ("a=1</select><b><!--c--></em>", "<head@0> <body@0> \"a=1\" <b@1> <!--c-->");
        yield return () => ("<h1></h1>a=1</caption><ul k=1>", "<head@0> <body@0> <h1@1> \"a=1\" <ul@1[k=1]>");
        yield return () =>
            ("</td></big><td><strong>xy<code><!--c-->", "<head@0> <body@0> <strong@1> \"xy\" <code@2> <!--c-->");
        yield return () =>
            ("</li></b><em></select>x<table><strong>", "<head@0> <body@0> <em@1> \"x\" <strong@2> <table@2>");
        yield return () =>
            (
                "x<!--c--><b>x</em><option><big><nobr><caption k=0><table></b><b><strong k=0>",
                "<head@0> <body@0> \"x\" <!--c--> <b@1> \"x\" <option@2> <big@3> <nobr@4> <b@5> <strong@6[k=0]> <table@5>"
            );
        yield return () =>
            (
                "<b><b><blockquote k=0></table><strong> y</b><thead></b></b><em></b>x</div>y</code>",
                "<head@0> <body@0> <b@1> <b@2> <blockquote@1[k=0]> <b@2> <b@3> <strong@4> \" y\" <strong@2> <em@3> \"xy\""
            );
        yield return () =>
            (
                "<!--c--><blockquote></object></ul><li><i><nobr>",
                "<head@0> <body@0> <blockquote@1> <li@2> <i@3> <nobr@4>"
            );
        yield return () =>
            (
                "</strong></u><pre k=0></b></u></ul>x<a k=0><font><caption>",
                "<head@0> <body@0> <pre@1[k=0]> \"x\" <a@2[k=0]> <font@3>"
            );
        yield return () => ("<h1><blockquote></b>y<ul>", "<head@0> <body@0> <h1@1> <blockquote@2> \"y\" <ul@3>");
        yield return () =>
            (
                "<li></big><ul></b></p><strong><b><font>y<!--c--><ul></h1></p></div></option></s>",
                "<head@0> <body@0> <li@1> <ul@2> <p@3> <strong@3> <b@4> <font@5> \"y\" <!--c--> <ul@6> <p@7>"
            );
        yield return () =>
            (
                "<b><!--c--></p><strong><object k=0></template></tr><div><input></i> ",
                "<head@0> <body@0> <b@1> <!--c--> <p@2> <strong@2> <object@3[k=0]> <div@4> <input@5> \" \""
            );
        yield return () =>
            (
                "<option><nobr><blockquote><img k=1><nobr></big><ul k=1><td>",
                "<head@0> <body@0> <option@1> <nobr@2> <blockquote@2> <nobr@3> <img@4[k=1]> <nobr@3> <ul@4[k=1]>"
            );
        yield return () =>
            (
                "</s></b></ul></em><big><nobr k=1>y<big>x<ruby k=1>",
                "<head@0> <body@0> <big@1> <nobr@2[k=1]> \"y\" <big@3> \"x\" <ruby@4[k=1]>"
            );
        yield return () =>
            (
                "</li><pre><em><br><b></i></tr></svg></pre><b><u>",
                "<head@0> <body@0> <pre@1> <em@2> <br@3> <b@3> <em@1> <b@2> <b@3> <u@4>"
            );
        yield return () => ("<b>y</thead></p>x", "<head@0> <body@0> <b@1> \"y\" <p@2> \"x\"");
        yield return () => ("</b></b></em>y <td></tbody></applet></object></h1>", "<head@0> <body@0> \"y \"");
        yield return () => ("</b>y</table> </i>y<big k=0></em></select>", "<head@0> <body@0> \"y y\" <big@1[k=0]>");
        yield return () =>
            (
                "y<b><img><thead><code><a k=0><!--c--><dd><code><pre k=1></tr><b><i><ruby></td><svg>a=1",
                "<head@0> <body@0> \"y\" <b@1> <img@2> <code@2> <a@3[k=0]> <!--c--> <dd@4> <code@5> <pre@6[k=1]> <b@7> <i@8> <ruby@9> <svg@10/svg> \"a=1\""
            );
        yield return () =>
            (
                "x</title></p><!--c--><thead></b></b></ul></i><div><tr k=0></b></u></b>",
                "<head@0> <body@0> \"x\" <p@1> <!--c--> <div@1>"
            );
        yield return () => ("<th k=1>a=1<li>a=1</p><b>", "<head@0> <body@0> \"a=1\" <li@1> \"a=1\" <p@2> <b@2>");
        yield return () => ("<strong><em></td></li></font>", "<head@0> <body@0> <strong@1> <em@2>");
        yield return () =>
            (
                "<big><h1 k=1></nobr></center><b><button><i>x</h1></b><head> <p>",
                "<head@0> <body@0> <big@1> <h1@2[k=1]> <b@3> <button@4> <i@5> \"x\" <i@2> \" \" <p@3>"
            );
        yield return () =>
            (
                "</nobr><tr><caption></tr><caption> <i></p></u><ul></table></em>",
                "<head@0> <body@0> \" \" <i@1> <p@2> <ul@2>"
            );
        yield return () =>
            (
                "<b><caption><caption><caption><rt><em k=1><pre><!--c-->a=1<p></nobr></caption>a=1</b>",
                "<head@0> <body@0> <b@1> <rt@2> <em@3[k=1]> <em@1[k=1]> <pre@2> <b@3> <!--c--> \"a=1\" <p@3> <b@4> \"a=1\""
            );
        yield return () =>
            (
                "<i><i>x</nobr>a=1<caption>x</b> <blockquote><blockquote><dt><b>a=1</strong></table>",
                "<head@0> <body@0> <i@1> <i@2> \"xa=1x \" <blockquote@3> <blockquote@4> <dt@5> <b@6> \"a=1\""
            );
        yield return () =>
            (
                "</table></strong><div k=0></td></b><b k=1><ul>a=1</u>",
                "<head@0> <body@0> <div@1[k=0]> <b@2[k=1]> <ul@3> \"a=1\""
            );
        yield return () =>
            (
                "</b></tr></div></pre><b>a=1<b k=1><b><em></strong>x<input>",
                "<head@0> <body@0> <b@1> \"a=1\" <b@2[k=1]> <b@3> <em@4> \"x\" <input@5>"
            );
        yield return () =>
            (
                "a=1a=1<h1 k=1></li>x</i>y</foreignObject></b><button></a></ul>y</font><!--c-->",
                "<head@0> <body@0> \"a=1a=1\" <h1@1[k=1]> \"xy\" <button@2> \"y\" <!--c-->"
            );
        yield return () => ("<i><a></s><b>", "<head@0> <body@0> <i@1> <a@2> <b@3>");
        yield return () =>
            (
                "<p><b></h1><caption></s> <th><div k=1></b><s k=0><em><b></b><h1></b>a=1 ",
                "<head@0> <body@0> <p@1> <b@2> \" \" <div@1[k=1]> <s@2[k=0]> <em@3> <b@4> <h1@4> \"a=1 \""
            );
        yield return () =>
            (
                "<li><b k=0></pre><nobr></a>x</big></ul><u><em><i><b k=0>a=1",
                "<head@0> <body@0> <li@1> <b@2[k=0]> <nobr@3> \"x\" <u@4> <em@5> <i@6> <b@7[k=0]> \"a=1\""
            );
        yield return () => ("<div></td><nobr></li><big></s></b></b>", "<head@0> <body@0> <div@1> <nobr@2> <big@3>");
        yield return () => (" <font><b><b></em>", "<head@0> <body@0> <font@1> <b@2> <b@3>");
        yield return () => ("</b></nobr></em><b></big></li>", "<head@0> <body@0> <b@1>");
        yield return () => (" <option>y</img> <u>", "<head@0> <body@0> <option@1> \"y \" <u@2>");
        yield return () =>
            (
                "<b>y<b>y<strong k=0> a=1<b><b></td></b><font> </div>",
                "<head@0> <body@0> <b@1> \"y\" <b@2> \"y\" <strong@3[k=0]> \" a=1\" <b@4> <b@5> <font@5> \" \""
            );
        yield return () => ("</tbody><foreignObject>y</div>", "<head@0> <body@0> <foreignobject@1> \"y\"");
        yield return () =>
            (
                "</b><b></tbody><li k=0><dd></b></font><rt></pre><tr k=1>x</b><u><i><strong>x",
                "<head@0> <body@0> <b@1> <li@1[k=0]> <b@2> <dd@2> <b@3> <rt@3> \"x\" <u@4> <i@5> <strong@6> \"x\""
            );
        yield return () => ("</option><s><caption><b><rt k=0>", "<head@0> <body@0> <s@1> <b@2> <rt@3[k=0]>");
        yield return () =>
            ("x<textarea> <colgroup> <div>", "<head@0> <body@0> \"x\" <textarea@1> \" <colgroup> <div>\"");
        yield return () => ("<a><table><code>x<b>", "<head@0> <body@0> <a@1> <code@2> \"x\" <b@3> <table@2>");
        yield return () => ("</td><a><b><textarea></s><h1>", "<head@0> <body@0> <a@1> <b@2> <textarea@3> \"</s><h1>\"");
        yield return () => ("<i k=0><td><pre>x<em>", "<head@0> <body@0> <i@1[k=0]> <pre@2> \"x\" <em@3>");
        yield return () =>
            (
                "<pre>x<p k=0></a><code k=1><th><ul><u k=1></dt><b><b> <button></b> ",
                "<head@0> <body@0> <pre@1> \"x\" <p@2[k=0]> <code@3[k=1]> <ul@2> <code@3[k=1]> <u@4[k=1]> <b@5> <b@6> \" \" <button@6> <b@7> \" \""
            );
        yield return () =>
            (
                "</b><b></p> <textarea><blockquote k=1><a k=1><b><li><s> </tbody><title><b k=0>",
                "<head@0> <body@0> <b@1> <p@2> \" \" <textarea@2> \"<blockquote k=1><a k=1><b><li><s> </tbody><title><b k=0>\""
            );
        yield return () =>
            (
                "<dt k=0>a=1<i></s><nobr></strong><code k=0></font></tbody><h1>a=1</code></tbody><ul></b></pre><h1>",
                "<head@0> <body@0> <dt@1[k=0]> \"a=1\" <i@2> <nobr@3> <code@4[k=0]> <h1@4> <code@5[k=0]> \"a=1\" <ul@5> <h1@6>"
            );
        yield return () =>
            (
                "y<input>y<b></b><b></td><blockquote>x<br k=0><nobr k=0><em>y ",
                "<head@0> <body@0> \"y\" <input@1> \"y\" <b@1> <b@1> <blockquote@2> \"x\" <br@3[k=0]> <nobr@3[k=0]> <em@4> \"y \""
            );
        yield return () =>
            (" </tr><td><div>y</pre>x<font><b k=0></b>", "<head@0> <body@0> <div@1> \"yx\" <font@2> <b@3[k=0]>");
        yield return () =>
            (
                "</li><table></em></nobr></i><i><textarea>a=1</b>a=1</ul>a=1",
                "<head@0> <body@0> <i@1> <textarea@2> \"a=1</b>a=1</ul>a=1\" <table@1>"
            );
        yield return () => ("</u></b><font><pre></ul><b><td></b>", "<head@0> <body@0> <font@1> <pre@2> <b@3>");
        yield return () =>
            (
                "<li><table>a=1<u><strong></big></b><li k=0>",
                "<head@0> <body@0> <li@1> \"a=1\" <u@2> <strong@3> <li@4[k=0]> <table@2>"
            );
        yield return () =>
            (
                "</em><b k=1><h1 k=0></i><blockquote> <p k=1></u>y<pre><tr><td></pre><!--c-->",
                "<head@0> <body@0> <b@1[k=1]> <h1@2[k=0]> <blockquote@3> \" \" <p@4[k=1]> \"y\" <pre@4> <!--c-->"
            );
        yield return () =>
            ("<tr>y<ul></p><b><li><b>a=1</button>", "<head@0> <body@0> \"y\" <ul@1> <p@2> <b@2> <li@3> <b@4> \"a=1\"");
        yield return () =>
            (
                "<td></u></em><!--c--></pre><b></b><!--c--><ul></strong><ul k=1></caption>xa=1y",
                "<head@0> <body@0> <!--c--> <b@1> <!--c--> <ul@1> <ul@2[k=1]> \"xa=1y\""
            );
        yield return () =>
            (
                "<table></b><b><!--c--></caption></code><strong>",
                "<head@0> <body@0> <b@1> <!--c--> <strong@2> <table@1>"
            );
        yield return () =>
            (
                "<i><!--c--></font></strong><dd><table><blockquote><strong><object><table> <svg></title>",
                "<head@0> <body@0> <i@1> <!--c--> <dd@2> <blockquote@3> <strong@4> <object@5> <table@3> <svg@3/svg> <table@3> \" \""
            );
        yield return () =>
            (
                "<a></tbody></em><caption></option><!--c--></b><s k=1>a=1<blockquote>x a=1<input></ul>",
                "<head@0> <body@0> <a@1> <!--c--> <s@2[k=1]> \"a=1\" <blockquote@3> \"x a=1\" <input@4>"
            );
        yield return () => ("y<!--c--><em><h1></hr></b><h1>", "<head@0> <body@0> \"y\" <!--c--> <em@1> <h1@2> <h1@2>");
        yield return () =>
            (
                "<hr><big k=1>x<caption></b></tr><font k=0><head></ul><p></code>",
                "<head@0> <body@0> <hr@1> <big@1[k=1]> \"x\" <font@2[k=0]> <p@3>"
            );
        yield return () => ("</td>a=1</col><tr k=1> <p>a=1<b>", "<head@0> <body@0> \"a=1 \" <p@1> \"a=1\" <b@2>");
        yield return () => ("</big>a=1</big><a>", "<head@0> <body@0> \"a=1\" <a@1>");
        yield return () =>
            (
                "</tr>a=1</b><a k=0><!--c--></b><b></b> x<blockquote> <br><ul></b>",
                "<head@0> <body@0> \"a=1\" <a@1[k=0]> <!--c--> <b@2> \" x\" <blockquote@2> \" \" <br@3> <ul@3>"
            );
        yield return () =>
            (
                "</form><caption><b><li><caption><font><table></nobr><svg><s><b></s>",
                "<head@0> <body@0> <b@1> <li@2> <font@3> <svg@4/svg> <s@4> <b@5> <table@4>"
            );
        yield return () =>
            (
                "y<tr></hr><big></blockquote></em></blockquote><big><option k=1><li></pre></big>y</col></p><nobr></dt>",
                "<head@0> <body@0> \"y\" <big@1> <big@2> <option@3[k=1]> <li@2> <big@3> \"y\" <p@3> <nobr@3>"
            );
        yield return () =>
            (
                "<b></font><img>x</b><!--c--><b></ul></b><li></b></a><strong>",
                "<head@0> <body@0> <b@1> <img@2> \"x\" <!--c--> <b@1> <li@1> <strong@2>"
            );
        yield return () => ("<ul><a></blockquote><td></em><strong>", "<head@0> <body@0> <ul@1> <a@2> <strong@3>");
        yield return () => ("</a><b><a><strong></caption></i></head>", "<head@0> <body@0> <b@1> <a@2> <strong@3>");
        yield return () =>
            (
                " </b></caption></b></div>x<font><center k=1><blockquote><body></u>xx</b></u>",
                "<head@0> <body@0> \"x\" <font@1> <center@2[k=1]> <blockquote@3> \"xx\""
            );
        yield return () =>
            (
                "<s>y</p><i k=0></nobr>a=1</em></nobr><body><nobr><s><blockquote><b> </tbody>",
                "<head@0> <body@0> <s@1> \"y\" <p@2> <i@2[k=0]> \"a=1\" <nobr@3> <s@4> <blockquote@5> <b@6> \" \""
            );
        yield return () =>
            (
                "<tr k=1></marquee><code></pre> <tr><pre>x</font>y</big><p></b><b></li>",
                "<head@0> <body@0> <code@1> \" \" <pre@2> \"xy\" <p@3> <b@4>"
            );
        yield return () =>
            (
                "a=1</h1><!--c--></caption><b></p><big></b><h1>y</div><code><li><!--c-->",
                "<head@0> <body@0> \"a=1\" <!--c--> <b@1> <p@2> <big@2> <h1@1> <big@2> \"y\" <code@3> <li@4> <!--c-->"
            );
        yield return () => ("</b></head><select></b></table>", "<head@0> <body@0> <select@1>");
        yield return () => ("y<caption k=1></em></font>", "<head@0> <body@0> \"y\"");
        yield return () =>
            (
                "</tbody></dd></b><b k=0><input><em></blockquote><colgroup>",
                "<head@0> <body@0> <b@1[k=0]> <input@2> <em@2>"
            );
        yield return () => ("</strong><textarea><b></pre>x", "<head@0> <body@0> <textarea@1> \"<b></pre>x\"");
        yield return () =>
            (
                "<button></td>y</td></font>x<!--c--><b></b></title></big></font><nobr>",
                "<head@0> <body@0> <button@1> \"yx\" <!--c--> <b@2> <nobr@2>"
            );
        yield return () =>
            (
                "<object><strong></b><pre><b><nobr></b><!--c--><html>y</thead><!--c--><em></big><blockquote><title><!--c-->",
                "<head@0> <body@0> <object@1> <strong@2> <pre@3> <b@4> <nobr@5> <!--c--> <nobr@4> \"y\" <!--c--> <em@5> <blockquote@6> <title@7> \"<!--c-->\""
            );
        yield return () =>
            ("<strong></b><font><!--c-->a=1x<s></hr>", "<head@0> <body@0> <strong@1> <font@2> <!--c--> \"a=1x\" <s@3>");
        yield return () =>
            ("<blockquote></strong></object><i> <b>", "<head@0> <body@0> <blockquote@1> <i@2> \" \" <b@3>");
        yield return () =>
            (
                "<strong></b><em></b> </big></b><ul></h1><blockquote><b></u>",
                "<head@0> <body@0> <strong@1> <em@2> \" \" <ul@3> <blockquote@4> <b@5>"
            );
        yield return () =>
            (
                "<table><b><caption></s><strong><img><s>y",
                "<head@0> <body@0> <b@1> <table@1> <caption@2> <strong@3> <img@4> <s@4> \"y\""
            );
        yield return () =>
            (
                "</s></font></a> <a><ul></font></pre><table></li><col></table>a=1 </code>",
                "<head@0> <body@0> <a@1> <ul@2> <table@3> <colgroup@4> <col@5> \"a=1 \""
            );
        yield return () =>
            (
                " </b><b><b></big></code><em></ul><strong></blockquote><ruby>",
                "<head@0> <body@0> <b@1> <b@2> <em@3> <strong@4> <ruby@5>"
            );
        yield return () => ("<caption><i>y</big></b><!--c--></nobr></pre>", "<head@0> <body@0> <i@1> \"y\" <!--c-->");
        yield return () => (" </s></i></li><!--c-->", "<head@0> <body@0>");
        yield return () => ("y<b><b k=0> <dt>", "<head@0> <body@0> \"y\" <b@1> <b@2[k=0]> \" \" <dt@3>");
        yield return () => ("</p></ul></a></b>", "<head@0> <body@0>");
        yield return () =>
            (
                "<a><col></input><b><!--c--></foreignObject><ul>a=1",
                "<head@0> <body@0> <a@1> <b@2> <!--c--> <ul@3> \"a=1\""
            );
        yield return () => ("a=1</b></ul><s></td>", "<head@0> <body@0> \"a=1\" <s@1>");
        yield return () =>
            (
                "<u></em><font></font> <div></table>x</b><i k=0>x</b>",
                "<head@0> <body@0> <u@1> <font@2> \" \" <div@2> \"x\" <i@3[k=0]> \"x\""
            );
        yield return () =>
            (" </strong></b><li><pre><b></nobr><b></foreignObject>", "<head@0> <body@0> <li@1> <pre@2> <b@3> <b@4>");
        yield return () => ("</input></b><b></li>", "<head@0> <body@0> <b@1>");
        yield return () =>
            (
                "<head k=0></a><em></b>y</big><foreignObject><blockquote><!--c--><pre><font></b>x</li></head>",
                "<head@0[k=0]> <body@0> <em@1> \"y\" <foreignobject@2> <blockquote@3> <!--c--> <pre@4> <font@5> \"x\""
            );
        yield return () => ("</code></rt><font><tr>x </b> <b></tr></b>", "<head@0> <body@0> <font@1> \"x  \" <b@2>");
        yield return () =>
            (
                "<h1 k=0></b>x<b></caption></b>x </pre><a><title k=1></code></b><pre k=1>",
                "<head@0> <body@0> <h1@1[k=0]> \"x\" <b@2> \"x \" <a@2> <title@3[k=1]> \"</code></b><pre k=1>\""
            );
        yield return () =>
            (
                "</table></blockquote><b></li></blockquote>a=1<big><i></img></u></pre>",
                "<head@0> <body@0> <b@1> \"a=1\" <big@2> <i@3>"
            );
        yield return () => ("<table> y</div>", "<head@0> <body@0> \" y\" <table@1>");
        yield return () => ("</b></select></strong></caption>", "<head@0> <body@0>");
        yield return () => ("<em k=0></b></s><u>", "<head@0> <body@0> <em@1[k=0]> <u@2>");
        yield return () =>
            (
                "</head></b><!--c--> </caption></u></p><dd></div></strong></i>",
                "<head@0> <!--c--> \" \" <body@0> <dd@1>"
            );
        yield return () =>
            (
                "</big><html><input></foreignObject><strong><code k=0><applet><b>",
                "<head@0> <body@0> <input@1> <strong@1> <code@2[k=0]> <applet@3> <b@4>"
            );
        yield return () =>
            (
                "<code>a=1<b><ul><pre>y<li></ul><li><button><b>",
                "<head@0> <body@0> <code@1> \"a=1\" <b@2> <ul@3> <pre@4> \"y\" <li@5> <li@3> <button@4> <b@5>"
            );
        yield return () =>
            (
                "y</big></a></code><tr></a><nobr><font><b k=1><ul><li></table><pre></table><strong k=1><i><u>",
                "<head@0> <body@0> \"y\" <nobr@1> <font@2> <b@3[k=1]> <ul@4> <li@5> <pre@6> <strong@7[k=1]> <i@8> <u@9>"
            );
        yield return () =>
            (
                "</b><b><b k=0><tr k=1>a=1</td><ul><ul k=1>",
                "<head@0> <body@0> <b@1> <b@2[k=0]> \"a=1\" <ul@3> <ul@4[k=1]>"
            );
        yield return () =>
            (
                "</li><font k=1>y<caption><b><!--c--><td></div><table><strong><code></b></strong>",
                "<head@0> <body@0> <font@1[k=1]> \"y\" <b@2> <!--c--> <strong@3> <code@4> <table@3>"
            );
        yield return () =>
            (
                "<ul></u><ul><u></p></b><!--c-->y</b></nobr>",
                "<head@0> <body@0> <ul@1> <ul@2> <u@3> <p@4> <!--c--> \"y\""
            );
        yield return () =>
            (
                "</b>x<blockquote></font><rt><strong></colgroup></s></b></b> <b></b>y<i>",
                "<head@0> <body@0> \"x\" <blockquote@1> <rt@2> <strong@3> \" \" <b@4> \"y\" <i@4>"
            );
        yield return () =>
            (
                "</strong></a></ul><s k=1> </blockquote></blockquote></b><code k=0></b></b>x<s></ruby></em></font>",
                "<head@0> <body@0> <s@1[k=1]> \" \" <code@2[k=0]> \"x\" <s@3>"
            );
        yield return () => ("y</a>x</tr></em>x", "<head@0> <body@0> \"yxx\"");
        yield return () =>
            (
                "<option><s><nobr><caption><br k=0></p><svg><i>",
                "<head@0> <body@0> <option@1> <s@2> <nobr@3> <br@4[k=0]> <p@4> <svg@4/svg> <i@4>"
            );
        yield return () =>
            (
                "</strong></b><ul><h1></h1>x</b><a></code></b><b>x",
                "<head@0> <body@0> <ul@1> <h1@2> \"x\" <a@2> <b@3> \"x\""
            );
        yield return () =>
            (
                "</nobr><b></a>a=1<u></u><i><tr k=1>y<!--c-->",
                "<head@0> <body@0> <b@1> \"a=1\" <u@2> <i@2> \"y\" <!--c-->"
            );
        yield return () =>
            ("<b></strong><strong></b></b></u></a>x", "<head@0> <body@0> <b@1> <strong@2> <strong@1> \"x\"");
        yield return () =>
            (
                "</b><textarea></caption><select><caption>xy<code></td><hr k=0><strong></em></b></h1></a></strong>",
                "<head@0> <body@0> <textarea@1> \"</caption><select><caption>xy<code></td><hr k=0><strong></em></b></h1></a></strong>\""
            );
        yield return () =>
            ("<a><b><b></strong><blockquote>a=1<td>y", "<head@0> <body@0> <a@1> <b@2> <b@3> <blockquote@4> \"a=1y\"");
        yield return () =>
            ("</h1></h1> <ul><nobr k=0></code></table><button>", "<head@0> <body@0> <ul@1> <nobr@2[k=0]> <button@3>");
        yield return () =>
            (
                "<!--c--><code></b></b> </code> </td><b k=0></a></blockquote><ul></template><ul k=1><ul>",
                "<head@0> <body@0> <code@1> \" \" \" \" <b@1[k=0]> <ul@2> <ul@3[k=1]> <ul@4>"
            );
        yield return () =>
            ("</b><pre><td>y</td><col></s><!--c--><font>", "<head@0> <body@0> <pre@1> \"y\" <!--c--> <font@2>");
        yield return () =>
            (
                "</font><big><td>y<blockquote></code><div></a><!--c--></h1></rt><u><b></font></tr>",
                "<head@0> <body@0> <big@1> \"y\" <blockquote@2> <div@3> <!--c--> <u@4> <b@5>"
            );
        yield return () =>
            (
                "<p>y<tr><b></code><font><div><tr><div><b><code><!--c--></b><b><h1><b>",
                "<head@0> <body@0> <p@1> \"y\" <b@2> <font@3> <div@1> <div@2> <b@3> <font@4> <b@5> <code@6> <!--c--> <code@5> <b@6> <h1@7> <b@8>"
            );
        yield return () =>
            (
                "<svg>xy</strong></tr><!--c--></tr><!--c-->y",
                "<head@0> <body@0> <svg@1/svg> \"xy\" <!--c--> <!--c--> \"y\""
            );
        yield return () =>
            (
                "x<b><a></dt><!--c--><b k=1><a><b>y<li><big><big>",
                "<head@0> <body@0> \"x\" <b@1> <a@2> <!--c--> <b@3[k=1]> <b@2[k=1]> <a@3> <b@4> \"y\" <li@5> <big@6> <big@7>"
            );
        yield return () =>
            (
                "</div></li><nobr></td><b></b></td>a=1</u><th><b></tr>a=1",
                "<head@0> <body@0> <nobr@1> <b@2> \"a=1\" <b@2> \"a=1\""
            );
        yield return () =>
            (
                "<!--c--><dt></li><a>a=1<caption k=1></nobr></blockquote><!--c-->",
                "<head@0> <body@0> <dt@1> <a@2> \"a=1\" <!--c-->"
            );
        yield return () => ("</td>x</p>x", "<head@0> <body@0> \"x\" <p@1> \"x\"");
        yield return () =>
            (
                "<rt></object><b><b k=1><nobr><code><code><b><font k=1><i>",
                "<head@0> <body@0> <rt@1> <b@2> <b@3[k=1]> <nobr@4> <code@5> <code@6> <b@7> <font@8[k=1]> <i@9>"
            );
        yield return () =>
            (
                "<i></a><s><li></u></td><b k=1> <em><p k=1></b><a>y<em><strong></nobr>",
                "<head@0> <body@0> <i@1> <s@2> <li@3> <b@4[k=1]> \" \" <em@5> <em@4> <p@5[k=1]> <b@6[k=1]> <a@6> \"y\" <em@7> <strong@8>"
            );
        yield return () => ("<hr><big></em><li></dt><b></s><b>", "<head@0> <body@0> <hr@1> <big@1> <li@2> <b@3> <b@4>");
        yield return () => ("</thead><ul></s>y</nobr>", "<head@0> <body@0> <ul@1> \"y\"");
        yield return () =>
            (
                "<pre><p><s><div></td></tr></object><input>y</a><pre><tr></li>x<table>a=1<td k=1>",
                "<head@0> <body@0> <pre@1> <p@2> <s@3> <div@2> <s@3> <input@4> \"y\" <pre@4> \"xa=1\" <table@5> <tbody@6> <tr@7> <td@8[k=1]>"
            );
        yield return () =>
            (
                "</form></b></b></b></p><a k=0><center><!--c--><u k=0></b><div k=0><!--c--></b><u></blockquote>",
                "<head@0> <body@0> <a@1[k=0]> <center@2> <!--c--> <u@3[k=0]> <div@4[k=0]> <!--c--> <u@5>"
            );
        yield return () =>
            (
                "x<b></b>a=1<rt><font></b><b></b><caption></b><b></ul>  <b k=0></font>",
                "<head@0> <body@0> \"x\" <b@1> \"a=1\" <rt@1> <font@2> <b@3> <b@3> \"  \" <b@4[k=0]>"
            );
        yield return () =>
            (
                "</select></ul><s><b>a=1</big>y</b><b>a=1</font>x</ul><em>",
                "<head@0> <body@0> <s@1> <b@2> \"a=1y\" <b@2> \"a=1x\" <em@3>"
            );
        yield return () =>
            (
                "</b></strong><div><dd></big><font><li></i> a=1<p k=0>y<code k=1>",
                "<head@0> <body@0> <div@1> <dd@2> <font@3> <li@4> \" a=1\" <p@5[k=0]> \"y\" <code@6[k=1]>"
            );
        yield return () =>
            (
                "<foreignObject>y<big k=1>y<i></b><blockquote>x</td><font></h1></font>",
                "<head@0> <body@0> <foreignobject@1> \"y\" <big@2[k=1]> \"y\" <i@3> <blockquote@4> \"x\" <font@5>"
            );
        yield return () => ("<b></code>y</b></div><b><b></u>", "<head@0> <body@0> <b@1> \"y\" <b@1> <b@2>");
        yield return () =>
            (
                "<b><u><code><b>x</b><blockquote></font><p></s>y</b></code></dt>a=1<strong k=1></i>",
                "<head@0> <body@0> <b@1> <u@2> <code@3> <b@4> \"x\" <u@1> <code@2> <blockquote@2> <code@3> <b@4> <p@3> <code@4> <b@5> \"y\" \"a=1\" <strong@4[k=1]>"
            );
        yield return () =>
            (
                "<b><i><!--c--></font><table><tr></b> <s k=0></b>x<code>",
                "<head@0> <body@0> <b@1> <i@2> <!--c--> <s@3[k=0]> \"x\" <code@4> <table@3> <tbody@4> <tr@5> \" \""
            );
        yield return () =>
            (
                "<b k=1>a=1yx<b> <center><i><b><pre></i><b><div>",
                "<head@0> <body@0> <b@1[k=1]> \"a=1yx\" <b@2> \" \" <center@3> <i@4> <b@5> <b@4> <pre@5> <i@6> <b@6> <div@7>"
            );
        yield return () =>
            ("y </a><em></b><b>a=1<em><nobr></font>", "<head@0> <body@0> \"y \" <em@1> <b@2> \"a=1\" <em@3> <nobr@4>");
        yield return () => ("</tr></i><head><u><u><tr> ", "<head@0> <body@0> <u@1> <u@2> \" \"");
        yield return () =>
            (
                "<b><b> </ul><!--c--></ul>a=1</b>xx<b>",
                "<head@0> <body@0> <b@1> <b@2> \" \" <!--c--> \"a=1\" \"xx\" <b@2>"
            );
        yield return () => ("<dd></applet><big><object>", "<head@0> <body@0> <dd@1> <big@2> <object@3>");
        yield return () =>
            (
                "a=1<i></nobr><li><big><body></table></b><b><b></b>",
                "<head@0> <body@0> \"a=1\" <i@1> <li@2> <big@3> <b@4> <b@5>"
            );
        yield return () =>
            (
                " </strong></font>x</title></em></code><b> <big></div>a=1</pre>",
                "<head@0> <body@0> \"x\" <b@1> \" \" <big@2> \"a=1\""
            );
        yield return () => ("</u></col></big><big>", "<head@0> <body@0> <big@1>");
        yield return () =>
            (
                "</li><code><code></caption> <em><table></u><pre></th></table></blockquote><nobr></big>",
                "<head@0> <body@0> <code@1> <code@2> \" \" <em@3> <pre@4> <table@4> <nobr@4>"
            );
        yield return () =>
            (
                "<b></blockquote><b><div k=0></nobr></em></i><tr>x<code k=0> <b>",
                "<head@0> <body@0> <b@1> <b@2> <div@3[k=0]> \"x\" <code@4[k=0]> \" \" <b@5>"
            );
        yield return () =>
            (
                "<blockquote></nobr></caption><code></b></big><b k=1>a=1</b></s><b>y<em>x",
                "<head@0> <body@0> <blockquote@1> <code@2> <b@3[k=1]> \"a=1\" <b@3> \"y\" <em@4> \"x\""
            );
        yield return () =>
            (
                "</i></blockquote>x</html></center><li><s><div><tbody k=1><div></td><i><s k=1>",
                "<head@0> <body@0> \"x\" <li@1> <s@2> <div@3> <div@4> <i@5> <s@6[k=1]>"
            );
        yield return () => ("<li></h1>a=1</strong> ", "<head@0> <body@0> <li@1> \"a=1 \"");
        yield return () =>
            (
                " <b></tr></big><b></b><div></textarea></b></table></caption></big><nobr><!--c--><s>",
                "<head@0> <body@0> <b@1> <b@2> <div@1> <b@2> <nobr@2> <!--c--> <s@3>"
            );
        yield return () => ("</a></u></blockquote></b></code>", "<head@0> <body@0>");
        yield return () =>
            (
                "<colgroup></u></b><pre></object></font>y</i><font><!--c-->",
                "<head@0> <body@0> <pre@1> \"y\" <font@2> <!--c-->"
            );
        yield return () => ("<code><b></nobr></em>", "<head@0> <body@0> <code@1> <b@2>");
        yield return () => ("</li><s k=0>y<u>", "<head@0> <body@0> <s@1[k=0]> \"y\" <u@2>");
        yield return () =>
            (
                "</nobr><b k=1></u><!--c--></code> </td></h1><i> <td></table></p><!--c--></strong><b><strong>",
                "<head@0> <body@0> <b@1[k=1]> <!--c--> \" \" <i@2> \" \" <p@3> <!--c--> <b@3> <strong@4>"
            );
        yield return () => ("<big><pre><button><b></rt>", "<head@0> <body@0> <big@1> <pre@2> <button@3> <b@4>");
        yield return () =>
            (
                "</ul><li k=1><table><th></caption></blockquote></table><b><pre></i><!--c--><b></b></table>",
                "<head@0> <body@0> <li@1[k=1]> <table@2> <tbody@3> <tr@4> <th@5> <b@2> <pre@3> <!--c--> <b@4>"
            );
        yield return () =>
            (
                "<ul>a=1<b></pre>y</title></head></option><pre></u>",
                "<head@0> <body@0> <ul@1> \"a=1\" <b@2> \"y\" <pre@3>"
            );
        yield return () =>
            (
                "</blockquote>y</s></table></b><b k=1></select> </blockquote></font>",
                "<head@0> <body@0> \"y\" <b@1[k=1]> \" \""
            );
        yield return () =>
            (
                "<table><u></strong></caption><tr></blockquote><blockquote k=1></p><!--c--></i></u> <!--c--></div>y",
                "<head@0> <body@0> <u@1> <blockquote@1[k=1]> <p@2> <!--c--> \" \" <!--c--> \"y\" <table@1> <tbody@2> <tr@3>"
            );
        yield return () =>
            ("</a><u>y</caption><h1><!--c--><tr><font><col>", "<head@0> <body@0> <u@1> \"y\" <h1@2> <!--c--> <font@3>");
        yield return () =>
            (
                "</strong></blockquote><a><form><b></s></dd></foreignObject><textarea k=1><title><u><col><a></strong></nobr><b><strong>",
                "<head@0> <body@0> <a@1> <form@2> <b@3> <textarea@4[k=1]> \"<title><u><col><a></strong></nobr><b><strong>\""
            );
        yield return () =>
            ("</b></p></s></b>a=1</b> a=1a=1<code><b>y</b>", "<head@0> <body@0> \"a=1 a=1a=1\" <code@1> <b@2> \"y\"");
        yield return () => ("<nobr><img></font>a=1</code>", "<head@0> <body@0> <nobr@1> <img@2> \"a=1\"");
        yield return () =>
            (
                "<code>y<pre> x<s><hr></select></b></u>y<i></ul><body k=1>",
                "<head@0> <body@0[k=1]> <code@1> \"y\" <pre@2> \" x\" <s@3> <hr@4> \"y\" <i@4>"
            );
        yield return () => ("</tr></em><a k=0>a=1</b><b k=1>", "<head@0> <body@0> <a@1[k=0]> \"a=1\" <b@2[k=1]>");
        yield return () =>
            (
                "<caption><a> <b><i></select><em>y<b></td>",
                "<head@0> <body@0> <a@1> \" \" <b@2> <i@3> <em@4> \"y\" <b@5>"
            );
        yield return () =>
            (
                "</s><p>x</tr><div><big></b>ya=1</li></table><strong>y</em><strong>x</u>",
                "<head@0> <body@0> <p@1> \"x\" <div@1> <big@2> \"ya=1\" <strong@3> \"y\" <strong@4> \"x\""
            );
        yield return () =>
            (
                "</font></a></s> <b><table>x</strong></em><b><s k=1><blockquote></a><body><code></s>",
                "<head@0> <body@0> <b@1> \"x\" <b@2> <s@3[k=1]> <blockquote@3> <s@4[k=1]> <code@5> <table@2>"
            );
        yield return () =>
            (
                "</em><b><object></s><b></em></b>yx <input><nobr><b k=0></colgroup><br>",
                "<head@0> <body@0> <b@1> <object@2> <b@3> \"yx \" <input@3> <nobr@3> <b@4[k=0]> <br@5>"
            );
        yield return () =>
            (
                "<b><b><big><li></table><!--c--><html> </strong><b><p><b><font> y",
                "<head@0> <body@0> <b@1> <b@2> <big@3> <li@4> <!--c--> \" \" <b@5> <p@6> <b@7> <font@8> \" y\""
            );
        yield return () =>
            (
                "<b><i><thead><em>a=1a=1</li><big></nobr></center><div><b></b></object>x",
                "<head@0> <body@0> <b@1> <i@2> <em@3> \"a=1a=1\" <big@4> <div@5> <b@6> \"x\""
            );
        yield return () => ("<b></textarea>x</colgroup></caption>a=1<u>", "<head@0> <body@0> <b@1> \"xa=1\" <u@2>");
        yield return () =>
            ("</div></li><a></h1>y<b><blockquote>", "<head@0> <body@0> <a@1> \"y\" <b@2> <blockquote@3>");
        yield return () =>
            ("</b></colgroup><a k=0></s>x</pre><big></h1>", "<head@0> <body@0> <a@1[k=0]> \"x\" <big@2>");
        yield return () =>
            (
                "<b><nobr>y<textarea></code>a=1</b><td>x</caption><blockquote>",
                "<head@0> <body@0> <b@1> <nobr@2> \"y\" <textarea@3> \"</code>a=1</b><td>x</caption><blockquote>\""
            );
        yield return () =>
            (
                "</dd>a=1</big></form><p></ul><div> <p k=1></p><caption>xx</code><code>",
                "<head@0> <body@0> \"a=1\" <p@1> <div@1> \" \" <p@2[k=1]> \"xx\" <code@2>"
            );
        yield return () =>
            (
                "<b></b></h1>a=1</tr><img><blockquote k=1></p></b>y</foreignObject> </h1> <body>",
                "<head@0> <body@0> <b@1> \"a=1\" <img@1> <blockquote@1[k=1]> <p@2> \"y  \""
            );
        yield return () =>
            (
                "</body><table>a=1y</b></b><code><foreignObject></a></a><a> </u>",
                "<head@0> <body@0> \"a=1y\" <code@1> <foreignobject@2> <a@3> \" \" <table@1>"
            );
        yield return () =>
            (
                "a=1<b></pre><!--c--><body></h1><pre k=0><font>",
                "<head@0> <body@0> \"a=1\" <b@1> <!--c--> <pre@2[k=0]> <font@3>"
            );
        yield return () =>
            ("</blockquote>x</b><!--c--><blockquote><li>", "<head@0> <body@0> \"x\" <!--c--> <blockquote@1> <li@2>");
        yield return () =>
            (
                "<b><b></big></td><table><i><b></b>a=1</strong></b></h1>a=1y",
                "<head@0> <body@0> <b@1> <b@2> <i@3> <b@4> \"a=1a=1y\" <table@3>"
            );
        yield return () =>
            (
                "<table k=0></tr><em><b><b><font k=1>a=1a=1</u><!--c--></td>",
                "<head@0> <body@0> <em@1> <b@2> <b@3> <font@4[k=1]> \"a=1a=1\" <!--c--> <table@1[k=0]>"
            );
        yield return () =>
            (
                "</p></h1><b><tr></a><b><caption></td> a=1<li><td k=1>x<u></s>",
                "<head@0> <body@0> <b@1> <b@2> \" a=1\" <li@3> \"x\" <u@4>"
            );
        yield return () =>
            ("<p><!--c--><code></template><caption>ya=1", "<head@0> <body@0> <p@1> <!--c--> <code@2> \"ya=1\"");
        yield return () =>
            (
                "<strong><thead><blockquote><ul></b><div k=0></div><div></b>",
                "<head@0> <body@0> <strong@1> <blockquote@2> <ul@3> <div@4[k=0]> <div@4>"
            );
        yield return () =>
            ("</s><td k=1><div>a=1x</u></code>a=1y<pre></ul>", "<head@0> <body@0> <div@1> \"a=1xa=1y\" <pre@2>");
        yield return () =>
            (
                "</center></caption></font><td>x<li>y<b><code><h1><code>x<font><dd>",
                "<head@0> <body@0> \"x\" <li@1> \"y\" <b@2> <code@3> <h1@4> <code@5> \"x\" <font@6> <dd@7>"
            );
        yield return () => ("</table><th></nobr><s>", "<head@0> <body@0> <s@1>");
        yield return () =>
            ("<div></td><b></b>x</i></template><b></ul></pre>", "<head@0> <body@0> <div@1> <b@2> \"x\" <b@2>");
        yield return () =>
            (
                "<svg>y<b></blockquote>y</caption><nobr></div>",
                "<head@0> <body@0> <svg@1/svg> \"y\" <b@1> \"y\" <nobr@2>"
            );
        yield return () => ("</b>yy<!--c--></ul></b><caption>", "<head@0> <body@0> \"yy\" <!--c-->");
        yield return () => ("a=1</option>xy", "<head@0> <body@0> \"a=1xy\"");
        yield return () =>
            (
                "</ul><ul><u k=1> </ul><tr></b><b>a=1<b><code></b> <big></a>",
                "<head@0> <body@0> <ul@1> <u@2[k=1]> \" \" <u@1[k=1]> <b@2> \"a=1\" <b@3> <code@4> <code@3> \" \" <big@4>"
            );
        yield return () =>
            ("</td>x<b k=1><b k=0></b>a=1</b></code></big>", "<head@0> <body@0> \"x\" <b@1[k=1]> <b@2[k=0]> \"a=1\"");
        yield return () => ("<b><big></th><a k=0>", "<head@0> <body@0> <b@1> <big@2> <a@3[k=0]>");
        yield return () => ("ya=1x<b><body></nobr><strong>", "<head@0> <body@0> \"ya=1x\" <b@1> <strong@2>");
        yield return () =>
            (
                "</select></u> <tr></template>ya=1</foreignObject><table></applet><pre>y",
                "<head@0> <body@0> \"ya=1\" <pre@1> \"y\" <table@1>"
            );
        yield return () => ("x</pre><u><big>", "<head@0> <body@0> \"x\" <u@1> <big@2>");
        yield return () =>
            (
                "</b>x</nobr> </b></s> <!--c--></select><u><col></a></b><b k=0>",
                "<head@0> <body@0> \"x  \" <!--c--> <u@1> <b@2[k=0]>"
            );
        yield return () => (" <h1><html>y</pre><nobr></tr><code>", "<head@0> <body@0> <h1@1> \"y\" <nobr@2> <code@3>");
        yield return () =>
            (
                "<b k=1>y</pre><a> </b></blockquote></a><ruby> <div><option><font></code>",
                "<head@0> <body@0> <b@1[k=1]> \"y\" <a@2> \" \" <ruby@1> \" \" <div@2> <option@3> <font@4>"
            );
        yield return () =>
            (
                "<b><s></caption>a=1</table><li><textarea><em><strong>y<b k=1><img><dt>y",
                "<head@0> <body@0> <b@1> <s@2> \"a=1\" <li@3> <textarea@4> \"<em><strong>y<b k=1><img><dt>y\""
            );
        yield return () =>
            (
                "<font><body><a k=1>x<tbody></b></s></strong><b><b><option><foreignObject k=0><nobr></div>",
                "<head@0> <body@0> <font@1> <a@2[k=1]> \"x\" <b@3> <b@4> <option@5> <foreignobject@6[k=0]> <nobr@7>"
            );
        yield return () => ("x<hr></code></pre>", "<head@0> <body@0> \"x\" <hr@1>");
        yield return () =>
            (
                "<strong></form><!--c--><textarea><h1>y</code>a=1</code>x",
                "<head@0> <body@0> <strong@1> <!--c--> <textarea@2> \"<h1>y</code>a=1</code>x\""
            );
        yield return () =>
            (
                "<svg> <pre><b></tr><head k=0></font><rt><b></b>a=1</b><i k=1>",
                "<head@0> <body@0> <svg@1/svg> \" \" <pre@1> <b@2> <rt@3> <b@4> \"a=1\" <i@2[k=1]>"
            );
        yield return () =>
            (" <tr k=1></a>y</code>x</html><nobr></button></b></b>", "<head@0> <body@0> \"yx\" <nobr@1>");
        yield return () =>
            ("<i k=1><b></blockquote></s></strong><select>", "<head@0> <body@0> <i@1[k=1]> <b@2> <select@3>");
        yield return () =>
            (
                "<caption k=1><b><table><b k=0></h1></s></dt><big k=0><b>y<div k=0>",
                "<head@0> <body@0> <b@1> <b@2[k=0]> <big@3[k=0]> <b@4> \"y\" <div@5[k=0]> <table@2>"
            );
        yield return () =>
            (
                "</dd></nobr><div><b></pre><ul> <code><em><div><div><title><marquee><em></b></dd><!--c-->",
                "<head@0> <body@0> <div@1> <b@2> <ul@3> \" \" <code@4> <em@5> <div@6> <div@7> <title@8> \"<marquee><em></b></dd><!--c-->\""
            );
        yield return () =>
            (
                "<b></tr><i k=1><b><center><!--c--></b><table><strong></ruby><s></u><s></em><b>",
                "<head@0> <body@0> <b@1> <i@2[k=1]> <b@3> <center@3> <b@4> <!--c--> <strong@4> <s@5> <s@6> <b@7> <table@4>"
            );
        yield return () =>
            ("<p></strong><b><big><a><em></s></h1></pre>", "<head@0> <body@0> <p@1> <b@2> <big@3> <a@4> <em@5>");
        yield return () =>
            (
                "</input><font><b> <img k=0></b><blockquote></marquee></ul><nobr>",
                "<head@0> <body@0> <font@1> <b@2> \" \" <img@3[k=0]> <blockquote@2> <nobr@3>"
            );
        yield return () =>
            (
                "<li>x<nobr><u></em></b></b><em></pre></nobr><s></s></li></b><marquee></table><col k=0>",
                "<head@0> <body@0> <li@1> \"x\" <nobr@2> <u@3> <em@4> <u@2> <em@3> <s@4> <u@1> <em@2> <marquee@3>"
            );
        yield return () => ("<tr><big></b><i>", "<head@0> <body@0> <big@1> <i@2>");
        yield return () =>
            (
                "</h1></input> <b><form><rt></table><pre>x<table k=0><code k=1></nobr>",
                "<head@0> <body@0> <b@1> <form@2> <rt@3> <pre@4> \"x\" <code@5[k=1]> <table@5[k=0]>"
            );
        yield return () =>
            (
                "<b><pre><caption></nobr><strong k=0></b></b>x<caption k=0></b></html><!--c--><pre>",
                "<head@0> <body@0> <b@1> <pre@1> <b@2> <strong@3[k=0]> <strong@2[k=0]> \"x\" <pre@3>"
            );
        yield return () => ("</dd></b><b>a=1</li>", "<head@0> <body@0> <b@1> \"a=1\"");
        yield return () =>
            ("<b><div></b></blockquote><object></textarea>", "<head@0> <body@0> <b@1> <div@1> <b@2> <object@2>");
        yield return () =>
            ("</em><nobr></a><p></em></tr></form> <code k=0>", "<head@0> <body@0> <nobr@1> <p@2> \" \" <code@3[k=0]>");
        yield return () =>
            ("<li><b>a=1<b></tr></td></u><object><b>", "<head@0> <body@0> <li@1> <b@2> \"a=1\" <b@3> <object@4> <b@5>");
        yield return () =>
            (
                "<nobr></font></big> <i></b><nobr><blockquote></b><center></i>",
                "<head@0> <body@0> <nobr@1> \" \" <i@2> <i@1> <nobr@2> <nobr@1> <blockquote@2> <i@3> <center@3> <i@4>"
            );
        yield return () => ("</i>a=1<code>x</code></b></strong><th>", "<head@0> <body@0> \"a=1\" <code@1> \"x\"");
        yield return () =>
            (
                "<code><b></object><!--c--></table><b><b><option>",
                "<head@0> <body@0> <code@1> <b@2> <!--c--> <b@3> <b@4> <option@5>"
            );
        yield return () =>
            ("</col><b><i>x</b><li></u>y<b>", "<head@0> <body@0> <b@1> <i@2> \"x\" <li@1> <i@2> \"y\" <b@3>");
        yield return () =>
            (
                "y</b></font></td></div><!--c--><div><tr></b><b k=1></div><s><b></body>",
                "<head@0> <body@0> \"y\" <!--c--> <div@1> <b@2[k=1]> <b@1[k=1]> <s@2> <b@3>"
            );
        yield return () => ("</li><table></col>xy<tr>", "<head@0> <body@0> \"xy\" <table@1> <tbody@2> <tr@3>");
        yield return () =>
            (
                "<colgroup></big>y<code>a=1 <tr><!--c--> </strong></blockquote>",
                "<head@0> <body@0> \"y\" <code@1> \"a=1 \" <!--c--> \" \""
            );
        yield return () => ("<!--c--></h1><p></b></b></title><tr></caption></b>", "<head@0> <body@0> <p@1>");
        yield return () =>
            (
                "<caption k=0></strong><em></rt>a=1</u></th><b></title></i><!--c-->a=1",
                "<head@0> <body@0> <em@1> \"a=1\" <b@2> <!--c--> \"a=1\""
            );
        yield return () =>
            (
                "a=1</p></strong></button><li></hr></blockquote><i><tr k=1>a=1y</a></big>",
                "<head@0> <body@0> \"a=1\" <p@1> <li@1> <i@2> \"a=1y\""
            );
        yield return () =>
            (
                "<ul><!--c--><strong>a=1<blockquote><i></b><form><u></marquee><strong k=1></b></u><b><big>",
                "<head@0> <body@0> <ul@1> <!--c--> <strong@2> \"a=1\" <blockquote@3> <i@4> <form@5> <u@6> <strong@7[k=1]> <strong@6[k=1]> <b@7> <big@8>"
            );
        yield return () =>
            (
                "<!--c-->a=1<i></nobr><strong k=1>y</b><h1></rt><!--c--></div><b><!--c--><b>",
                "<head@0> <body@0> \"a=1\" <i@1> <strong@2[k=1]> \"y\" <h1@3> <!--c--> <b@4> <!--c--> <b@5>"
            );
        yield return () =>
            (
                "<code></dd><div k=0><center></h1><big></code>x<option></table>x<b></b><code></td></pre> ",
                "<head@0> <body@0> <code@1> <div@1[k=0]> <code@2> <center@2> <code@3> <big@4> <big@3> \"x\" <option@4> \"x\" <b@5> <code@5> \" \""
            );
        yield return () =>
            (
                "<textarea>y</textarea><!--c--></u><h1><nobr>",
                "<head@0> <body@0> <textarea@1> \"y\" <!--c--> <h1@1> <nobr@2>"
            );
        yield return () =>
            (
                "a=1<blockquote><blockquote k=0><b></nobr><div><td k=0></i>",
                "<head@0> <body@0> \"a=1\" <blockquote@1> <blockquote@2[k=0]> <b@3> <div@4>"
            );
        yield return () =>
            (
                "</b><s><caption><i k=1></div><font><svg><font></a> ",
                "<head@0> <body@0> <s@1> <i@2[k=1]> <font@3> <svg@4/svg> <font@5/svg> \" \""
            );
        yield return () =>
            (
                "</foreignObject></td><big><!--c--><b k=1></caption><b><title><b k=0>a=1<div>x</h1>",
                "<head@0> <body@0> <big@1> <!--c--> <b@2[k=1]> <b@3> <title@4> \"<b k=0>a=1<div>x</h1>\""
            );
        yield return () =>
            (
                "<ul><!--c--></u><body></table></blockquote></pre><b></b></b></ul><em><li><!--c-->",
                "<head@0> <body@0> <ul@1> <!--c--> <b@2> <em@1> <li@2> <!--c-->"
            );
        yield return () =>
            (
                "</pre></h1> <b><dt><div k=0><pre><big></b></option></center>y",
                "<head@0> <body@0> <b@1> <dt@1> <b@2> <div@2[k=0]> <b@3> <pre@3> <b@4> <big@5> <big@4> \"y\""
            );
        yield return () =>
            (
                "<col></body><!--c-->y<a><head><big> <table></b></u></div> <li>",
                "<head@0> <body@0> \"y\" <a@1> <big@2> \" \" <li@3> <table@3> \" \" <!--c-->"
            );
        yield return () => ("</ul><head><a><!--c--><td></nobr>", "<head@0> <body@0> <a@1> <!--c-->");
        yield return () =>
            (
                "</nobr><!--c--></font><b><blockquote></big><nobr></caption><nobr></div> </object></div></u>",
                "<head@0> <body@0> <b@1> <blockquote@2> <nobr@3> <nobr@3> \" \""
            );
        yield return () => ("</p></ul><blockquote><strong k=1>", "<head@0> <body@0> <blockquote@1> <strong@2[k=1]>");
        yield return () =>
            ("</textarea><html><em></blockquote>a=1<code>y</b>", "<head@0> <body@0> <em@1> \"a=1\" <code@2> \"y\"");
        yield return () => ("</select><a></b><code></u>y", "<head@0> <body@0> <a@1> <code@2> \"y\"");
        yield return () => ("<pre>y</pre><i><b>", "<head@0> <body@0> <pre@1> \"y\" <i@1> <b@2>");
        yield return () => ("</code><ul><b><ul>a=1x</tr></tr>", "<head@0> <body@0> <ul@1> <b@2> <ul@3> \"a=1x\"");
        yield return () =>
            (
                "x</nobr></em><form></b><title></colgroup><p>",
                "<head@0> <body@0> \"x\" <form@1> <title@2> \"</colgroup><p>\""
            );
        yield return () =>
            ("<i><colgroup k=0></b>x<b k=1></div></body><em>", "<head@0> <body@0> <i@1> \"x\" <b@2[k=1]> <em@3>");
        yield return () => ("<!--c--></em> <!--c--> <tbody>a=1</em></b>", "<head@0> <body@0> \"a=1\"");
        yield return () =>
            (
                "<b k=0></p></center></caption></big><b>a=1</blockquote>",
                "<head@0> <body@0> <b@1[k=0]> <p@2> <b@2> \"a=1\""
            );
        yield return () => ("</nobr><!--c--></template></tr>a=1</font>", "<head@0> <body@0> \"a=1\"");
        yield return () =>
            (
                "<th></i><div></p></p></pre><b></html><h1><rt><div></button><pre>",
                "<head@0> <body@0> <div@1> <p@2> <p@2> <b@2> <h1@3> <rt@4> <div@5> <pre@6>"
            );
        yield return () =>
            (
                "</b>x</b> <ul k=0><table></b></b><s></caption></font><s k=1></b></b>",
                "<head@0> <body@0> \"x \" <ul@1[k=0]> <s@2> <s@3[k=1]> <table@2>"
            );
        yield return () =>
            (
                "<b></caption></pre></nobr><br k=1><table><!--c--></strong><p><font>",
                "<head@0> <body@0> <b@1> <br@2[k=1]> <p@2> <font@3> <table@2> <!--c-->"
            );
        yield return () =>
            (
                " <s></b><pre></tr><ul k=1><code>x<b k=1><a><html>x</font><code>",
                "<head@0> <body@0> <s@1> <pre@2> <ul@3[k=1]> <code@4> \"x\" <b@5[k=1]> <a@6> \"x\" <code@7>"
            );
        yield return () =>
            (
                "<strong>a=1</a><s><code>x</big><p><font><u></option>",
                "<head@0> <body@0> <strong@1> \"a=1\" <s@2> <code@3> \"x\" <p@4> <font@5> <u@6>"
            );
        yield return () =>
            (
                "<!--c--><code></applet><dt k=0> <b><b k=1></u> </td><strong>",
                "<head@0> <body@0> <code@1> <dt@2[k=0]> \" \" <b@3> <b@4[k=1]> \" \" <strong@5>"
            );
        yield return () =>
            (
                "</body></li></body></head><font> </h1>y<!--c--><i></tr><u></div>",
                "<head@0> <body@0> <font@1> \" y\" <!--c--> <i@2> <u@3>"
            );
        yield return () =>
            (
                "</li></button>y<ruby></div><li><tr><!--c--><b></caption></em></i></nobr><dd></b><b k=1><strong>",
                "<head@0> <body@0> \"y\" <ruby@1> <li@2> <!--c--> <b@3> <dd@3> <b@4> <b@4[k=1]> <strong@5>"
            );
        yield return () =>
            (
                "</textarea><s k=0> </b><a></pre><big><object><blockquote></li><a>x<table></blockquote></td>",
                "<head@0> <body@0> <s@1[k=0]> \" \" <a@2> <big@3> <object@4> <blockquote@5> <a@6> \"x\" <table@7>"
            );
        yield return () => ("x<code><i>y</s></b>", "<head@0> <body@0> \"x\" <code@1> <i@2> \"y\"");
        yield return () =>
            (
                "<nobr></b> <center></b></caption></table> <template></hr><a></ul><b></a></nobr>a=1<b>",
                "<head@0> <body@0> <nobr@1> \" \" <center@2> \" \" <template@3> <a@4> <b@5> <b@4> \"a=1\" <b@5>"
            );
        yield return () =>
            ("<td>xxy<html><u><pre k=0></caption><u>", "<head@0> <body@0> \"xxy\" <u@1> <pre@2[k=0]> <u@3>");
        yield return () => ("</dd><p></tr></br>", "<head@0> <body@0> <p@1> <br@2>");
        yield return () => ("</big></blockquote></nobr>y</ul><b></font>", "<head@0> <body@0> \"y\" <b@1>");
        yield return () =>
            (
                "<code><hr></pre></i><td><b>a=1<i>a=1y<ruby><img></tr>",
                "<head@0> <body@0> <code@1> <hr@2> <b@2> \"a=1\" <i@3> \"a=1y\" <ruby@4> <img@5>"
            );
        yield return () =>
            (" </svg><ruby><s>x</font>a=1<template>", "<head@0> <body@0> <ruby@1> <s@2> \"xa=1\" <template@3>");
        yield return () =>
            (
                "</strong><template><b></html></table><applet><textarea>y</ul></input></em> <h1></thead><code>",
                "<head@0> <template@1> <b@2> <applet@3> <textarea@4> \"y</ul></input></em> <h1></thead><code>\" <body@0>"
            );
        yield return () =>
            ("<big><hr></h1></tr><nobr><!--c--><b></div>", "<head@0> <body@0> <big@1> <hr@2> <nobr@2> <!--c--> <b@3>");
        yield return () =>
            (
                "<font></b>a=1<strong></s></caption><!--c--><h1></p>y<foreignObject></b><s><!--c-->",
                "<head@0> <body@0> <font@1> \"a=1\" <strong@2> <!--c--> <h1@3> <p@4> \"y\" <foreignobject@4> <s@5> <!--c-->"
            );
        yield return () =>
            (
                "</u></nobr><code>y</nobr><nobr></b><nobr><b><code> <!--c--><font></s><b><svg></button>",
                "<head@0> <body@0> <code@1> \"y\" <nobr@2> <nobr@2> <b@3> <code@4> \" \" <!--c--> <font@5> <b@6> <svg@7/svg>"
            );
        yield return () =>
            (
                "</strong></code><tr></div></em></foreignObject></thead>y<rt><ul><nobr></u></a></b><b></strong>",
                "<head@0> <body@0> \"y\" <rt@1> <ul@2> <nobr@3> <b@4>"
            );
        yield return () => ("<b></big></nobr></marquee>a=1</b>", "<head@0> <body@0> <b@1> \"a=1\"");
        yield return () =>
            (
                "<tr>y<big><i></b><b></b><!--c--><big><rt></em><s>y<strong>x",
                "<head@0> <body@0> \"y\" <big@1> <i@2> <b@3> <!--c--> <big@3> <rt@4> <s@5> \"y\" <strong@6> \"x\""
            );
        yield return () =>
            (
                "</body></blockquote><p><b></hr></dd></div></title><li></b><code><li>",
                "<head@0> <body@0> <p@1> <b@2> <li@1> <code@2> <li@1>"
            );
        yield return () => ("xa=1<big><s> <s>y", "<head@0> <body@0> \"xa=1\" <big@1> <s@2> \" \" <s@3> \"y\"");
        yield return () =>
            (
                "a=1</object><blockquote></form></b></i></ul><strong><blockquote><ul></b></col>y<em><i></h1>",
                "<head@0> <body@0> \"a=1\" <blockquote@1> <strong@2> <blockquote@3> <ul@4> \"y\" <em@5> <i@6>"
            );
        yield return () =>
            (
                "<p></pre>y<b k=1></marquee></nobr>y</b></dd>y<font>",
                "<head@0> <body@0> <p@1> \"y\" <b@2[k=1]> \"y\" \"y\" <font@2>"
            );
        yield return () =>
            (
                "<template>y</code><th>a=1</dd><nobr k=0></b><b><i><!--c-->a=1<head k=1></b>",
                "<head@0> <template@1> \"y\" <th@2> \"a=1\" <nobr@3[k=0]> <b@4> <i@5> <!--c--> \"a=1\" <body@0>"
            );
        yield return () =>
            ("</body></table></pre>y</pre> ya=1<code><ul k=1>", "<head@0> <body@0> \"y ya=1\" <code@1> <ul@2[k=1]>");
        yield return () => ("<tr><object></em> ", "<head@0> <body@0> <object@1> \" \"");
        yield return () =>
            (
                "</b><b></blockquote> <code></ul><big></div></col></u><a><b k=1></em></ul><a><ruby>",
                "<head@0> <body@0> <b@1> \" \" <code@2> <big@3> <a@4> <b@5[k=1]> <b@4[k=1]> <a@5> <ruby@6>"
            );
        yield return () =>
            ("<code><i k=1></i></nobr>a=1<em></b><b>", "<head@0> <body@0> <code@1> <i@2[k=1]> \"a=1\" <em@2> <b@3>");
        yield return () => ("<big><hr></s></h1> ", "<head@0> <body@0> <big@1> <hr@2> \" \"");
        yield return () =>
            ("<caption><i><textarea k=0><th><em>", "<head@0> <body@0> <i@1> <textarea@2[k=0]> \"<th><em>\"");
        yield return () => ("a=1</caption></em></big><div><strong>", "<head@0> <body@0> \"a=1\" <div@1> <strong@2>");
        yield return () => ("<!--c--><li><rt><div>", "<head@0> <body@0> <li@1> <rt@2> <div@3>");
        yield return () =>
            (
                "<pre> xx</html><tr><b><b><!--c--><!--c--></big>",
                "<head@0> <body@0> <pre@1> \" xx\" <b@2> <b@3> <!--c--> <!--c-->"
            );
        yield return () =>
            (
                "a=1<blockquote k=0>y</i></td><blockquote><pre k=0></b><!--c-->y<i>x<!--c--><td><s><code><b>",
                "<head@0> <body@0> \"a=1\" <blockquote@1[k=0]> \"y\" <blockquote@2> <pre@3[k=0]> <!--c--> \"y\" <i@4> \"x\" <!--c--> <s@5> <code@6> <b@7>"
            );
        yield return () =>
            (
                "a=1<select><!--c--></h1></img>y<!--c--><caption k=0></img> y<font></i></head>",
                "<head@0> <body@0> \"a=1\" <select@1> <!--c--> \"y\" <!--c--> \" y\" <font@2>"
            );
        yield return () =>
            (
                "</table><a k=0>y<caption k=0></b><h1 k=1></div>a=1a=1y</b></b><caption></caption>x",
                "<head@0> <body@0> <a@1[k=0]> \"y\" <h1@2[k=1]> \"a=1a=1yx\""
            );
        yield return () =>
            (
                "<b>x<s></pre><u></s>a=1<h1><!--c--></applet><applet> </li></table><svg><h1 k=0></li>",
                "<head@0> <body@0> <b@1> \"x\" <s@2> <u@3> <u@2> \"a=1\" <h1@3> <!--c--> <applet@4> \" \" <svg@5/svg> <h1@5[k=0]>"
            );
    }
}
