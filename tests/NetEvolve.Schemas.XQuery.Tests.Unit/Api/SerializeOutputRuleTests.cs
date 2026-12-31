namespace NetEvolve.Schemas.XQuery.Tests.Unit.Api;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;

/// <summary>Output rules of <c>fn:serialize</c>: HTML processing instructions, character maps of the markup methods, and prefix undeclarations.</summary>
public class SerializeOutputRuleTests
{
    private static string Run(string query, XQueryVersion version = XQueryVersion.V40)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: version);
        if (!compiled.Success)
        {
            return compiled.Diagnostic.Code;
        }

        using var context = new XPathEvaluationContext();
        var result = compiled.Program!.TryEvaluate(context);
        if (result.Status != XPathEvaluationStatus.Ok)
        {
            return result.Diagnostic.Code;
        }

        _ = result.Value[0].TryGetString(out var text);
        return text!;
    }

    [Test]
    [Arguments("<?pi data?>", "<!--?pi data?-->")]
    [Arguments("<?pi?>", "<!--?pi?-->")]
    [Arguments("<?pi data--with--hyphens?>", "<!--?pi data- -with- -hyphens?-->")]
    [Arguments("<?pi -----?>", "<!--?pi - - - - -?-->")]
    [Arguments("<?a--b c?>", "<!--?a- -b c?-->")]
    public async Task Html5_ProcessingInstruction_IsWrittenAsAComment(string instruction, string expected) =>
        await Assert
            .That(Run($"serialize(<body><p>{instruction}</p></body>, map {{ 'method': 'html' }})"))
            .IsEqualTo($"<body><p>{expected}</p></body>");

    [Test]
    public async Task HtmlBefore5_ProcessingInstruction_EndsWithGreaterThan() =>
        await Assert
            .That(Run("serialize(<p><?pi data?></p>, map { 'method': 'html', 'html-version': 4.01 })"))
            .IsEqualTo("<p><?pi data></p>");

    [Test]
    public async Task Html31_ProcessingInstruction_IsUnchanged() =>
        await Assert
            .That(Run("serialize(<p><?pi data?></p>, map { 'method': 'html' })", XQueryVersion.V31))
            .IsEqualTo("<p><?pi data></p>");

    [Test]
    [Arguments("html", "true()", "<a href=\"z\">Z</a>")]
    [Arguments("html", "false()", "<a href=\"Z\">Z</a>")]
    [Arguments("xhtml", "true()", "<a href=\"z\">Z</a>")]
    [Arguments("xhtml", "false()", "<a href=\"Z\">Z</a>")]
    public async Task Markup_CharacterMap_SkipsEscapedUriAttributes(string method, string escape, string expected)
    {
        const string Namespace = " xmlns=\"http://www.w3.org/1999/xhtml\"";
        var namespaced = method == "xhtml" ? Namespace : string.Empty;

        var text = Run(
            $"serialize(<a{namespaced} href='z'>z</a>, map {{ 'method': '{method}', 'escape-uri-attributes': {escape}, 'use-character-maps': map {{ 'z': 'Z' }} }})"
        );

        await Assert.That(text.Replace(Namespace, string.Empty, System.StringComparison.Ordinal)).IsEqualTo(expected);
    }

    [Test]
    public async Task Html_CharacterMapReplacement_IsNotEscapedAndSkipsComments() =>
        await Assert
            .That(
                Run(
                    "serialize(<p t='z'>z<!--z--></p>, map { 'method': 'html', 'use-character-maps': map { 'z': '<&amp;>' } })"
                )
            )
            .IsEqualTo("<p t=\"<&>\"><&><!--z--></p>");

    // Without namespace inheritance the constructed child does not have the prefix of its parent in scope.
    private const string Undeclaring =
        "declare copy-namespaces preserve, no-inherit; let $b := <b><c/></b> return serialize(<a xmlns:p=\"urn:p\">{$b}</a>, ";

    [Test]
    [Arguments("xml")]
    [Arguments("xhtml")]
    public async Task Version11_UndeclarePrefixes_WritesTheUndeclarationOnce(string method) =>
        await Assert
            .That(Run($"{Undeclaring}map {{ 'method': '{method}', 'version': '1.1', 'undeclare-prefixes': true() }})"))
            .Contains("<b xmlns:p=\"\"><c");

    [Test]
    public async Task Version11_WithoutUndeclarePrefixes_WritesNoUndeclaration() =>
        await Assert
            .That(Run($"{Undeclaring}map {{ 'method': 'xml', 'version': '1.1' }})"))
            .IsEqualTo("<a xmlns:p=\"urn:p\"><b><c/></b></a>");

    [Test]
    public async Task Version11_UndeclarePrefixesOfAParameterElement_IsApplied() =>
        await Assert
            .That(
                Run(
                    $"{Undeclaring}<o:serialization-parameters xmlns:o=\"http://www.w3.org/2010/xslt-xquery-serialization\"><o:version value=\"1.1\"/><o:undeclare-prefixes value=\"yes\"/></o:serialization-parameters>)"
                )
            )
            .Contains("<b xmlns:p=\"\">");

    [Test]
    public async Task Html_UndeclarePrefixes_HasNoEffect() =>
        await Assert
            .That(Run($"{Undeclaring}map {{ 'method': 'html', 'version': '5.0', 'undeclare-prefixes': true() }})"))
            .DoesNotContain("xmlns:p=\"\"");

    [Test]
    public async Task Version10_UndeclarePrefixes_IsSEPM0010() =>
        await Assert.That(Run("serialize(<a/>, map { 'undeclare-prefixes': true() })")).IsEqualTo("SEPM0010");
}
