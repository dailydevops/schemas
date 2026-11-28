namespace NetEvolve.Schemas.Schematron.Tests.Unit.Patterns;

using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Bindings.Xslt1;
using NetEvolve.Schemas.Schematron.Patterns;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using static PatternFixture;

/// <summary>
/// The pattern start <c>id()</c> (#67) on the real XPath engine and a tree with ID typing from an internal DTD subset: the
/// pattern matches the identified element and, in a path pattern, the nodes below it.
/// </summary>
public class PatternIdStartMatchTests
{
    private const string WithDtd =
        "<!DOCTYPE doc [<!ELEMENT doc ANY><!ATTLIST item id ID #IMPLIED><!ATTLIST other id CDATA #IMPLIED>]>"
        + "<doc><item id=\"x\"><c n=\"1\"/><g><c n=\"2\"/></g></item><item id=\"y\"><c n=\"3\"/></item>"
        + "<other id=\"x\"><c n=\"4\"/></other></doc>";

    private static string Matching(string pattern, string xml)
    {
        var binding = new XPath10QueryBinding("xslt", allowsXsltInstructions: true);
        var tree = new XPathNode(
            XmlDocumentLoader.Load(xml.AsSpan(), XmlReaderOptions.Default.WithDtdProcessing(true)).Document
        );
        var matcher = new PatternMatcher(binding);
        var compiled = Compile(matcher, pattern);
        using var run = binding.BeginRun(new QueryResources(DenyAllResourceResolver.Instance), CancellationToken.None);
        var found = new List<string>();
        Visit(matcher, compiled, run, tree.Node, found);
        return string.Join(",", found);
    }

    private static void Visit(
        PatternMatcher matcher,
        CompiledPattern compiled,
        IQueryRun run,
        XmlNode node,
        List<string> found
    )
    {
        _ = matcher.Matches(compiled, run, new XPathNode(node), out var matched);
        if (matched)
        {
            found.Add(node.Kind + ":" + node.Tree!.Names.GetString(node.Name.Local));
        }

        for (var attribute = node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextSibling)
        {
            Visit(matcher, compiled, run, attribute, found);
        }

        for (var child = node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            Visit(matcher, compiled, run, child, found);
        }
    }

    [Test]
    [Arguments("id('x')", "Element:item")]
    [Arguments("id('none')", "")]
    [Arguments("id('x y')", "Element:item,Element:item")]
    [Arguments("id('x')/c", "Element:c")]
    [Arguments("id('x')//c", "Element:c,Element:c")]
    [Arguments("id('x')/g/c", "Element:c")]
    [Arguments("id('x')/c/@n", "Attribute:n")]
    public async Task Matches_IdStart_MatchesTheIdentifiedElementAndTheNodesBelowIt(string pattern, string expected) =>
        await Assert.That(Matching(pattern, WithDtd)).IsEqualTo(expected);

    [Test]
    public async Task Matches_IdStartWithoutIdTyping_MatchesNothing() =>
        await Assert
            .That(Matching("id('x')//c", WithDtd.Substring(WithDtd.IndexOf("<doc>", System.StringComparison.Ordinal))))
            .IsEqualTo("");
}
