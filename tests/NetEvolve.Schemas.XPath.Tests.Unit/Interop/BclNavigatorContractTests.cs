namespace NetEvolve.Schemas.XPath.Tests.Unit.Interop;

using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using System.Xml.XPath;
using System.Xml.Xsl;

/// <summary>
/// Characterizes what the base class library navigators report, rule by rule, so the navigator over the library tree has a named
/// reference (#2702, slice 0). The reference is named per rule: <c>XPathDocument</c> (loaded with <see cref="XmlSpace.Preserve"/>)
/// for node kinds and whitespace, and all three navigators where they agree.
/// </summary>
public class BclNavigatorContractTests
{
    private static List<string> Namespaces(XPathNavigator element, XPathNamespaceScope scope)
    {
        var result = new List<string>();
        var cursor = element.Clone();
        if (cursor.MoveToFirstNamespace(scope))
        {
            do
            {
                result.Add(cursor.LocalName + "=" + cursor.Value);
            } while (cursor.MoveToNextNamespace(scope));
        }

        result.Sort(StringComparer.Ordinal);
        return result;
    }

    private static XPathNavigator Select(XPathNavigator navigator, string expression)
    {
        var node = navigator.SelectSingleNode(expression);
        return node ?? throw new InvalidOperationException(expression);
    }

    [Test]
    public async Task NodeTypes_OfEveryKind_AreRootCommentElementProcessingInstructionText()
    {
        foreach (var (name, navigator) in NavigatorCorpus.References(NavigatorCorpus.Compact))
        {
            var cursor = navigator.Clone();
            await Assert.That(cursor.NodeType).IsEqualTo(XPathNodeType.Root).Because(name);
            await Assert.That(cursor.MoveToFirstChild()).IsTrue();
            await Assert.That(cursor.NodeType).IsEqualTo(XPathNodeType.Element).Because(name);
            await Assert.That(cursor.MoveToFirstAttribute()).IsTrue();
            await Assert.That(cursor.NodeType).IsEqualTo(XPathNodeType.Attribute).Because(name);
            cursor.MoveToParent();
            await Assert.That(cursor.MoveToFirstChild()).IsTrue();
            await Assert.That(cursor.MoveToFirstChild()).IsTrue();
            await Assert.That(cursor.NodeType).IsEqualTo(XPathNodeType.Text).Because(name);
            cursor.MoveToParent();
            cursor.MoveToNext();
            await Assert.That(cursor.NodeType).IsEqualTo(XPathNodeType.Comment).Because(name);
            cursor.MoveToNext();
            await Assert.That(cursor.NodeType).IsEqualTo(XPathNodeType.ProcessingInstruction).Because(name);
            await Assert.That(cursor.LocalName).IsEqualTo("pi").Because(name);
            await Assert.That(cursor.Value).IsEqualTo("d").Because(name);
        }
    }

    [Test]
    public async Task WhitespaceKinds_XPathDocumentSplitsThem_TheOtherNavigatorsReportText()
    {
        // D3: only XPathDocument distinguishes the kinds; XDocument reports Text, XmlDocument reports Whitespace and SignificantWhitespace.
        var types = new List<XPathNodeType>();
        var root = NavigatorCorpus.FromXPathDocument(NavigatorCorpus.Mixed);
        foreach (var path in new[] { "/*/text()[1]", "/*/*[2]/text()", "/*/*[3]/text()" })
        {
            types.Add(Select(root, path).NodeType);
        }

        await Assert.That(types[0]).IsEqualTo(XPathNodeType.Whitespace);
        await Assert.That(types[1]).IsEqualTo(XPathNodeType.Whitespace);
        await Assert.That(types[2]).IsEqualTo(XPathNodeType.SignificantWhitespace);

        var xdocument = NavigatorCorpus.FromXDocument(NavigatorCorpus.Mixed);
        await Assert.That(Select(xdocument, "/*/*[2]/text()").NodeType).IsEqualTo(XPathNodeType.Text);
        await Assert.That(Select(xdocument, "/*/*[3]/text()").NodeType).IsEqualTo(XPathNodeType.Text);
    }

    [Test]
    public async Task WhitespaceKinds_AreInvisibleToXslt_BecauseLoadedInputCannotBeStripped()
    {
        // The reason D3 falls back to Text: xsl:strip-space is refused for every navigator that is already loaded.
        const string stylesheet =
            "<xsl:stylesheet version=\"1.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"><xsl:strip-space elements=\"*\"/>"
            + "<xsl:output method=\"text\"/><xsl:template match=\"/\"><xsl:value-of select=\"count(//text())\"/></xsl:template></xsl:stylesheet>";
        var transform = new XslCompiledTransform();
        using (var reader = XmlReader.Create(new StringReader(stylesheet)))
        {
            transform.Load(reader);
        }

        foreach (var (name, navigator) in NavigatorCorpus.References("<r>\n <a>x</a>\n</r>"))
        {
            using var writer = new StringWriter();
            Action run = () => transform.Transform(navigator, null, writer);
            await Assert.That(run).Throws<XsltException>().Because(name);
        }
    }

    [Test]
    public async Task NamespaceScopes_AllAddsXml_ExcludeXmlAndLocalDoNot()
    {
        foreach (var (name, navigator) in NavigatorCorpus.References(NavigatorCorpus.Mixed))
        {
            var r = Select(navigator, "/*");
            await Assert
                .That(Namespaces(r, XPathNamespaceScope.All))
                .IsEquivalentTo(["=urn:d", "p=urn:p", "xml=http://www.w3.org/XML/1998/namespace"])
                .Because(name);
            await Assert
                .That(Namespaces(r, XPathNamespaceScope.ExcludeXml))
                .IsEquivalentTo(["=urn:d", "p=urn:p"])
                .Because(name);
            await Assert
                .That(Namespaces(r, XPathNamespaceScope.Local))
                .IsEquivalentTo(["=urn:d", "p=urn:p"])
                .Because(name);

            var s = Select(navigator, "/*/*[2]");
            await Assert
                .That(Namespaces(s, XPathNamespaceScope.ExcludeXml))
                .IsEquivalentTo(["=urn:d", "p=urn:p"])
                .Because(name);
            await Assert.That(Namespaces(s, XPathNamespaceScope.Local)).IsEmpty().Because(name);
        }
    }

    [Test]
    public async Task NamespaceUndeclaration_IsReportedAsAnEmptyUriNode_ByEveryBclNavigator()
    {
        // XDM has no namespace node for the empty URI: the navigator over the library tree deliberately does not report this node.
        foreach (var (name, navigator) in NavigatorCorpus.References(NavigatorCorpus.Mixed))
        {
            var e = Select(navigator, "/*/*[1]");
            await Assert
                .That(Namespaces(e, XPathNamespaceScope.ExcludeXml))
                .IsEquivalentTo(["=", "p=urn:p"])
                .Because(name);
            await Assert.That(Namespaces(e, XPathNamespaceScope.Local)).IsEquivalentTo(["="]).Because(name);
        }
    }

    [Test]
    public async Task NamespaceNodes_HaveThePrefixAsLocalNameAndTheUriAsValue()
    {
        foreach (var (name, navigator) in NavigatorCorpus.References(NavigatorCorpus.Compact))
        {
            var cursor = Select(navigator, "/*");
            await Assert.That(cursor.MoveToFirstNamespace(XPathNamespaceScope.ExcludeXml)).IsTrue().Because(name);
            await Assert.That(cursor.NodeType).IsEqualTo(XPathNodeType.Namespace).Because(name);
            await Assert.That(cursor.LocalName).IsEqualTo("p").Because(name);
            await Assert.That(cursor.Value).IsEqualTo("urn:p").Because(name);
            await Assert.That(cursor.NamespaceURI).IsEmpty().Because(name);
            await Assert.That(cursor.MoveToParent()).IsTrue().Because(name);
            await Assert.That(cursor.LocalName).IsEqualTo("a").Because(name);
        }
    }

    [Test]
    public async Task BaseUri_IsTheDocumentUriForEveryNode_AndIgnoresXmlBase()
    {
        // XDM base-uri honors xml:base; the navigator over the library tree reports that, and deviates from this reference on purpose.
        const string xml = "<r xml:base=\"http://ex/b/\"><c xml:base=\"d/\"><e/></c></r>";
        var navigator = NavigatorCorpus.FromXPathDocument(xml);
        await Assert.That(navigator.BaseURI).IsEqualTo(NavigatorCorpus.DocumentUri);
        await Assert.That(Select(navigator, "/r").BaseURI).IsEqualTo(NavigatorCorpus.DocumentUri);
        await Assert.That(Select(navigator, "//e").BaseURI).IsEqualTo(NavigatorCorpus.DocumentUri);
        await Assert
            .That(Select(navigator, "/r/@*[local-name()='base']").BaseURI)
            .IsEqualTo(NavigatorCorpus.DocumentUri);

        // Without a system identifier the base is the empty string, never null.
        await Assert.That(NavigatorCorpus.FromXDocument(xml).BaseURI).IsEqualTo(string.Empty);
        await Assert.That(NavigatorCorpus.FromXmlDocument(xml).BaseURI).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task IsEmptyElement_IsTrueOnlyForTheSelfClosingForm_InEveryBclNavigator()
    {
        foreach (var (name, navigator) in NavigatorCorpus.References(NavigatorCorpus.Mixed))
        {
            await Assert.That(Select(navigator, "//*[local-name()='n']").IsEmptyElement).IsTrue().Because(name);
            await Assert.That(Select(navigator, "//*[local-name()='m']").IsEmptyElement).IsFalse().Because(name);
            await Assert.That(Select(navigator, "//*[local-name()='s']").IsEmptyElement).IsFalse().Because(name);
        }
    }

    [Test]
    public async Task ComparePosition_InOneTree_OrdersElementNamespacesAttributesChildren()
    {
        foreach (var (name, navigator) in NavigatorCorpus.References(NavigatorCorpus.Compact))
        {
            var element = Select(navigator, "/*");
            var attribute = element.Clone();
            attribute.MoveToFirstAttribute();
            var ns = element.Clone();
            ns.MoveToFirstNamespace(XPathNamespaceScope.ExcludeXml);
            var child = element.Clone();
            child.MoveToFirstChild();

            await Assert.That(element.ComparePosition(element.Clone())).IsEqualTo(XmlNodeOrder.Same).Because(name);
            await Assert.That(element.ComparePosition(ns)).IsEqualTo(XmlNodeOrder.Before).Because(name);
            await Assert.That(ns.ComparePosition(attribute)).IsEqualTo(XmlNodeOrder.Before).Because(name);
            await Assert.That(attribute.ComparePosition(child)).IsEqualTo(XmlNodeOrder.Before).Because(name);
            await Assert.That(child.ComparePosition(element)).IsEqualTo(XmlNodeOrder.After).Because(name);
        }
    }

    [Test]
    public async Task ComparePosition_AcrossTrees_IsUnknown_AndNeverTheSamePosition()
    {
        foreach (var (name, first) in NavigatorCorpus.References(NavigatorCorpus.Compact))
        {
            foreach (var (_, second) in NavigatorCorpus.References(NavigatorCorpus.Compact))
            {
                await Assert.That(first.ComparePosition(second)).IsEqualTo(XmlNodeOrder.Unknown).Because(name);
                await Assert.That(first.IsSamePosition(second)).IsFalse().Because(name);
            }
        }
    }

    [Test]
    public async Task Clone_IsIndependentOfTheOriginal()
    {
        foreach (var (name, navigator) in NavigatorCorpus.References(NavigatorCorpus.Compact))
        {
            var clone = navigator.Clone();
            await Assert.That(clone.MoveToFirstChild()).IsTrue().Because(name);
            await Assert.That(navigator.NodeType).IsEqualTo(XPathNodeType.Root).Because(name);
            await Assert.That(navigator.IsSamePosition(clone)).IsFalse().Because(name);
            clone.MoveToRoot();
            await Assert.That(navigator.IsSamePosition(clone)).IsTrue().Because(name);
        }
    }

    [Test]
    public async Task Value_OfElementAndRoot_IsTheConcatenatedText()
    {
        foreach (var (name, navigator) in NavigatorCorpus.References(NavigatorCorpus.Compact))
        {
            await Assert.That(navigator.Value).IsEqualTo("t1t2xt3").Because(name);
            await Assert.That(Select(navigator, "/a/b[2]").Value).IsEqualTo("t2xt3").Because(name);
            await Assert.That(Select(navigator, "/a/@id").Value).IsEqualTo("1").Because(name);
        }
    }

    [Test]
    public async Task MoveToId_FindsNothing_WithoutADtd_AndXDocumentDoesNotSupportIt()
    {
        await Assert.That(NavigatorCorpus.FromXPathDocument(NavigatorCorpus.Compact).MoveToId("1")).IsFalse();
        await Assert.That(NavigatorCorpus.FromXmlDocument(NavigatorCorpus.Compact).MoveToId("1")).IsFalse();

        var xdocument = NavigatorCorpus.FromXDocument(NavigatorCorpus.Compact);
        Func<bool> moveToId = () => xdocument.MoveToId("1");
        await Assert.That(moveToId).Throws<NotSupportedException>();
    }

    [Test]
    public async Task Mutators_ThrowNotSupported_OnXPathDocument()
    {
        var readOnly = NavigatorCorpus.FromXPathDocument(NavigatorCorpus.Compact);
        Action mutate = () => readOnly.SetValue("x");
        await Assert.That(mutate).Throws<NotSupportedException>();
    }
}
