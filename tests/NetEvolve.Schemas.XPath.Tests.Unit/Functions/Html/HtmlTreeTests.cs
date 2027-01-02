namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Html;

using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

public class HtmlTreeTests
{
    // One entry per node below the document: depth, then <name attributes> (svg: and math: mark foreign elements), "text", or <!--comment-->.
    private const string Dump =
        "string-join(descendant::node() ! (count(ancestor::*) || (if (. instance of element()) then '<' || (if (namespace-uri() = 'http://www.w3.org/2000/svg') then 'svg:' else if (namespace-uri() = 'http://www.w3.org/1998/Math/MathML') then 'math:' else '') || local-name() || string-join(@* ! (' ' || name() || '=' || .), '') || '>' else if (. instance of comment()) then '<!--' || . || '-->' else '\"' || . || '\"')), ' ')";

    // The input goes in as UTF-8 octets, so that it can hold a NUL and a carriage return.
    internal static string Tree(string html) =>
        DocumentsHarness.Run(
            $"parse-html(xs:hexBinary('{Convert.ToHexString(Encoding.UTF8.GetBytes(html))}')) ! {Dump}",
            version: XPathVersion.V40
        );

    [Test]
    [Arguments("", "0<html> 1<head> 1<body>")]
    [Arguments(
        " <!--a--> <!DOCTYPE html> <!--b--> <!DOCTYPE html></x></br>",
        "0<!--a--> 0<!--b--> 0<html> 1<head> 1<body> 2<br>"
    )]
    [Arguments(
        "<!DOCTYPE html><html a=1><!--c--> <!DOCTYPE x></x><head></head>",
        "0<html a=1> 1<!--c--> 1<head> 1<body>"
    )]
    [Arguments("<!DOCTYPE html><html></head>x", "0<html> 1<head> 1<body> 2\"x\"")]
    [Arguments(
        "<!DOCTYPE html><head> <!--h--><!DOCTYPE x><html b=2></x><head></head>",
        "0<html b=2> 1<head> 2\" \" 2<!--h--> 1<body>"
    )]
    [Arguments("<!DOCTYPE html><head></body>x", "0<html> 1<head> 1<body> 2\"x\"")]
    [Arguments("<!DOCTYPE html><head></br>", "0<html> 1<head> 1<body> 2<br>")]
    [Arguments(
        "<!DOCTYPE html><base><basefont><bgsound><link><meta><title>t</title><noframes><b></noframes><style>s</style><script>j</script></head>",
        "0<html> 1<head> 2<base> 2<basefont> 2<bgsound> 2<link> 2<meta> 2<title> 3\"t\" 2<noframes> 3\"<b>\" 2<style> 3\"s\" 2<script> 3\"j\" 1<body>"
    )]
    [Arguments(
        "<!DOCTYPE html><head><noscript><!DOCTYPE x><html c=1><!--n--> <link><meta><style>a</style><noframes>f</noframes><basefont><bgsound><head><noscript></x></noscript>",
        "0<html c=1> 1<head> 2<noscript> 3<!--n--> 3\" \" 3<link> 3<meta> 3<style> 4\"a\" 3<noframes> 4\"f\" 3<basefont> 3<bgsound> 1<body>"
    )]
    [Arguments("<!DOCTYPE html><head><noscript></br>x", "0<html> 1<head> 2<noscript> 1<body> 2<br> 2\"x\"")]
    [Arguments("<!DOCTYPE html><head><noscript><p>", "0<html> 1<head> 2<noscript> 1<body> 2<p>")]
    [Arguments(
        "<!DOCTYPE html><head><template><p>a</p></template></head>",
        "0<html> 1<head> 2<template> 3<p> 4\"a\" 1<body>"
    )]
    [Arguments("<!DOCTYPE html><head></template>", "0<html> 1<head> 1<body>")]
    [Arguments(
        "<!DOCTYPE html><head></head> <!--a--><!DOCTYPE x><html d=1><frameset><body>",
        "0<html d=1> 1<head> 1\" \" 1<!--a--> 1<frameset>"
    )]
    [Arguments(
        "<!DOCTYPE html><head></head><link><meta><title>t</title><style>s</style><script>j</script><base><basefont><bgsound><noframes>n</noframes><head></x></template><body>",
        "0<html> 1<head> 2<link> 2<meta> 2<title> 3\"t\" 2<style> 3\"s\" 2<script> 3\"j\" 2<base> 2<basefont> 2<bgsound> 2<noframes> 3\"n\" 1<body>"
    )]
    [Arguments("<!DOCTYPE html><head></head><template>a</template>", "0<html> 1<head> 2<template> 3\"a\" 1<body>")]
    [Arguments("<!DOCTYPE html><head></head></body>", "0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE html><head></head></html>x", "0<html> 1<head> 1<body> 2\"x\"")]
    [Arguments("<!DOCTYPE html><body>\0a<!--c--><!DOCTYPE x></x>", "0<html> 1<head> 1<body> 2\"a\" 2<!--c-->")]
    [Arguments("<!DOCTYPE html><body a=1><body a=2 b=3><html e=1>", "0<html e=1> 1<head> 1<body a=1 b=3>")]
    [Arguments("<!DOCTYPE html><template><body x=1><html y=1></template>", "0<html> 1<head> 2<template> 1<body>")]
    [Arguments("<!DOCTYPE html><frameset><frame>", "0<html> 1<head> 1<frameset> 2<frame>")]
    [Arguments(
        "<!DOCTYPE html><frameset rows=1><frameset><frame src=a /></frameset><frame></frameset>",
        "0<html> 1<head> 1<frameset rows=1> 2<frameset> 3<frame src=a> 2<frame>"
    )]
    [Arguments(
        "<!DOCTYPE html><frameset> a<!--c--><p> <!DOCTYPE x>\0<noframes><b></noframes><html a=1></frameset> x<!--d--><noframes>n</noframes><frame></html> <!--e--><noframes>m</noframes>y<p>",
        "0<html a=1> 1<head> 1<frameset> 2\" \" 2<!--c--> 2\" \" 2<noframes> 3\"<b>\" 1\" \" 1<!--d--> 1<noframes> 2\"n\" 1\" \" 1<noframes> 2\"m\" 0<!--e-->"
    )]
    [Arguments("<!DOCTYPE html><frameset></html></frameset></html><!--z-->", "0<html> 1<head> 1<frameset> 0<!--z-->")]
    [Arguments("<!DOCTYPE html><p><div><frameset><frame>", "0<html> 1<head> 1<frameset> 2<frame>")]
    [Arguments("<!DOCTYPE html><input type=HIDDEN><frameset>", "0<html> 1<head> 1<frameset>")]
    [Arguments("<!DOCTYPE html><svg> </svg><frameset>", "0<html> 1<head> 1<frameset>")]
    [Arguments("<!DOCTYPE html>x<frameset>", "0<html> 1<head> 1<body> 2\"x\"")]
    [Arguments("<!DOCTYPE html><svg>x</svg><frameset>", "0<html> 1<head> 1<body> 2<svg:svg> 3\"x\"")]
    [Arguments("<!DOCTYPE html><body><frameset>", "0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE html><head></head><body></body><frameset>", "0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE html><pre></pre><frameset>", "0<html> 1<head> 1<body> 2<pre>")]
    [Arguments("<!DOCTYPE html><li><frameset>", "0<html> 1<head> 1<body> 2<li>")]
    [Arguments("<!DOCTYPE html><dd><frameset>", "0<html> 1<head> 1<body> 2<dd>")]
    [Arguments("<!DOCTYPE html><button><frameset>", "0<html> 1<head> 1<body> 2<button>")]
    [Arguments("<!DOCTYPE html><object></object><frameset>", "0<html> 1<head> 1<body> 2<object>")]
    [Arguments("<!DOCTYPE html><table></table><frameset>", "0<html> 1<head> 1<body> 2<table>")]
    [Arguments("<!DOCTYPE html><br><frameset>", "0<html> 1<head> 1<body> 2<br>")]
    [Arguments("<!DOCTYPE html></br><frameset>", "0<html> 1<head> 1<body> 2<br>")]
    [Arguments("<!DOCTYPE html><img><frameset>", "0<html> 1<head> 1<body> 2<img>")]
    [Arguments("<!DOCTYPE html><image><frameset>", "0<html> 1<head> 1<body> 2<img>")]
    [Arguments("<!DOCTYPE html><input><frameset>", "0<html> 1<head> 1<body> 2<input>")]
    [Arguments("<!DOCTYPE html><hr><frameset>", "0<html> 1<head> 1<body> 2<hr>")]
    [Arguments("<!DOCTYPE html><textarea></textarea><frameset>", "0<html> 1<head> 1<body> 2<textarea>")]
    [Arguments("<!DOCTYPE html><xmp></xmp><frameset>", "0<html> 1<head> 1<body> 2<xmp>")]
    [Arguments("<!DOCTYPE html><iframe></iframe><frameset>", "0<html> 1<head> 1<body> 2<iframe>")]
    [Arguments("<!DOCTYPE html><select></select><frameset>", "0<html> 1<head> 1<body> 2<select>")]
    [Arguments(
        "<!DOCTYPE html><div><template></template></div><frameset>",
        "0<html> 1<head> 1<body> 2<div> 3<template>"
    )]
    [Arguments("<!DOCTYPE html><template></template><frameset>", "0<html> 1<head> 2<template> 1<frameset>")]
    [Arguments(
        "<!DOCTYPE html><address><article><aside><blockquote><center><details><dialog><dir><div><dl><fieldset><figcaption><figure><footer><header><hgroup><main><menu><nav><ol><search><section><summary><ul></ul></summary></section></search></ul></ol></nav></menu></main></hgroup></header></footer></figure></figcaption></fieldset></dl></div></dir></dialog></details></center></blockquote></aside></article></address>x",
        "0<html> 1<head> 1<body> 2<address> 3<article> 4<aside> 5<blockquote> 6<center> 7<details> 8<dialog> 9<dir> 10<div> 11<dl> 12<fieldset> 13<figcaption> 14<figure> 15<footer> 16<header> 17<hgroup> 18<main> 19<menu> 20<nav> 21<ol> 22<search> 23<section> 24<summary> 25<ul> 2\"x\""
    )]
    [Arguments("<!DOCTYPE html><h1>a</h2>b</h3>c", "0<html> 1<head> 1<body> 2<h1> 3\"a\" 2\"bc\"")]
    [Arguments("<!DOCTYPE html><h1><span></h1>x", "0<html> 1<head> 1<body> 2<h1> 3<span> 2\"x\"")]
    [Arguments(
        "<!DOCTYPE html><pre>\nx</pre><listing>\n\ny</listing>",
        "0<html> 1<head> 1<body> 2<pre> 3\"x\" 2<listing> 3\"\ny\""
    )]
    [Arguments("<!DOCTYPE html><form><div></form>x", "0<html> 1<head> 1<body> 2<form> 3<div> 4\"x\"")]
    [Arguments("<!DOCTYPE html></form>x", "0<html> 1<head> 1<body> 2\"x\"")]
    [Arguments(
        "<!DOCTYPE html><template><form><p></form></form></template>",
        "0<html> 1<head> 2<template> 3<form> 4<p> 1<body>"
    )]
    [Arguments("<!DOCTYPE html><template><div></form></template>", "0<html> 1<head> 2<template> 3<div> 1<body>")]
    [Arguments(
        "<!DOCTYPE html><li><div><li>b<li><span><li>c<ul><li></li></li>",
        "0<html> 1<head> 1<body> 2<li> 3<div> 2<li> 3\"b\" 2<li> 3<span> 2<li> 3\"c\" 3<ul> 4<li>"
    )]
    [Arguments("<!DOCTYPE html></li></dd></dt>x", "0<html> 1<head> 1<body> 2\"x\"")]
    [Arguments("<!DOCTYPE html><dd><div><dt></dd></dt>", "0<html> 1<head> 1<body> 2<dd> 3<div> 2<dt>")]
    [Arguments("<!DOCTYPE html><plaintext></plaintext>", "0<html> 1<head> 1<body> 2<plaintext> 3\"</plaintext>\"")]
    [Arguments("<!DOCTYPE html><button><div></button>y", "0<html> 1<head> 1<body> 2<button> 3<div> 2\"y\"")]
    [Arguments(
        "<!DOCTYPE html><a href=1><div><a href=2>x</a>",
        "0<html> 1<head> 1<body> 2<a href=1> 2<div> 3<a href=1> 3<a href=2> 4\"x\""
    )]
    [Arguments(
        "<!DOCTYPE html><b><big><code><em><font><i><s><small><strike><strong><tt><u><nobr>x</nobr></u></tt></strong></strike></small></s></i></font></em></code></big></b>y",
        "0<html> 1<head> 1<body> 2<b> 3<big> 4<code> 5<em> 6<font> 7<i> 8<s> 9<small> 10<strike> 11<strong> 12<tt> 13<u> 14<nobr> 15\"x\" 2\"y\""
    )]
    [Arguments(
        "<!DOCTYPE html><applet><b></applet>x<marquee></marquee></object><object><div></object>",
        "0<html> 1<head> 1<body> 2<applet> 3<b> 2\"x\" 2<marquee> 2<object> 3<div>"
    )]
    [Arguments("<!DOCTYPE html><p><table></table>", "0<html> 1<head> 1<body> 2<p> 2<table>")]
    [Arguments("<p><table></table>", "0<html> 1<head> 1<body> 2<p> 3<table>")]
    [Arguments(
        "<!DOCTYPE html><area><br><embed><img><keygen><wbr><input><input type=hidden><param><source><track><hr><image src=a>",
        "0<html> 1<head> 1<body> 2<area> 2<br> 2<embed> 2<img> 2<keygen> 2<wbr> 2<input> 2<input type=hidden> 2<param> 2<source> 2<track> 2<hr> 2<img src=a>"
    )]
    [Arguments(
        "<!DOCTYPE html><textarea>a&amp;</textarea><xmp><b></xmp><iframe><b></iframe><noembed><b></noembed>",
        "0<html> 1<head> 1<body> 2<textarea> 3\"a&\" 2<xmp> 3\"<b>\" 2<iframe> 3\"<b>\" 2<noembed> 3\"<b>\""
    )]
    [Arguments(
        "<!DOCTYPE html><optgroup><option>a<option>b<optgroup>c",
        "0<html> 1<head> 1<body> 2<optgroup> 3<option> 4\"a\" 3<option> 4\"b\" 3<optgroup> 4\"c\""
    )]
    [Arguments(
        "<!DOCTYPE html><ruby>a<rb>b<rtc>c<rt>d<rp>e</ruby>",
        "0<html> 1<head> 1<body> 2<ruby> 3\"a\" 3<rb> 4\"b\" 3<rtc> 4\"c\" 4<rt> 5\"d\" 4<rp> 5\"e\""
    )]
    [Arguments("<!DOCTYPE html><ruby><div><rb><rt>", "0<html> 1<head> 1<body> 2<ruby> 3<div> 4<rb> 4<rt>")]
    [Arguments(
        "<!DOCTYPE html><ruby><div><rtc></ruby><rp><rt>",
        "0<html> 1<head> 1<body> 2<ruby> 3<div> 4<rtc> 5<rp> 5<rt>"
    )]
    [Arguments(
        "<!DOCTYPE html><math/><svg/><svg></svg>x",
        "0<html> 1<head> 1<body> 2<math:math> 2<svg:svg> 2<svg:svg> 2\"x\""
    )]
    [Arguments(
        "<!DOCTYPE html><caption><col><colgroup><frame><head><tbody><td><tfoot><th><thead><tr>x",
        "0<html> 1<head> 1<body> 2\"x\""
    )]
    [Arguments("<!DOCTYPE html></p>x</br>", "0<html> 1<head> 1<body> 2\"x\" 2<br>")]
    [Arguments(
        "<!DOCTYPE html></template></address></pre></listing></button></h1></applet></span>x",
        "0<html> 1<head> 1<body> 2\"x\""
    )]
    [Arguments("<!DOCTYPE html><span><div></span>x", "0<html> 1<head> 1<body> 2<span> 3<div> 4\"x\"")]
    [Arguments("<!DOCTYPE html><div><span></x></div>", "0<html> 1<head> 1<body> 2<div> 3<span>")]
    [Arguments(
        "<!DOCTYPE html><div></body><!--a--><!DOCTYPE x> <html f=1></html><!--b--> <!DOCTYPE x></html><html g=1>x",
        "0<html f=1 g=1> 1<head> 1<body> 2<div> 3\"  x\" 1<!--a--> 0<!--b-->"
    )]
    [Arguments("<!DOCTYPE html><body></body></html>x<!--z-->", "0<html> 1<head> 1<body> 2\"x\" 2<!--z-->")]
    [Arguments("<!DOCTYPE html></body>x", "0<html> 1<head> 1<body> 2\"x\"")]
    [Arguments("<!DOCTYPE html><table></body></html></table>", "0<html> 1<head> 1<body> 2<table>")]
    [Arguments("<!DOCTYPE html><template></body></html></template>", "0<html> 1<head> 2<template> 1<body>")]
    [Arguments("<!DOCTYPE html><div><template>", "0<html> 1<head> 1<body> 2<div> 3<template>")]
    [Arguments("<!DOCTYPE html><b><b><b><b><p>x", "0<html> 1<head> 1<body> 2<b> 3<b> 4<b> 5<b> 6<p> 7\"x\"")]
    [Arguments(
        "<!DOCTYPE html><b a=1><b a=2><b a=1><b a=1><b a=1></p><p>x",
        "0<html> 1<head> 1<body> 2<b a=1> 3<b a=2> 4<b a=1> 5<b a=1> 6<b a=1> 7<p> 7<p> 8\"x\""
    )]
    [Arguments("<!DOCTYPE html><b><p></b>x", "0<html> 1<head> 1<body> 2<b> 2<p> 3<b> 3\"x\"")]
    [Arguments("<!DOCTYPE html><p><b></p>x", "0<html> 1<head> 1<body> 2<p> 3<b> 2<b> 3\"x\"")]
    [Arguments("<!DOCTYPE html><a><p><div></a>x", "0<html> 1<head> 1<body> 2<a> 3<p> 2<div> 3<a> 3\"x\"")]
    [Arguments(
        "<!DOCTYPE html><b><i><u><s><em><p></b>x",
        "0<html> 1<head> 1<body> 2<b> 3<i> 4<u> 5<s> 6<em> 2<u> 3<s> 4<em> 5<p> 6<b> 6\"x\""
    )]
    [Arguments(
        "<!DOCTYPE html><b><span><span><span><span><div></b>x",
        "0<html> 1<head> 1<body> 2<b> 3<span> 4<span> 5<span> 6<span> 2<div> 3<b> 3\"x\""
    )]
    [Arguments("<!DOCTYPE html><b><i><div></b></i>x", "0<html> 1<head> 1<body> 2<b> 3<i> 2<i> 2<div> 3<i> 4<b> 3\"x\"")]
    [Arguments("<!DOCTYPE html><b><table></b>x", "0<html> 1<head> 1<body> 2<b> 3\"x\" 3<table>")]
    [Arguments("<!DOCTYPE html><b><object></b>x", "0<html> 1<head> 1<body> 2<b> 3<object> 4\"x\"")]
    [Arguments("<!DOCTYPE html><p><b></p></b>x", "0<html> 1<head> 1<body> 2<p> 3<b> 2\"x\"")]
    [Arguments(
        "<!DOCTYPE html><b>1<div>2<div>3</b>4",
        "0<html> 1<head> 1<body> 2<b> 3\"1\" 2<div> 3<b> 4\"2\" 3<div> 4<b> 5\"3\" 4\"4\""
    )]
    [Arguments("<!DOCTYPE html><a><b><a>x", "0<html> 1<head> 1<body> 2<a> 3<b> 2<b> 3<a> 4\"x\"")]
    [Arguments("<!DOCTYPE html><a><table><a></table>", "0<html> 1<head> 1<body> 2<a> 3<a> 3<table>")]
    [Arguments(
        "<!DOCTYPE html><font><div><div><div><div><div><div><div><div><div></font>x",
        "0<html> 1<head> 1<body> 2<font> 2<div> 3<font> 3<div> 4<font> 4<div> 5<font> 5<div> 6<font> 6<div> 7<font> 7<div> 8<font> 8<div> 9<font> 9<div> 10<font> 11<div> 12\"x\""
    )]
    [Arguments(
        "<!DOCTYPE html><table><!--c--><!DOCTYPE x> <caption>c</caption><colgroup> <!--d--><col></colgroup><tbody></tbody><tfoot></tfoot><thead></thead></table>",
        "0<html> 1<head> 1<body> 2<table> 3<!--c--> 3\" \" 3<caption> 4\"c\" 3<colgroup> 4\" \" 4<!--d--> 4<col> 3<tbody> 3<tfoot> 3<thead>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><col><col></table>",
        "0<html> 1<head> 1<body> 2<table> 3<colgroup> 4<col> 4<col>"
    )]
    [Arguments("<!DOCTYPE html><table><td></table>", "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 5<td>")]
    [Arguments("<!DOCTYPE html><table><table></table>x", "0<html> 1<head> 1<body> 2<table> 2<table> 2\"x\"")]
    [Arguments(
        "<!DOCTYPE html><table><style>s</style><script>j</script><template></template><input type=hidden><input type=text><input><form><form></table></form>",
        "0<html> 1<head> 1<body> 2<input type=text> 2<input> 2<table> 3<style> 4\"s\" 3<script> 4\"j\" 3<template> 3<input type=hidden> 3<form>"
    )]
    [Arguments("<!DOCTYPE html><form><table><form></table>", "0<html> 1<head> 1<body> 2<form> 3<table>")]
    [Arguments(
        "<!DOCTYPE html><table></body></caption></col></colgroup></html></tbody></td></tfoot></th></thead></tr></template></x></table></table>x",
        "0<html> 1<head> 1<body> 2<table> 2\"x\""
    )]
    [Arguments("<!DOCTYPE html><table><div>a</div>b</table>", "0<html> 1<head> 1<body> 2<div> 3\"a\" 2\"b\" 2<table>")]
    [Arguments("<!DOCTYPE html><table> </table>", "0<html> 1<head> 1<body> 2<table> 3\" \"")]
    [Arguments("<!DOCTYPE html><table>\0</table>", "0<html> 1<head> 1<body> 2<table>")]
    [Arguments("<!DOCTYPE html><table><b>x</b></table>", "0<html> 1<head> 1<body> 2<b> 3\"x\" 2<table>")]
    [Arguments("<!DOCTYPE html><table><tr><div></table>", "0<html> 1<head> 1<body> 2<div> 2<table> 3<tbody> 4<tr>")]
    [Arguments("<!DOCTYPE html><table>", "0<html> 1<head> 1<body> 2<table>")]
    [Arguments(
        "<!DOCTYPE html><template><table><div></template>",
        "0<html> 1<head> 2<template> 3<div> 3<table> 1<body>"
    )]
    [Arguments("<!DOCTYPE html><template><tr></template>", "0<html> 1<head> 2<template> 3<tr> 1<body>")]
    [Arguments(
        "<!DOCTYPE html><template><tbody><div>x</div></template>",
        "0<html> 1<head> 2<template> 3<tbody> 3<div> 4\"x\" 1<body>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><caption><p>a</caption>",
        "0<html> 1<head> 1<body> 2<table> 3<caption> 4<p> 5\"a\""
    )]
    [Arguments("<!DOCTYPE html><table><caption><div></caption>", "0<html> 1<head> 1<body> 2<table> 3<caption> 4<div>")]
    [Arguments(
        "<!DOCTYPE html><table><caption><tr></table>",
        "0<html> 1<head> 1<body> 2<table> 3<caption> 3<tbody> 4<tr>"
    )]
    [Arguments("<!DOCTYPE html><table><caption></table>", "0<html> 1<head> 1<body> 2<table> 3<caption>")]
    [Arguments(
        "<!DOCTYPE html><table><caption><caption></table>",
        "0<html> 1<head> 1<body> 2<table> 3<caption> 3<caption>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><caption></body></col></colgroup></html></tbody></td></tfoot></th></thead></tr>a</table>",
        "0<html> 1<head> 1<body> 2<table> 3<caption> 4\"a\""
    )]
    [Arguments(
        "<!DOCTYPE html><template><caption></caption></caption><col><td>",
        "0<html> 1<head> 2<template> 3<caption> 3<colgroup> 4<col> 3<tbody> 4<tr> 5<td> 1<body>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><colgroup><!DOCTYPE x><html h=1></col><template></template><col></x></colgroup></table>",
        "0<html h=1> 1<head> 1<body> 2<table> 3<colgroup> 4<template> 4<col>"
    )]
    [Arguments("<!DOCTYPE html><table><colgroup>a</table>", "0<html> 1<head> 1<body> 2\"a\" 2<table> 3<colgroup>")]
    [Arguments(
        "<!DOCTYPE html><table><colgroup><tr></table>",
        "0<html> 1<head> 1<body> 2<table> 3<colgroup> 3<tbody> 4<tr>"
    )]
    [Arguments("<!DOCTYPE html><table><colgroup>", "0<html> 1<head> 1<body> 2<table> 3<colgroup>")]
    [Arguments(
        "<!DOCTYPE html><template><col></colgroup><div><!--q--> <col></template>",
        "0<html> 1<head> 2<template> 3<col> 3<!--q--> 3\" \" 3<col> 1<body>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><tbody><th>a</table>",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 5<th> 6\"a\""
    )]
    [Arguments(
        "<!DOCTYPE html><table><tbody><caption></table>",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 3<caption>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><tbody><col></table>",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 3<colgroup> 4<col>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><thead><tfoot><tbody><colgroup></table>",
        "0<html> 1<head> 1<body> 2<table> 3<thead> 3<tfoot> 3<tbody> 3<colgroup>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><tbody></tfoot></tbody><tbody></body></caption></col></colgroup></html></td></th></tr><!--x--><div></div></table>",
        "0<html> 1<head> 1<body> 2<div> 2<table> 3<tbody> 3<tbody> 4<!--x-->"
    )]
    [Arguments(
        "<!DOCTYPE html><template><tr></tr><tbody></table></template>",
        "0<html> 1<head> 2<template> 3<tr> 1<body>"
    )]
    [Arguments("<!DOCTYPE html><template><tr></tr><caption></template>", "0<html> 1<head> 2<template> 3<tr> 1<body>")]
    [Arguments(
        "<!DOCTYPE html><table><tr><th>a</th><caption></table>",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 5<th> 6\"a\" 3<caption>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><tr><col></table>",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 3<colgroup> 4<col>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><tr><tr><tbody></table>",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 4<tr> 3<tbody>"
    )]
    [Arguments("<!DOCTYPE html><table><tr></tr><tr></table>", "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 4<tr>")]
    [Arguments("<!DOCTYPE html><table><tr></tbody></table>", "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr>")]
    [Arguments(
        "<!DOCTYPE html><table><tr></tfoot></body></caption></col></colgroup></html></td></th><!--x--><div></div></table>",
        "0<html> 1<head> 1<body> 2<div> 2<table> 3<tbody> 4<tr> 5<!--x-->"
    )]
    [Arguments(
        "<!DOCTYPE html><template><td></td></tr></table></tbody><tr></template>",
        "0<html> 1<head> 2<template> 3<td> 1<body>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><td><p>a</td></th></body></caption></col></colgroup></html></table>",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 5<td> 6<p> 7\"a\""
    )]
    [Arguments(
        "<!DOCTYPE html><table><td><div></td></table>",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 5<td> 6<div>"
    )]
    [Arguments("<!DOCTYPE html><table><td></tfoot></table>", "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 5<td>")]
    [Arguments(
        "<!DOCTYPE html><table><td><span></tr></table>",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 5<td> 6<span>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><td><caption></table>",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 5<td> 3<caption>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><th><col></table>",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 5<th> 3<colgroup> 4<col>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><th><tbody></table>",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 5<th> 3<tbody>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><td><div></x></th></table>",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 5<td> 6<div>"
    )]
    [Arguments(
        "<!DOCTYPE html><template><td></td><td><caption></template>",
        "0<html> 1<head> 2<template> 3<td> 3<td> 1<body>"
    )]
    [Arguments(
        "<!DOCTYPE html><select>\0a<!--s--><!DOCTYPE x><html i=1><option><optgroup><option><optgroup><option></optgroup></optgroup></option></option><hr></select>",
        "0<html i=1> 1<head> 1<body> 2<select> 3\"a\" 3<!--s--> 3<option> 3<optgroup> 4<option> 3<optgroup> 4<option> 3<hr>"
    )]
    [Arguments(
        "<!DOCTYPE html><select><optgroup><option></option><option></optgroup><select>x",
        "0<html> 1<head> 1<body> 2<select> 3<optgroup> 4<option> 4<option> 2\"x\""
    )]
    [Arguments("<!DOCTYPE html><select><input>x", "0<html> 1<head> 1<body> 2<select> 2<input> 2\"x\"")]
    [Arguments(
        "<!DOCTYPE html><select><script>j</script><template></template></x></select>",
        "0<html> 1<head> 1<body> 2<select> 3<script> 4\"j\" 3<template>"
    )]
    [Arguments(
        "<!DOCTYPE html><select><keygen><textarea></textarea><b>",
        "0<html> 1<head> 1<body> 2<select> 3<keygen> 3<textarea> 3<b>"
    )]
    [Arguments(
        "<!DOCTYPE html><select><option>a</template></p>",
        "0<html> 1<head> 1<body> 2<select> 3<option> 4\"a\" 4<p>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><tr><td><select><option><caption></table>",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 5<td> 6<select> 7<option> 3<caption>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><tr><td><select></tfoot></td>x",
        "0<html> 1<head> 1<body> 2\"x\" 2<table> 3<tbody> 4<tr> 5<td> 6<select>"
    )]
    [Arguments("<!DOCTYPE html><table><select><table></table>", "0<html> 1<head> 1<body> 2<select> 2<table> 2<table>")]
    [Arguments(
        "<!DOCTYPE html><table><caption><select><tr></table>",
        "0<html> 1<head> 1<body> 2<table> 3<caption> 4<select> 3<tbody> 4<tr>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><tbody><select></tbody></table>",
        "0<html> 1<head> 1<body> 2<select> 2<table> 3<tbody>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><tr><select></x><option></table>",
        "0<html> 1<head> 1<body> 2<select> 3<option> 2<table> 3<tbody> 4<tr>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><td><select><table></table></table>",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 5<td> 6<select> 6<table>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><td><select><template></template><b></b></table>",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 5<td> 6<select> 7<template> 7<b>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><caption><table></table>x",
        "0<html> 1<head> 1<body> 2<table> 3<caption> 4<table> 4\"x\""
    )]
    [Arguments(
        "<!DOCTYPE html><table><colgroup><template></template>",
        "0<html> 1<head> 1<body> 2<table> 3<colgroup> 4<template>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><tbody><template></template><tr>",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<template> 4<tr>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><tr><template></template><td>",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 5<template> 5<td>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><td><template></template>x",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 5<td> 6<template> 6\"x\""
    )]
    [Arguments("<!DOCTYPE html><head><template></template><meta>", "0<html> 1<head> 2<template> 2<meta> 1<body>")]
    [Arguments(
        "<!DOCTYPE html><table><select><template></template></select>",
        "0<html> 1<head> 1<body> 2<select> 3<template> 2<table>"
    )]
    [Arguments(
        "<!DOCTYPE html><template><select><template></template><option></select></template>",
        "0<html> 1<head> 2<template> 3<select> 4<template> 4<option> 1<body>"
    )]
    [Arguments(
        "<!DOCTYPE html><table><tr><td><table></table>x",
        "0<html> 1<head> 1<body> 2<table> 3<tbody> 4<tr> 5<td> 6<table> 6\"x\""
    )]
    [Arguments(
        "<!DOCTYPE html><template><table></table><div></template>",
        "0<html> 1<head> 2<template> 3<table> 3<div> 1<body>"
    )]
    [Arguments(
        "<!DOCTYPE html><template><!--a--><!DOCTYPE x>t<base><link><meta><title>t</title><style></style><script></script><noframes></noframes><basefont><bgsound><template></template></div></template>",
        "0<html> 1<head> 2<template> 3<!--a--> 3\"t\" 3<base> 3<link> 3<meta> 3<title> 4\"t\" 3<style> 3<script> 3<noframes> 3<basefont> 3<bgsound> 3<template> 1<body>"
    )]
    [Arguments(
        "<!DOCTYPE html><template><colgroup></template><template><thead></template><template><tfoot></template><template><caption></template><template><th></template><template><p></template>",
        "0<html> 1<head> 2<template> 3<colgroup> 2<template> 3<thead> 2<template> 3<tfoot> 2<template> 3<caption> 2<template> 3<th> 2<template> 3<p> 1<body>"
    )]
    [Arguments("<!DOCTYPE html><template><template><td>", "0<html> 1<head> 2<template> 3<template> 4<td> 1<body>")]
    [Arguments("<!DOCTYPE html><template><b><p></template>x", "0<html> 1<head> 2<template> 3<b> 4<p> 1<body> 2\"x\"")]
    [Arguments(
        "<!DOCTYPE html><svg>\0a<!--f--><!DOCTYPE x><g/><altglyph></altglyph></g></x></svg>",
        "0<html> 1<head> 1<body> 2<svg:svg> 3\"\uFFFDa\" 3<!--f--> 3<svg:g> 3<svg:altGlyph>"
    )]
    [Arguments("<!DOCTYPE html><svg><p>a", "0<html> 1<head> 1<body> 2<svg:svg> 2<p> 3\"a\"")]
    [Arguments("<!DOCTYPE html><svg></p>a", "0<html> 1<head> 1<body> 2<svg:svg> 2<p> 2\"a\"")]
    [Arguments("<!DOCTYPE html><svg></br>", "0<html> 1<head> 1<body> 2<svg:svg> 2<br>")]
    [Arguments("<!DOCTYPE html><svg><font color=red>a", "0<html> 1<head> 1<body> 2<svg:svg> 2<font color=red> 3\"a\"")]
    [Arguments("<!DOCTYPE html><svg><font face=a>a", "0<html> 1<head> 1<body> 2<svg:svg> 2<font face=a> 3\"a\"")]
    [Arguments("<!DOCTYPE html><svg><font size=1>a", "0<html> 1<head> 1<body> 2<svg:svg> 2<font size=1> 3\"a\"")]
    [Arguments("<!DOCTYPE html><svg><font>a</font></svg>", "0<html> 1<head> 1<body> 2<svg:svg> 3<svg:font> 4\"a\"")]
    [Arguments(
        "<!DOCTYPE html><math><mi><b>a</b><mglyph/><malignmark/></mi><annotation-xml encoding=text/HTML><div></div></annotation-xml><annotation-xml encoding=application/xhtml+xml><p>x</p></annotation-xml><annotation-xml><svg></svg></annotation-xml><annotation-xml encoding=x><b></math>",
        "0<html> 1<head> 1<body> 2<math:math> 3<math:mi> 4<b> 5\"a\" 4<math:mglyph> 4<math:malignmark> 3<math:annotation-xml encoding=text/HTML> 4<div> 3<math:annotation-xml encoding=application/xhtml+xml> 4<p> 5\"x\" 3<math:annotation-xml> 4<svg:svg> 3<math:annotation-xml encoding=x> 2<b>"
    )]
    [Arguments(
        "<!DOCTYPE html><math><mo></p></mo><ms></ms><mn></mn><mtext><div></div></mtext></math>",
        "0<html> 1<head> 1<body> 2<math:math> 3<math:mo> 4<p> 3<math:ms> 3<math:mn> 3<math:mtext> 4<div>"
    )]
    [Arguments(
        "<!DOCTYPE html><svg><desc><math></math></desc><title><b>t</b></title></svg>",
        "0<html> 1<head> 1<body> 2<svg:svg> 3<svg:desc> 4<math:math> 3<svg:title> 4<b> 5\"t\""
    )]
    [Arguments("<!DOCTYPE html><div><svg><g></div>x", "0<html> 1<head> 1<body> 2<div> 3<svg:svg> 4<svg:g> 2\"x\"")]
    [Arguments(
        "<!DOCTYPE html><svg><g><foreignObject><div></svg>x",
        "0<html> 1<head> 1<body> 2<svg:svg> 3<svg:g> 4<svg:foreignObject> 5<div> 6\"x\""
    )]
    [Arguments(
        "<!DOCTYPE html><svg xlink:href=a xml:lang=b xmlns:xlink=c definitionurl=d></svg><math definitionurl=d></math>",
        "0<html> 1<head> 1<body> 2<svg:svg xlink:href=a xml:lang=b definitionurl=d> 2<math:math definitionURL=d>"
    )]
    [Arguments(
        "<!DOCTYPE html><svg><![CDATA[a<b]]><![CDATA[]]></svg><![CDATA[x]]>",
        "0<html> 1<head> 1<body> 2<svg:svg> 3\"a<b\" 2<!--[CDATA[x]]-->"
    )]
    [Arguments("<!DOCTYPE html><svg><![CDATA[a", "0<html> 1<head> 1<body> 2<svg:svg> 3\"a\"")]
    [Arguments(
        "<!DOCTYPE html><p><span><math><mi><p></span></p>",
        "0<html> 1<head> 1<body> 2<p> 3<span> 4<math:math> 5<math:mi> 6<p>"
    )]
    [Arguments("<", "0<html> 1<head> 1<body> 2\"<\"")]
    [Arguments("a</", "0<html> 1<head> 1<body> 2\"a</\"")]
    [Arguments(
        "<!DOCTYPE html>a</>b</ x>c<?pi>d< e<!x>f<![if]>",
        "0<html> 1<head> 1<body> 2\"ab\" 2<!-- x--> 2\"c\" 2<!--?pi--> 2\"d< e\" 2<!--x--> 2\"f\" 2<!--[if]-->"
    )]
    [Arguments(
        "<!DOCTYPE html><!-->a<!--->b<!--x--!>c<!--<!--y-->d",
        "0<!----> 0<html> 1<head> 1<body> 2\"a\" 2<!----> 2\"b\" 2<!--x--> 2\"c\" 2<!--<!- -y--> 2\"d\""
    )]
    [Arguments("<!DOCTYPE html><!--z", "0<!--z--> 0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE html><!--", "0<!----> 0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE html><!x", "0<!--x--> 0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE html></ x", "0<!-- x--> 0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE", "0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE ", "0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE>", "0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE html", "0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE html ", "0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE x>", "0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE html PUBLIC \"a\" \"b\">", "0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE html PUBLIC 'a'>", "0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE html SYSTEM \"a\">", "0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE html PUBLIC>", "0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE html SYSTEM>", "0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE html bogus>", "0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE html PUBLIC \"a", "0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE html SYSTEM \"a\"", "0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE html>a\r\nb\rc", "0<html> 1<head> 1<body> 2\"a\nb\nc\"")]
    [Arguments(
        "<!DOCTYPE html><p =a b=c/ d='e'f=g h=>i",
        "0<html> 1<head> 1<body> 2<p U00003Da= b=c/ d=e f=g h=> 3\"i\""
    )]
    [Arguments("<!DOCTYPE html><p a\"b='' c=d\"e=f>x", "0<html> 1<head> 1<body> 2<p aU000022b= c=d\"e=f> 3\"x\"")]
    [Arguments("<!DOCTYPE html><p a=", "0<html> 1<head> 1<body>")]
    [Arguments("<!DOCTYPE html><p a='x", "0<html> 1<head> 1<body>")]
    [Arguments(
        "<!DOCTYPE html><p a=\"x&amp;\0\" b=\0x&amp;&lt>y",
        "0<html> 1<head> 1<body> 2<p a=x&\uFFFD b=\uFFFDx&<> 3\"y\""
    )]
    [Arguments("<!DOCTYPE html><p a></p a=1/>", "0<html> 1<head> 1<body> 2<p a=>")]
    [Arguments("<!DOCTYPE html><br/ x>", "0<html> 1<head> 1<body> 2<br x=>")]
    [Arguments(
        "<!DOCTYPE html>a & &; &#; &#x; &#xZ; &#65 &amp &ampx &notin; &foo; &foo &#xFDD0; &#1; &#127; &#xFFFE; &#9; &#99999999999; &",
        "0<html> 1<head> 1<body> 2\"a & &; &#; &#x; &#xZ; A & &x \u2209 &foo; &foo \uFDD0 \uFFFD \u007F \uFFFD \t \uFFFD &\""
    )]
    [Arguments(
        "<!DOCTYPE html><title>a&lt;</titlex></title >b",
        "0<html> 1<head> 2<title> 3\"a<</titlex>\" 1<body> 2\"b\""
    )]
    [Arguments("<!DOCTYPE html><style>\0</style", "0<html> 1<head> 2<style> 3\"\uFFFD</style\" 1<body>")]
    [Arguments("<!DOCTYPE html><script></script/>x", "0<html> 1<head> 2<script> 1<body> 2\"x\"")]
    [Arguments(
        "<!DOCTYPE html><script><!-- <script></script> --></script>x",
        "0<html> 1<head> 2<script> 3\"<!-- <script></script> -->\" 1<body> 2\"x\""
    )]
    [Arguments("<!DOCTYPE html><script><!-- </script>x", "0<html> 1<head> 2<script> 3\"<!-- \" 1<body> 2\"x\"")]
    [Arguments("<!DOCTYPE html><script><!--> </script>x", "0<html> 1<head> 2<script> 3\"<!--> \" 1<body> 2\"x\"")]
    [Arguments("<!DOCTYPE html><script><!---> </script>x", "0<html> 1<head> 2<script> 3\"<!---> \" 1<body> 2\"x\"")]
    [Arguments(
        "<!DOCTYPE html><script><!-- <script> </script> </script>x",
        "0<html> 1<head> 2<script> 3\"<!-- <script> </script> \" 1<body> 2\"x\""
    )]
    [Arguments(
        "<!DOCTYPE html><script><!-- <scripts> </script>x",
        "0<html> 1<head> 2<script> 3\"<!-- <scripts> \" 1<body> 2\"x\""
    )]
    [Arguments(
        "<!DOCTYPE html><script><!-- <script> --> </script>x",
        "0<html> 1<head> 2<script> 3\"<!-- <script> --> \" 1<body> 2\"x\""
    )]
    [Arguments(
        "<!DOCTYPE html><SCRIPT><!-- <ScRiPt> </SCRIPT> --></script>x",
        "0<html> 1<head> 2<script> 3\"<!-- <ScRiPt> </SCRIPT> -->\" 1<body> 2\"x\""
    )]
    [Arguments(
        "<!DOCTYPE html><script><!-- <script/> </script> --></script>x",
        "0<html> 1<head> 2<script> 3\"<!-- <script/> </script> -->\" 1<body> 2\"x\""
    )]
    [Arguments(
        "<!DOCTYPE html><script><!-- <script> --> <script> </script> </script>x",
        "0<html> 1<head> 2<script> 3\"<!-- <script> --> <script> \" 2\" \" 1<body> 2\"x\""
    )]
    [Arguments(
        "<!DOCTYPE html><script><!-- <script> </script>",
        "0<html> 1<head> 2<script> 3\"<!-- <script> </script>\" 1<body>"
    )]
    [Arguments("<!DOCTYPE html><plaintext>\0", "0<html> 1<head> 1<body> 2<plaintext> 3\"\uFFFD\"")]
    [Arguments("<!DOCTYPE html><P>a</P><DiV ID=A>\0</dIv>", "0<html> 1<head> 1<body> 2<p> 3\"a\" 2<div id=A>")]
    [Arguments(
        "<!DOCTYPE html><p><b a=1><b a=1><b a=1><b a=1></p>x",
        "0<html> 1<head> 1<body> 2<p> 3<b a=1> 4<b a=1> 5<b a=1> 6<b a=1> 2<b a=1> 3<b a=1> 4<b a=1> 5\"x\""
    )]
    [Arguments(
        "<!DOCTYPE html><p><b a=1><b a=2><b><b c=1></p>x",
        "0<html> 1<head> 1<body> 2<p> 3<b a=1> 4<b a=2> 5<b> 6<b c=1> 2<b a=1> 3<b a=2> 4<b> 5<b c=1> 6\"x\""
    )]
    [Arguments("<!DOCTYPE html><svg><clippath></CLIPPATH></svg>", "0<html> 1<head> 1<body> 2<svg:svg> 3<svg:clipPath>")]
    public async Task Tree_IsBuiltAsTheAlgorithmSays(string html, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Tree(html)).IsEqualTo(expected);
    }

    // Only a document in quirks mode lets a table stay inside a paragraph.
    [Test]
    [Arguments("<!DOCTYPE html>", false)]
    [Arguments("<!DOCTYPE html SYSTEM \"about:legacy-compat\">", false)]
    [Arguments("<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"x\">", false)]
    [Arguments("<!DOCTYPE x>", true)]
    [Arguments("<!DOCTYPE>", true)]
    [Arguments("<!DOCTYPE html PUBLIC \"HTML\">", true)]
    [Arguments("<!DOCTYPE html PUBLIC \"a\" \"http://www.ibm.com/data/dtd/v11/ibmxhtml1-transitional.dtd\">", true)]
    [Arguments("<!DOCTYPE html PUBLIC \"-//IETF//DTD HTML//EN\">", true)]
    [Arguments("<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\">", true)]
    [Arguments("<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Transitional//EN\">", true)]
    [Arguments("<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Transitional//EN\" \"x\">", false)]
    [Arguments("<!DOCTYPE html bogus>", true)]
    [Arguments("<!DOCTYPE html SYSTEM>", true)]
    [Arguments("", true)]
    public async Task Doctype_DecidesTheQuirksMode(string doctype, bool quirks, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var actual = Tree(doctype + "<p><table>");

        await Assert.That(actual.EndsWith("3<table>", StringComparison.Ordinal)).IsEqualTo(quirks);
    }
}
