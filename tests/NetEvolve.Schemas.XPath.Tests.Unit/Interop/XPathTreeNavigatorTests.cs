namespace NetEvolve.Schemas.XPath.Tests.Unit.Interop;

using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using System.Xml.XPath;
using System.Xml.Xsl;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Interop;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The navigator over the library tree (#2702, slice 1): the contract of <see cref="XPathNavigator"/> over our own trees.</summary>
public class XPathTreeNavigatorTests
{
    private static XmlDocumentTree Tree(string xml, string? documentUri = NavigatorCorpus.DocumentUri) =>
        XmlDocumentLoader.Load(xml.AsSpan(), null, documentUri is null ? null : new Uri(documentUri));

    private static XPathNavigator Navigator(string xml, string? documentUri = NavigatorCorpus.DocumentUri) =>
        Tree(xml, documentUri).CreateNavigator();

    private static XPathNavigator Select(XPathNavigator navigator, string expression) =>
        navigator.SelectSingleNode(expression) ?? throw new InvalidOperationException(expression);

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

        return result;
    }

    [Test]
    public async Task Dump_OfACompactDocument_EqualsEveryBclNavigator()
    {
        var expected = NavigatorCorpus.Dump(NavigatorCorpus.FromXDocument(NavigatorCorpus.Compact));
        await Assert.That(NavigatorCorpus.Dump(Navigator(NavigatorCorpus.Compact))).IsEqualTo(expected);
        await Assert
            .That(NavigatorCorpus.Dump(NavigatorCorpus.FromXPathDocument(NavigatorCorpus.Compact)))
            .IsEqualTo(expected);
        await Assert
            .That(NavigatorCorpus.Dump(NavigatorCorpus.FromXmlDocument(NavigatorCorpus.Compact)))
            .IsEqualTo(expected);
    }

    [Test]
    public async Task Dump_OfAMixedDocument_EqualsTheXDocumentNavigator_WithoutNamespaceSets()
    {
        // D3: whitespace is Text, as XDocument reports it. The namespace sets differ by the undeclaration and are pinned separately.
        var expected = NavigatorCorpus.Dump(
            NavigatorCorpus.FromXDocument(NavigatorCorpus.Mixed),
            includeNamespaces: false
        );
        await Assert
            .That(NavigatorCorpus.Dump(Navigator(NavigatorCorpus.Mixed), includeNamespaces: false))
            .IsEqualTo(expected);
    }

    [Test]
    public async Task NodeTypes_OfEveryKind_AreMapped()
    {
        var navigator = Navigator(NavigatorCorpus.Compact);
        await Assert.That(navigator.NodeType).IsEqualTo(XPathNodeType.Root);
        await Assert.That(Select(navigator, "/a").NodeType).IsEqualTo(XPathNodeType.Element);
        await Assert.That(Select(navigator, "/a/@id").NodeType).IsEqualTo(XPathNodeType.Attribute);
        await Assert.That(Select(navigator, "/a/b[1]/text()").NodeType).IsEqualTo(XPathNodeType.Text);
        await Assert.That(Select(navigator, "/a/comment()").NodeType).IsEqualTo(XPathNodeType.Comment);
        var pi = Select(navigator, "/a/processing-instruction()");
        await Assert.That(pi.NodeType).IsEqualTo(XPathNodeType.ProcessingInstruction);
        await Assert.That(pi.LocalName).IsEqualTo("pi");
        await Assert.That(pi.Name).IsEqualTo("pi");
        await Assert.That(pi.Value).IsEqualTo("d");
    }

    [Test]
    public async Task Whitespace_IsText_NeverWhitespaceOrSignificantWhitespace()
    {
        var navigator = Navigator(NavigatorCorpus.Mixed);
        await Assert.That(Select(navigator, "/*/text()[1]").NodeType).IsEqualTo(XPathNodeType.Text);
        await Assert.That(Select(navigator, "/*/*[3]/text()").NodeType).IsEqualTo(XPathNodeType.Text);
    }

    [Test]
    public async Task Names_OfElementsAndAttributes_AreSplitIntoPrefixLocalAndNamespace()
    {
        var navigator = Navigator(NavigatorCorpus.Mixed);
        var e = Select(navigator, "/*/*[1]");
        await Assert.That(e.Name).IsEqualTo("p:e");
        await Assert.That(e.LocalName).IsEqualTo("e");
        await Assert.That(e.Prefix).IsEqualTo("p");
        await Assert.That(e.NamespaceURI).IsEqualTo("urn:p");

        var r = Select(navigator, "/*");
        await Assert.That(r.Name).IsEqualTo("r");
        await Assert.That(r.Prefix).IsEmpty();
        await Assert.That(r.NamespaceURI).IsEqualTo("urn:d");
        await Assert.That(r.GetAttribute("b", "urn:p")).IsEqualTo("2");
        await Assert.That(r.GetAttribute("a", string.Empty)).IsEqualTo("1");
        await Assert.That(navigator.Name).IsEmpty();
        await Assert.That(navigator.NamespaceURI).IsEmpty();
    }

    [Test]
    public async Task IsEmptyElement_IsAlwaysFalse_BecauseTheModelKeepsNoSelfClosingForm()
    {
        var navigator = Navigator(NavigatorCorpus.Mixed);
        await Assert.That(Select(navigator, "//*[local-name()='n']").IsEmptyElement).IsFalse();
        await Assert.That(Select(navigator, "//*[local-name()='m']").IsEmptyElement).IsFalse();
    }

    [Test]
    public async Task Value_OfRootElementAndAttribute_IsTheStringValue()
    {
        var navigator = Navigator(NavigatorCorpus.Compact);
        await Assert.That(navigator.Value).IsEqualTo("t1t2xt3");
        await Assert.That(Select(navigator, "/a/b[2]").Value).IsEqualTo("t2xt3");
        await Assert.That(Select(navigator, "/a/@id").Value).IsEqualTo("1");
        await Assert.That(Select(navigator, "/a/comment()").Value).IsEqualTo("c");
    }

    [Test]
    public async Task Moves_WalkTheTree_AndReportFalseAtTheEnds()
    {
        var cursor = Navigator(NavigatorCorpus.Compact);
        await Assert.That(cursor.MoveToParent()).IsFalse();
        await Assert.That(cursor.MoveToNext()).IsFalse();
        await Assert.That(cursor.MoveToPrevious()).IsFalse();
        await Assert.That(cursor.MoveToFirstAttribute()).IsFalse();
        await Assert.That(cursor.MoveToFirstChild()).IsTrue();
        await Assert.That(cursor.LocalName).IsEqualTo("a");
        await Assert.That(cursor.MoveToFirstChild()).IsTrue();
        await Assert.That(cursor.LocalName).IsEqualTo("b");
        await Assert.That(cursor.MoveToPrevious()).IsFalse();
        await Assert.That(cursor.MoveToNext()).IsTrue();
        await Assert.That(cursor.NodeType).IsEqualTo(XPathNodeType.Comment);
        await Assert.That(cursor.MoveToNext()).IsTrue();
        await Assert.That(cursor.MoveToNext()).IsTrue();
        await Assert.That(cursor.LocalName).IsEqualTo("b");
        await Assert.That(cursor.MoveToPrevious()).IsTrue();
        await Assert.That(cursor.NodeType).IsEqualTo(XPathNodeType.ProcessingInstruction);
        await Assert.That(cursor.MoveToNext()).IsTrue();
        await Assert.That(cursor.MoveToNext()).IsTrue();
        await Assert.That(cursor.Name).IsEqualTo("p:e");
        await Assert.That(cursor.MoveToNext()).IsFalse();
        await Assert.That(cursor.MoveToFirst()).IsTrue();
        await Assert.That(cursor.LocalName).IsEqualTo("b");
        await Assert.That(cursor.MoveToFirstChild()).IsTrue();
        await Assert.That(cursor.MoveToParent()).IsTrue();
        await Assert.That(cursor.MoveToParent()).IsTrue();
        await Assert.That(cursor.LocalName).IsEqualTo("a");
        cursor.MoveToRoot();
        await Assert.That(cursor.NodeType).IsEqualTo(XPathNodeType.Root);
    }

    [Test]
    public async Task Attributes_AreVisitedInOrder_AndDoNotMoveToSiblings()
    {
        var cursor = Select(Navigator(NavigatorCorpus.Compact), "/a");
        await Assert.That(cursor.HasAttributes).IsTrue();
        await Assert.That(cursor.MoveToFirstAttribute()).IsTrue();
        await Assert.That(cursor.Name).IsEqualTo("id");
        await Assert.That(cursor.MoveToNext()).IsFalse();
        await Assert.That(cursor.MoveToPrevious()).IsFalse();
        await Assert.That(cursor.MoveToFirstChild()).IsFalse();
        await Assert.That(cursor.MoveToNextAttribute()).IsTrue();
        await Assert.That(cursor.Name).IsEqualTo("p:k");
        await Assert.That(cursor.MoveToNextAttribute()).IsFalse();
        await Assert.That(cursor.MoveToParent()).IsTrue();
        await Assert.That(cursor.LocalName).IsEqualTo("a");
        await Assert.That(cursor.MoveToAttribute("k", "urn:p")).IsTrue();
        await Assert.That(cursor.Value).IsEqualTo("2");
    }

    [Test]
    public async Task Clone_IsIndependent_AndMoveToFollowsIdentity()
    {
        var navigator = Navigator(NavigatorCorpus.Compact);
        var clone = navigator.Clone();
        await Assert.That(clone.MoveToFirstChild()).IsTrue();
        await Assert.That(navigator.NodeType).IsEqualTo(XPathNodeType.Root);
        await Assert.That(navigator.IsSamePosition(clone)).IsFalse();
        await Assert.That(navigator.MoveTo(clone)).IsTrue();
        await Assert.That(navigator.IsSamePosition(clone)).IsTrue();
        await Assert.That(navigator.LocalName).IsEqualTo("a");
    }

    [Test]
    public async Task MoveTo_AnotherTreeOrAnotherNavigatorKind_IsRefused_AndLeavesTheCursor()
    {
        var navigator = Select(Navigator(NavigatorCorpus.Compact), "/a");
        await Assert.That(navigator.MoveTo(Navigator(NavigatorCorpus.Compact))).IsFalse();
        await Assert.That(navigator.MoveTo(NavigatorCorpus.FromXDocument(NavigatorCorpus.Compact))).IsFalse();
        await Assert.That(navigator.LocalName).IsEqualTo("a");
    }

    [Test]
    public async Task ComparePosition_InOneTree_OrdersElementNamespacesAttributesChildren()
    {
        var navigator = Navigator(NavigatorCorpus.Compact);
        var element = Select(navigator, "/a");
        var attribute = element.Clone();
        attribute.MoveToFirstAttribute();
        var ns = element.Clone();
        ns.MoveToFirstNamespace(XPathNamespaceScope.ExcludeXml);
        var xml = element.Clone();
        xml.MoveToFirstNamespace(XPathNamespaceScope.All);
        while (xml.LocalName != "xml")
        {
            xml.MoveToNextNamespace(XPathNamespaceScope.All);
        }

        var child = element.Clone();
        child.MoveToFirstChild();

        await Assert.That(element.ComparePosition(element.Clone())).IsEqualTo(XmlNodeOrder.Same);
        await Assert.That(element.ComparePosition(ns)).IsEqualTo(XmlNodeOrder.Before);
        await Assert.That(ns.ComparePosition(xml)).IsEqualTo(XmlNodeOrder.Before);
        await Assert.That(xml.ComparePosition(attribute)).IsEqualTo(XmlNodeOrder.Before);
        await Assert.That(ns.ComparePosition(attribute)).IsEqualTo(XmlNodeOrder.Before);
        await Assert.That(attribute.ComparePosition(child)).IsEqualTo(XmlNodeOrder.Before);
        await Assert.That(child.ComparePosition(element)).IsEqualTo(XmlNodeOrder.After);
        await Assert.That(child.ComparePosition(xml)).IsEqualTo(XmlNodeOrder.After);
        await Assert.That(xml.ComparePosition(xml.Clone())).IsEqualTo(XmlNodeOrder.Same);
    }

    [Test]
    public async Task ComparePosition_AcrossTrees_IsUnknown_AndNeverTheSamePosition()
    {
        var first = Navigator(NavigatorCorpus.Compact);
        var second = Navigator(NavigatorCorpus.Compact);
        await Assert.That(first.ComparePosition(second)).IsEqualTo(XmlNodeOrder.Unknown);
        await Assert.That(first.IsSamePosition(second)).IsFalse();
        await Assert
            .That(first.ComparePosition(NavigatorCorpus.FromXDocument(NavigatorCorpus.Compact)))
            .IsEqualTo(XmlNodeOrder.Unknown);
    }

    [Test]
    public async Task IsDescendant_FollowsTheParentChain()
    {
        var navigator = Navigator(NavigatorCorpus.Compact);
        var a = Select(navigator, "/a");
        var x = Select(navigator, "//i");
        var attribute = Select(navigator, "/a/@id");
        await Assert.That(a.IsDescendant(x)).IsTrue();
        await Assert.That(a.IsDescendant(attribute)).IsTrue();
        await Assert.That(x.IsDescendant(a)).IsFalse();
        await Assert.That(a.IsDescendant(a)).IsFalse();
        await Assert.That(a.IsDescendant(Navigator(NavigatorCorpus.Compact))).IsFalse();
    }

    [Test]
    public async Task NamespaceScopes_AllAddsXml_ExcludeXmlAndLocalDoNot()
    {
        var navigator = Navigator(NavigatorCorpus.Mixed);
        var r = Select(navigator, "/*");
        await Assert
            .That(Namespaces(r, XPathNamespaceScope.All))
            .IsEquivalentTo(["=urn:d", "p=urn:p", "xml=http://www.w3.org/XML/1998/namespace"]);
        await Assert.That(Namespaces(r, XPathNamespaceScope.ExcludeXml)).IsEquivalentTo(["=urn:d", "p=urn:p"]);
        await Assert.That(Namespaces(r, XPathNamespaceScope.Local)).IsEquivalentTo(["=urn:d", "p=urn:p"]);

        var s = Select(navigator, "/*/*[2]");
        await Assert.That(Namespaces(s, XPathNamespaceScope.ExcludeXml)).IsEquivalentTo(["=urn:d", "p=urn:p"]);
        await Assert.That(Namespaces(s, XPathNamespaceScope.Local)).IsEmpty();
        await Assert.That(Namespaces(s, XPathNamespaceScope.All).Count).IsEqualTo(3);
    }

    [Test]
    public async Task NamespaceUndeclaration_IsNotReported_BecauseXdmHasNoNamespaceNodeForTheEmptyUri()
    {
        var e = Select(Navigator(NavigatorCorpus.Mixed), "/*/*[1]");
        await Assert.That(Namespaces(e, XPathNamespaceScope.ExcludeXml)).IsEquivalentTo(["p=urn:p"]);
    }

    [Test]
    public async Task NamespaceNodes_HaveThePrefixAsLocalNameAndTheUriAsValue_AndReturnToTheElementTheyCameFrom()
    {
        var navigator = Navigator(NavigatorCorpus.Compact);
        // The namespace row is declared on a, but reached from the descendant i: the parent is i, not a.
        var cursor = Select(navigator, "//i");
        await Assert.That(cursor.MoveToFirstNamespace(XPathNamespaceScope.ExcludeXml)).IsTrue();
        await Assert.That(cursor.NodeType).IsEqualTo(XPathNodeType.Namespace);
        await Assert.That(cursor.LocalName).IsEqualTo("p");
        await Assert.That(cursor.Name).IsEqualTo("p");
        await Assert.That(cursor.Value).IsEqualTo("urn:p");
        await Assert.That(cursor.NamespaceURI).IsEmpty();
        await Assert.That(cursor.Prefix).IsEmpty();
        await Assert.That(cursor.MoveToNext()).IsFalse();
        await Assert.That(cursor.MoveToFirstChild()).IsFalse();
        await Assert.That(cursor.MoveToFirstAttribute()).IsFalse();
        await Assert.That(cursor.MoveToParent()).IsTrue();
        await Assert.That(cursor.LocalName).IsEqualTo("i");

        // The same row seen from two elements is two different positions.
        var fromI = Select(navigator, "//i");
        fromI.MoveToFirstNamespace(XPathNamespaceScope.ExcludeXml);
        var fromA = Select(navigator, "/a");
        fromA.MoveToFirstNamespace(XPathNamespaceScope.ExcludeXml);
        await Assert.That(fromI.IsSamePosition(fromA)).IsFalse();
        await Assert.That(fromI.IsSamePosition(fromI.Clone())).IsTrue();
    }

    [Test]
    public async Task XmlNamespaceNode_IsSynthesizedOnlyForAll_AndHasNoAxes()
    {
        var a = Select(Navigator(NavigatorCorpus.Compact), "/a");
        var cursor = a.Clone();
        await Assert.That(cursor.MoveToFirstNamespace(XPathNamespaceScope.All)).IsTrue();
        await Assert.That(cursor.MoveToNextNamespace(XPathNamespaceScope.All)).IsTrue();
        await Assert.That(cursor.LocalName).IsEqualTo("xml");
        await Assert.That(cursor.Value).IsEqualTo("http://www.w3.org/XML/1998/namespace");
        await Assert.That(cursor.NodeType).IsEqualTo(XPathNodeType.Namespace);
        await Assert.That(cursor.MoveToNextNamespace(XPathNamespaceScope.All)).IsFalse();
        await Assert.That(cursor.LocalName).IsEqualTo("xml");
        await Assert.That(cursor.MoveToNext()).IsFalse();
        await Assert.That(cursor.MoveToParent()).IsTrue();
        await Assert.That(cursor.IsSamePosition(a)).IsTrue();
        await Assert.That(a.GetNamespace("xml")).IsEqualTo("http://www.w3.org/XML/1998/namespace");
        await Assert.That(a.GetNamespace("p")).IsEqualTo("urn:p");
        await Assert.That(a.GetNamespace("none")).IsEmpty();
        await Assert.That(a.LookupNamespace("p")).IsEqualTo("urn:p");
        await Assert.That(a.LookupPrefix("urn:p")).IsEqualTo("p");
    }

    [Test]
    public async Task BaseUri_IsTheBaseUriOfTheDocumentNode_ForEveryPosition_AsTheBclNavigatorsReportIt()
    {
        const string xml = "<r xml:base=\"http://ex/b/\"><c xml:base=\"d/\"><e/></c><f/></r>";
        var tree = Tree(xml);
        var navigator = tree.CreateNavigator();
        await Assert.That(navigator.BaseURI).IsEqualTo(NavigatorCorpus.DocumentUri);
        await Assert.That(Select(navigator, "/r").BaseURI).IsEqualTo(NavigatorCorpus.DocumentUri);
        await Assert.That(Select(navigator, "//e").BaseURI).IsEqualTo(NavigatorCorpus.DocumentUri);
        await Assert
            .That(Select(navigator, "/r/@*[local-name()='base']").BaseURI)
            .IsEqualTo(NavigatorCorpus.DocumentUri);
        var ns = Select(navigator, "//e");
        ns.MoveToFirstNamespace(XPathNamespaceScope.All);
        await Assert.That(ns.BaseURI).IsEqualTo(NavigatorCorpus.DocumentUri);
        await Assert.That(Navigator("<r/>", documentUri: null).BaseURI).IsEqualTo(string.Empty);

        // The data model base URI, which honors xml:base, stays reachable through the node.
        var e = (XPathTreeNavigator)Select(navigator, "//e");
        await Assert.That(e.Node.Node.BaseUri?.OriginalString).IsEqualTo("http://ex/b/d/");
    }

    [Test]
    public async Task NameTable_IsSharedByCloneAndByEveryNavigatorOfTheTree_AndNamesAreAtomized()
    {
        var tree = Tree(NavigatorCorpus.Compact);
        var first = tree.CreateNavigator();
        var second = tree.CreateNavigator();
        var clone = first.Clone();

        await Assert.That(first.NameTable).IsSameReferenceAs(clone.NameTable);
        await Assert.That(first.NameTable).IsSameReferenceAs(second.NameTable);
        await Assert.That(first.NameTable).IsNotSameReferenceAs(Navigator(NavigatorCorpus.Compact).NameTable);

        var a = Select(first, "/a");
        await Assert.That(a.LocalName).IsSameReferenceAs(first.NameTable.Get("a"));
        var aOfTheClone = Select(clone, "/a");
        await Assert.That(aOfTheClone.LocalName).IsSameReferenceAs(a.LocalName);
        var e = Select(first, "//*[local-name()='e']");
        await Assert.That(e.Name).IsSameReferenceAs(first.NameTable.Add("p:e"));
        await Assert.That(e.NamespaceURI).IsSameReferenceAs(first.NameTable.Get("urn:p"));
        await Assert.That(e.Prefix).IsSameReferenceAs(first.NameTable.Get("p"));
    }

    [Test]
    public async Task MoveToId_UsesTheIdDeclarationsOfTheDocumentType_AndFindsNothingWithout()
    {
        var withDtd = NavigatorCorpusDtd.Load(
            "<!DOCTYPE r [<!ELEMENT r ANY><!ATTLIST item id ID #IMPLIED>]><r><item id=\"a\"/><item id=\"b\"><x/></item></r>"
        );
        var cursor = withDtd.CreateNavigator();
        await Assert.That(cursor.MoveToId("b")).IsTrue();
        await Assert.That(cursor.LocalName).IsEqualTo("item");
        await Assert.That(cursor.GetAttribute("id", string.Empty)).IsEqualTo("b");
        await Assert.That(cursor.MoveToId("zzz")).IsFalse();
        await Assert.That(cursor.GetAttribute("id", string.Empty)).IsEqualTo("b");

        await Assert.That(Navigator("<r><item id=\"a\"/></r>").MoveToId("a")).IsFalse();
    }

    [Test]
    public async Task Select_RunsTheBclEngine_OverTheNavigator()
    {
        var navigator = Navigator(NavigatorCorpus.Compact);
        await Assert.That(navigator.Evaluate("count(//b)")).IsEqualTo(2d);
        await Assert.That(navigator.Evaluate("string(/a/b[2]/i)")).IsEqualTo("x");
        await Assert.That(navigator.Evaluate("count(/a/b[1]/following-sibling::node())")).IsEqualTo(4d);
        await Assert
            .That(navigator.Evaluate("count(//namespace::*)"))
            .IsEqualTo(navigatorCount("count(//namespace::*)"));
        await Assert.That(navigator.Select("//b").Count).IsEqualTo(2);
        await Assert.That(navigator.Matches("//i")).IsFalse();
        await Assert.That(Select(navigator, "//i").Matches("i")).IsTrue();

        var descendants = navigator.SelectDescendants(XPathNodeType.Element, matchSelf: false);
        var names = new List<string>();
        while (descendants.MoveNext())
        {
            names.Add(descendants.Current!.Name);
        }

        await Assert.That(names).IsEquivalentTo(["a", "b", "b", "i", "p:e"]);

        // A version-specific feature fails in the BCL engine: the BCL engine runs, never a silent downgrade.
        Func<object> evaluate = () => navigator.Evaluate("for $x in /a return $x");
        await Assert.That(evaluate).Throws<XPathException>();

        static double navigatorCount(string expression) =>
            (double)NavigatorCorpus.FromXDocument(NavigatorCorpus.Compact).Evaluate(expression);
    }

    [Test]
    public async Task MoveToFollowing_AndSelectChildren_FollowDocumentOrder()
    {
        var navigator = Navigator(NavigatorCorpus.Compact);
        var cursor = navigator.Clone();
        await Assert.That(cursor.MoveToFollowing(XPathNodeType.Element)).IsTrue();
        await Assert.That(cursor.LocalName).IsEqualTo("a");
        await Assert.That(cursor.MoveToFollowing("i", string.Empty)).IsTrue();
        await Assert.That(cursor.LocalName).IsEqualTo("i");
        await Assert.That(cursor.MoveToFollowing("p:none", string.Empty)).IsFalse();
        await Assert.That(Select(navigator, "/a").SelectChildren(XPathNodeType.Element).Count).IsEqualTo(3);
    }

    [Test]
    public async Task Navigator_IsReadOnly()
    {
        var navigator = Navigator(NavigatorCorpus.Compact);
        await Assert.That(navigator.CanEdit).IsFalse();
        await Assert.That(navigator.SchemaInfo).IsNull();
        Action setValue = () => navigator.SetValue("x");
        Action deleteSelf = () => Select(navigator, "/a").DeleteSelf();
        Action appendChild = () => navigator.AppendChild("<x/>");
        await Assert.That(setValue).Throws<NotSupportedException>();
        await Assert.That(deleteSelf).Throws<NotSupportedException>();
        await Assert.That(appendChild).Throws<NotSupportedException>();
    }

    [Test]
    public async Task OuterXml_And_InnerXml_EqualTheSerializationOfTheBclNavigators()
    {
        const string xml = "<a xmlns:p=\"urn:p\" id=\"1\"><b>t</b><!--c--><p:e k=\"v\">x</p:e></a>";
        var ours = Select(Navigator(xml), "/a");
        var reference = Select(NavigatorCorpus.FromXDocument(xml), "/a");
        await Assert.That(ours.InnerXml).IsEqualTo(reference.InnerXml);
        await Assert.That(ours.OuterXml).IsEqualTo(reference.OuterXml);
        await Assert.That(ours.OuterXml).Contains("<b>t</b>");
    }

    [Test]
    public async Task CreateNavigator_OfANode_StartsAtThatNode_AndTryGetUnwrapsOnlyOurs()
    {
        var tree = Tree(NavigatorCorpus.Compact);
        var element = new XPathNode(tree.Document.FirstChild);
        var navigator = element.CreateNavigator();

        await Assert.That(navigator.LocalName).IsEqualTo("a");
        await Assert.That(navigator.MoveToParent()).IsTrue();
        await Assert.That(navigator.NodeType).IsEqualTo(XPathNodeType.Root);
        navigator.MoveToFirstChild();

        await Assert.That(XPathTreeNavigator.TryGet(navigator, out var node)).IsTrue();
        await Assert.That(node).IsEqualTo(element);
        await Assert
            .That(XPathTreeNavigator.TryGet(NavigatorCorpus.FromXDocument(NavigatorCorpus.Compact), out _))
            .IsFalse();

        var typed = (XPathTreeNavigator)navigator;
        await Assert.That(typed.Node).IsEqualTo(element);
        await Assert.That(typed.TypeAnnotation).IsEqualTo(XdmTypeId.Untyped);
    }

    [Test]
    public async Task TheSynthesizedXmlNamespaceNode_HasNoXdmNode()
    {
        var navigator = (XPathTreeNavigator)Select(Navigator(NavigatorCorpus.Compact), "/a");
        navigator.MoveToFirstNamespace(XPathNamespaceScope.All);
        navigator.MoveToNextNamespace(XPathNamespaceScope.All);
        await Assert.That(XPathTreeNavigator.TryGet(navigator, out _)).IsFalse();
        Func<XPathNode> read = () => navigator.Node;
        await Assert.That(read).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task CreateNavigator_RejectsADefaultNodeAndNodesOutsideTheDataModel()
    {
        Func<XPathNavigator> noNode = () => default(XPathNode).CreateNavigator();
        await Assert.That(noNode).Throws<ArgumentNullException>();
        Func<XPathNavigator> noTree = () => ((XmlTree)null!).CreateNavigator();
        await Assert.That(noTree).Throws<ArgumentNullException>();

        var tree = NavigatorCorpusDtd.LoadPreserving("<!DOCTYPE a [<!ENTITY e \"x\">]><a>&e;</a>");
        Func<XPathNavigator> doctype = () => new XPathNode(tree.Document.FirstInterchangeChild).CreateNavigator();
        await Assert.That(doctype).Throws<ArgumentException>();
    }

    [Test]
    [Arguments(
        "<xsl:template match=\"/\"><xsl:apply-templates select=\"//b\"/></xsl:template><xsl:template match=\"b\">[<xsl:value-of select=\".\"/>@<xsl:value-of select=\"position()\"/>]</xsl:template>"
    )]
    [Arguments(
        "<xsl:template match=\"/\"><out><xsl:copy-of select=\"/a/b[2]\"/><xsl:for-each select=\"/a/@*\"><xsl:sort select=\"name()\"/><xsl:value-of select=\"concat(name(), '=', ., ';')\"/></xsl:for-each></out></xsl:template>"
    )]
    [Arguments(
        "<xsl:template match=\"/\"><xsl:for-each select=\"/a/namespace::*\"><xsl:sort select=\"name()\"/><xsl:value-of select=\"concat(name(), '=', ., ';')\"/></xsl:for-each></xsl:template>"
    )]
    [Arguments(
        "<xsl:template match=\"/\"><xsl:value-of select=\"count(//node()) + count(//@*)\"/>|<xsl:value-of select=\"string(/a/b[1]/following-sibling::*[1])\"/>|<xsl:value-of select=\"generate-id(/a) = generate-id(//b[1]/..)\"/></xsl:template>"
    )]
    [Arguments(
        "<xsl:template match=\"@*|node()\"><xsl:copy><xsl:apply-templates select=\"@*|node()\"/></xsl:copy></xsl:template>"
    )]
    public async Task Xslt_OverTheNavigator_EqualsTheTransformOfAnXPathDocument(string templates)
    {
        var stylesheet =
            "<xsl:stylesheet version=\"1.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"><xsl:output method=\"xml\" omit-xml-declaration=\"yes\"/>"
            + templates
            + "</xsl:stylesheet>";
        var transform = new XslCompiledTransform();
        using (var reader = XmlReader.Create(new StringReader(stylesheet)))
        {
            transform.Load(reader);
        }

        string Run(XPathNavigator input)
        {
            using var writer = new StringWriter();
            transform.Transform(input, null, writer);
            return writer.ToString();
        }

        var expected = Run(NavigatorCorpus.FromXPathDocument(NavigatorCorpus.Compact));
        await Assert.That(expected).IsNotEmpty();
        await Assert.That(Run(Navigator(NavigatorCorpus.Compact))).IsEqualTo(expected);
    }

    [Test]
    public async Task NamespaceOrder_IsTheOrderOfTheTree_AlsoWhenAChildAddsADeclaration()
    {
        var navigator = Navigator(
            "<r xmlns:a=\"urn:a\" xmlns:b=\"urn:b\"><c xmlns:z=\"urn:z\" xmlns:b=\"urn:b2\"><d xmlns:m=\"urn:m\"/></c></r>"
        );

        string Order(string path, XPathNamespaceScope scope) =>
            string.Join(",", Namespaces(Select(navigator, path), scope));

        await Assert
            .That(Order("/r", XPathNamespaceScope.All))
            .IsEqualTo("a=urn:a,b=urn:b,xml=http://www.w3.org/XML/1998/namespace");
        await Assert
            .That(Order("/r/c", XPathNamespaceScope.All))
            .IsEqualTo("a=urn:a,z=urn:z,b=urn:b2,xml=http://www.w3.org/XML/1998/namespace");
        await Assert.That(Order("/r/c", XPathNamespaceScope.Local)).IsEqualTo("z=urn:z,b=urn:b2");
        await Assert
            .That(Order("//d", XPathNamespaceScope.All))
            .IsEqualTo("a=urn:a,z=urn:z,b=urn:b2,m=urn:m,xml=http://www.w3.org/XML/1998/namespace");
        await Assert.That(Order("//d", XPathNamespaceScope.Local)).IsEqualTo("m=urn:m");
        await Assert.That(Order("//d", XPathNamespaceScope.ExcludeXml)).IsEqualTo("a=urn:a,z=urn:z,b=urn:b2,m=urn:m");
    }

    [Test]
    public async Task NameTable_IsSafeForConcurrentTransformsOverOneTree_AndTakesTheNamesOfTheConsumer()
    {
        const string stylesheet =
            "<xsl:stylesheet version=\"1.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"><xsl:output method=\"xml\" omit-xml-declaration=\"yes\"/>"
            + "<xsl:template match=\"/\"><out><xsl:for-each select=\"//*\"><xsl:element name=\"{local-name()}-copy\"><xsl:copy-of select=\"@*\"/></xsl:element></xsl:for-each></out></xsl:template></xsl:stylesheet>";
        var transform = new XslCompiledTransform();
        using (var reader = XmlReader.Create(new StringReader(stylesheet)))
        {
            transform.Load(reader);
        }

        var tree = Tree(NavigatorCorpus.Compact);
        string Run()
        {
            using var writer = new StringWriter();
            transform.Transform(tree.CreateNavigator(), null, writer);
            return writer.ToString();
        }

        var expected = Run();
        var results = new string[16];
        System.Threading.Tasks.Parallel.For(0, results.Length, i => results[i] = Run());
        foreach (var result in results)
        {
            await Assert.That(result).IsEqualTo(expected);
        }

        var table = tree.CreateNavigator().NameTable;
        var added = table.Add("only-the-consumer-knows");
        await Assert.That(tree.CreateNavigator().NameTable.Get("only-the-consumer-knows")).IsSameReferenceAs(added);
        System.Threading.Tasks.Parallel.For(0, 64, i =>
            table.Add("n" + (i % 8).ToString(System.Globalization.CultureInfo.InvariantCulture))
        );
        await Assert.That(table.Get("n3")).IsNotNull();
    }

    private static readonly Func<XPathNavigator, bool>[] Moves =
    [
        n => n.MoveToFirstChild(),
        n => n.MoveToNext(),
        n => n.MoveToPrevious(),
        n => n.MoveToFirst(),
        n => n.MoveToParent(),
        n => n.MoveToFirstAttribute(),
        n => n.MoveToNextAttribute(),
        n => n.MoveToFirstNamespace(XPathNamespaceScope.ExcludeXml),
        n => n.MoveToFirstNamespace(XPathNamespaceScope.Local),
        n => n.MoveToNextNamespace(XPathNamespaceScope.ExcludeXml),
        n => n.MoveToFollowing(XPathNodeType.Element),
        n => n.MoveToFollowing(XPathNodeType.Text),
        n => n.MoveToFollowing("b", string.Empty),
        n => n.MoveToNext(XPathNodeType.Element),
        n => n.MoveToNext("b", string.Empty),
        n => n.MoveToChild(XPathNodeType.Text),
        n => n.MoveToChild("b", string.Empty),
        n => n.MoveToAttribute("id", string.Empty),
        n => n.MoveToNamespace("p"),
        n => n.MoveToNextNamespace(),
        n =>
        {
            n.MoveToRoot();
            return true;
        },
    ];

    private static string Describe(XPathNavigator n) =>
        n.NodeType + "|" + n.Name + "|" + n.LocalName + "|" + n.Prefix + "|" + n.NamespaceURI + "|" + n.Value;

    private static void Positions(XPathNavigator start, List<XPathNavigator> into)
    {
        into.Add(start.Clone());
        var attribute = start.Clone();
        if (attribute.MoveToFirstAttribute())
        {
            do
            {
                into.Add(attribute.Clone());
            } while (attribute.MoveToNextAttribute());
        }

        var child = start.Clone();
        if (child.MoveToFirstChild())
        {
            do
            {
                Positions(child, into);
            } while (child.MoveToNext());
        }
    }

    [Test]
    [Arguments(NavigatorCorpus.Compact)]
    [Arguments(NavigatorCorpus.Mixed)]
    public async Task EveryMove_AtEveryNode_LandsWhereTheXDocumentNavigatorLands(string xml)
    {
        // The lockstep contract test: both navigators start at the same position, make the same move, and must agree on the result,
        // the landing position, and the answers of the structural queries. Namespace nodes are compared apart (order is the tree's).
        var ours = new List<XPathNavigator>();
        var reference = new List<XPathNavigator>();
        Positions(Navigator(xml), ours);
        Positions(NavigatorCorpus.FromXDocument(xml), reference);
        await Assert.That(ours.Count).IsEqualTo(reference.Count);

        for (var i = 0; i < ours.Count; i++)
        {
            var o = ours[i];
            var r = reference[i];
            var label = i + ":" + Describe(r);
            await Assert.That(Describe(o)).IsEqualTo(Describe(r)).Because(label);
            await Assert.That(o.HasChildren).IsEqualTo(r.HasChildren).Because(label);
            await Assert.That(o.HasAttributes).IsEqualTo(r.HasAttributes).Because(label);
            await Assert.That(o.IsDescendant(o)).IsEqualTo(r.IsDescendant(r)).Because(label);
            await Assert.That(o.ComparePosition(ours[0])).IsEqualTo(r.ComparePosition(reference[0])).Because(label);
            await Assert.That(o.XmlLang).IsEqualTo(r.XmlLang).Because(label);
            await Assert.That(o.LookupNamespace("p")).IsEqualTo(r.LookupNamespace("p")).Because(label);
            await Assert.That(o.LookupPrefix("urn:p")).IsEqualTo(r.LookupPrefix("urn:p")).Because(label);
            for (var j = 0; j < ours.Count; j++)
            {
                await Assert
                    .That(o.ComparePosition(ours[j]))
                    .IsEqualTo(r.ComparePosition(reference[j]))
                    .Because(label + "/" + j);
                await Assert
                    .That(o.IsSamePosition(ours[j]))
                    .IsEqualTo(r.IsSamePosition(reference[j]))
                    .Because(label + "/" + j);
                await Assert
                    .That(ours[0].IsDescendant(ours[j]))
                    .IsEqualTo(reference[0].IsDescendant(reference[j]))
                    .Because(label + "/" + j);
            }

            for (var m = 0; m < Moves.Length; m++)
            {
                if (xml == NavigatorCorpus.Mixed && m is 7 or 8 or 9 or 18 or 19)
                {
                    // The undeclaration of the default namespace is a namespace node of the BCL navigators and none of ours.
                    continue;
                }

                var oc = o.Clone();
                var rc = r.Clone();
                var moved = Moves[m](oc);
                var movedReference = Moves[m](rc);
                await Assert.That(moved).IsEqualTo(movedReference).Because(label + " move " + m);
                if (moved && oc.NodeType != XPathNodeType.Namespace)
                {
                    await Assert.That(Describe(oc)).IsEqualTo(Describe(rc)).Because(label + " move " + m);
                }
            }

            if (o.NodeType is XPathNodeType.Element or XPathNodeType.Root)
            {
                var od = o.SelectDescendants(XPathNodeType.All, matchSelf: true);
                var rd = r.SelectDescendants(XPathNodeType.All, matchSelf: true);
                await Assert.That(od.Count).IsEqualTo(rd.Count).Because(label);
                await Assert
                    .That(o.SelectChildren(XPathNodeType.Element).Count)
                    .IsEqualTo(r.SelectChildren(XPathNodeType.Element).Count)
                    .Because(label);
                await Assert
                    .That(o.Select("descendant-or-self::node()").Count)
                    .IsEqualTo(r.Select("descendant-or-self::node()").Count)
                    .Because(label);
            }
        }
    }

    [Test]
    [Arguments(
        "<xsl:template match=\"/\"><xsl:value-of select=\"count(//text())\"/>|<xsl:value-of select=\"string-length(/r)\"/>|<xsl:value-of select=\"normalize-space(/r)\"/>|<xsl:value-of select=\"count(//text()[normalize-space()=''])\"/></xsl:template>"
    )]
    [Arguments(
        "<xsl:template match=\"@*|node()\"><xsl:copy><xsl:apply-templates select=\"@*|node()\"/></xsl:copy></xsl:template>"
    )]
    [Arguments(
        "<xsl:template match=\"/\"><xsl:for-each select=\"//text()\">[<xsl:value-of select=\"position()\"/>:<xsl:value-of select=\"string-length(.)\"/>]</xsl:for-each></xsl:template>"
    )]
    [Arguments(
        "<xsl:template match=\"/\"><xsl:copy-of select=\"/r/*[2]\"/><xsl:copy-of select=\"/r/text()[1]\"/></xsl:template>"
    )]
    public async Task Xslt_OverWhitespace_EqualsTheTransformOfAnXPathDocument_SoTextStands(string templates)
    {
        const string xml = "<r>\n  <a>x</a>\n  <b xml:space=\"preserve\">  </b>\n  <c> </c><!--k-->\n</r>";
        var stylesheet =
            "<xsl:stylesheet version=\"1.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"><xsl:output method=\"xml\" omit-xml-declaration=\"yes\"/>"
            + templates
            + "</xsl:stylesheet>";
        var transform = new XslCompiledTransform();
        using (var reader = XmlReader.Create(new StringReader(stylesheet)))
        {
            transform.Load(reader);
        }

        string Run(XPathNavigator input)
        {
            using var writer = new StringWriter();
            transform.Transform(input, null, writer);
            return writer.ToString();
        }

        var expected = Run(NavigatorCorpus.FromXPathDocument(xml));
        await Assert.That(expected).IsNotEmpty();
        await Assert.That(Run(Navigator(xml))).IsEqualTo(expected);
    }
}
