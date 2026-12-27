namespace NetEvolve.Schemas.Xml.Tests.Unit.Model;

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;

/// <summary>
/// Pins what the first-child and first-attribute links of a tree report for the shapes that the builder accepts and that
/// <see cref="XmlTreeBuilderLayoutTests"/> does not cover: an attribute after other content of its element, trees that never
/// flush a start tag before an attribute, undeclared and redundant namespaces, and entity references next to attributes. The
/// links are derived data, so a change of how a tree stores or derives them must leave every line as it is.
/// </summary>
public class XmlTreeBuilderLinkColumnsTests
{
    private static string[] Dump(XmlDocumentTree tree)
    {
        var lines = new string[tree.Count];
        for (var i = 0; i < lines.Length; i++)
        {
            var sb = new StringBuilder();
            _ = sb.Append(i)
                .Append(' ')
                .Append(tree.GetKind(i))
                .Append(" parent=")
                .Append(tree.GetInterchangeParent(i))
                .Append(" end=")
                .Append(tree.GetEnd(i))
                .Append(" child=")
                .Append(tree.GetFirstInterchangeChild(i))
                .Append(" visibleChild=")
                .Append(tree.GetFirstChild(i))
                .Append(" attribute=")
                .Append(tree.GetFirstAttribute(i))
                .Append(" nextAttribute=")
                .Append(tree.GetNextAttribute(i))
                .Append(" namespace=")
                .Append(tree.GetFirstNamespace(i))
                .Append(tree.IsNamespaceOwner(i) ? " owner" : string.Empty);
            lines[i] = sb.ToString();
        }

        return lines;
    }

    private static XmlName N(XmlTreeBuilder b, string local, string prefix = "", string uri = "") =>
        b.Names.Intern(prefix, local, uri);

    private static void Open(XmlTreeBuilder b, string local)
    {
        b.StartElement(N(b, local), default);
        b.EndAttributes();
    }

    private static void Close(XmlTreeBuilder b, string local) => b.EndElement(N(b, local));

    private static XmlDocumentTree Document(Action<XmlTreeBuilder> content, bool preserveDtdNodes = false)
    {
        using var b = new XmlTreeBuilder { PreserveDtdNodes = preserveDtdNodes };
        b.StartDocument(new XmlDeclaration("1.0", null, null));
        content(b);
        b.EndDocument();
        return b.Complete();
    }

    [Test]
    public async Task Document_WithAnAttributeAfterTextOfItsElement_PinsTheLinks()
    {
        var tree = Document(b =>
        {
            Open(b, "r");
            b.Text("t", XmlTextKind.Text);
            b.Attribute(N(b, "late"), "v");
            Open(b, "c");
            Close(b, "c");
            Close(b, "r");
        });

        await Assert.That(Dump(tree)).IsEquivalentTo(Expected.LateAfterText);
    }

    [Test]
    public async Task Document_WithAnAttributeAfterAChildOfItsElement_PinsTheLinks()
    {
        var tree = Document(b =>
        {
            b.StartElement(N(b, "r"), default);
            b.Attribute(N(b, "first"), "1");
            b.EndAttributes();
            Open(b, "c");
            Close(b, "c");
            b.Attribute(N(b, "late"), "2");
            b.Attribute(N(b, "later"), "3");
            Close(b, "r");
        });

        await Assert.That(Dump(tree)).IsEquivalentTo(Expected.LateAfterChild);
    }

    [Test]
    public async Task Document_WithAnAttributeAfterContentOfAnElementWithoutOtherAttributes_PinsTheLinks()
    {
        var tree = Document(b =>
        {
            b.StartElement(N(b, "r"), default);
            b.NamespaceDeclaration(b.Names.Intern("p"), b.Names.Intern("urn:p"));
            b.EndAttributes();
            b.Comment("c");
            b.Attribute(N(b, "late"), "v");
            Close(b, "r");
        });

        await Assert.That(Dump(tree)).IsEquivalentTo(Expected.LateAfterComment);
    }

    [Test]
    public async Task Document_WithElementsThatOnlyHoldAttributesOrNamespaces_PinsTheLinks()
    {
        var tree = Document(b =>
        {
            b.StartElement(N(b, "r"), default);
            b.NamespaceDeclaration(b.Names.Intern("p"), b.Names.Intern("urn:p"));
            b.Attribute(N(b, "a"), "1");
            b.Attribute(N(b, "b"), "2");
            b.EndAttributes();
            b.StartElement(N(b, "only-attributes"), default);
            b.Attribute(N(b, "x"), "1");
            b.EndAttributes();
            b.EndElement(N(b, "only-attributes"));
            b.StartElement(N(b, "only-namespace"), default);
            b.NamespaceDeclaration(b.Names.Intern("q"), b.Names.Intern("urn:q"));
            b.EndAttributes();
            b.EndElement(N(b, "only-namespace"));
            b.StartElement(N(b, "empty"), default);
            b.EndAttributes();
            b.EndElement(N(b, "empty"));
            Close(b, "r");
        });

        await Assert.That(Dump(tree)).IsEquivalentTo(Expected.OnlyHolders);
    }

    [Test]
    public async Task Document_WithRedundantAndUndeclaredNamespaces_PinsTheLinks()
    {
        var tree = Document(b =>
        {
            b.StartElement(N(b, "r"), default);
            b.NamespaceDeclaration(b.Names.Intern("p"), b.Names.Intern("urn:p"));
            b.NamespaceDeclaration(b.Names.Intern("q"), b.Names.Intern("urn:q"));
            b.EndAttributes();

            b.StartElement(N(b, "redundant"), default);
            b.NamespaceDeclaration(b.Names.Intern("p"), b.Names.Intern("urn:p"));
            b.Attribute(N(b, "a"), "1");
            b.EndAttributes();
            Open(b, "inner");
            Close(b, "inner");
            b.EndElement(N(b, "redundant"));

            b.StartElement(N(b, "undeclares"), default);
            b.NamespaceDeclaration(b.Names.Intern("q"), default);
            b.Attribute(N(b, "b"), "2");
            b.EndAttributes();
            Open(b, "inner");
            Close(b, "inner");
            b.EndElement(N(b, "undeclares"));

            b.StartElement(N(b, "rebinds"), default);
            b.NamespaceDeclaration(b.Names.Intern("p"), b.Names.Intern("urn:other"));
            b.EndAttributes();
            Open(b, "inner");
            Close(b, "inner");
            b.EndElement(N(b, "rebinds"));
            Close(b, "r");
        });

        await Assert.That(Dump(tree)).IsEquivalentTo(Expected.RedundantAndUndeclared);
    }

    [Test]
    public async Task Document_WithInheritNamespacesOff_PinsTheLinks()
    {
        var tree = Document(b =>
        {
            b.StartElement(N(b, "r"), default);
            b.NamespaceDeclaration(b.Names.Intern("p"), b.Names.Intern("urn:p"));
            b.EndAttributes();
            b.StartElement(N(b, "isolated"), default, inheritNamespaces: false);
            b.NamespaceDeclaration(b.Names.Intern("q"), b.Names.Intern("urn:q"));
            b.Attribute(N(b, "a"), "1");
            b.EndAttributes();
            Open(b, "inner");
            Close(b, "inner");
            b.EndElement(N(b, "isolated"));
            b.StartElement(N(b, "bare"), default, inheritNamespaces: false);
            b.EndAttributes();
            b.EndElement(N(b, "bare"));
            Close(b, "r");
        });

        await Assert.That(Dump(tree)).IsEquivalentTo(Expected.InheritOff);
    }

    [Test]
    public async Task Document_WithEntityReferencesAroundAttributes_PinsTheLinks()
    {
        var tree = Document(
            b =>
            {
                b.Doctype(new XmlDoctypeInfo("r".AsSpan(), default, default, "<!ENTITY e 'x'>".AsSpan()));
                b.StartElement(N(b, "r"), default);
                b.Attribute(N(b, "a"), "1");
                b.EndAttributes();
                b.StartEntityReference(b.Names.Intern("leading"));
                Open(b, "x");
                Close(b, "x");
                b.EndEntityReference(b.Names.Intern("leading"));
                b.StartEntityReference(b.Names.Intern("empty"));
                b.EndEntityReference(b.Names.Intern("empty"));
                b.StartElement(N(b, "y"), default);
                b.Attribute(N(b, "b"), "2");
                b.EndAttributes();
                b.StartEntityReference(b.Names.Intern("inside"));
                b.Text("t", XmlTextKind.Text);
                b.EndEntityReference(b.Names.Intern("inside"));
                b.EndElement(N(b, "y"));
                Close(b, "r");
            },
            preserveDtdNodes: true
        );

        await Assert.That(Dump(tree)).IsEquivalentTo(Expected.EntityReferences);
    }

    [Test]
    public async Task Document_WithAnEntityReferenceAsFirstContent_PinsTheLinks()
    {
        var tree = Document(
            b =>
            {
                b.StartElement(N(b, "r"), default);
                b.EndAttributes();
                b.StartEntityReference(b.Names.Intern("first"));
                b.StartEntityReference(b.Names.Intern("nested"));
                b.Text("t", XmlTextKind.Text);
                b.EndEntityReference(b.Names.Intern("nested"));
                b.EndEntityReference(b.Names.Intern("first"));
                Close(b, "r");
            },
            preserveDtdNodes: true
        );

        await Assert.That(Dump(tree)).IsEquivalentTo(Expected.EntityFirst);
    }

    [Test]
    public async Task Fragment_WithSeveralTopLevelNodesAndRootAttributes_PinsTheLinks()
    {
        using var b = new XmlTreeBuilder();
        b.Comment("c");
        b.StartElement(N(b, "e"), default);
        b.Attribute(N(b, "a"), "1");
        b.EndAttributes();
        b.EndElement(N(b, "e"));
        b.Text("t", XmlTextKind.Text);
        var fragment = Dump(b.Complete());

        b.Attribute(N(b, "root"), "v");
        var attribute = Dump(b.Complete());
        b.NamespaceDeclaration(b.Names.Intern("p"), b.Names.Intern("urn:p"));
        var space = Dump(b.Complete());

        await Assert.That(fragment).IsEquivalentTo(Expected.Fragment);
        await Assert.That(attribute).IsEquivalentTo(Expected.RootAttribute);
        await Assert.That(space).IsEquivalentTo(Expected.RootNamespace);
    }

    [Test]
    public async Task Builder_ReusedAfterALateAttributeTree_PinsTheLinksOfEach()
    {
        using var b = new XmlTreeBuilder();
        var layouts = new List<string[]>();
        for (var round = 0; round < 3; round++)
        {
            Open(b, "r");
            b.Text("t", XmlTextKind.Text);
            if (round == 1)
            {
                b.Attribute(N(b, "late"), "v");
            }

            Close(b, "r");
            layouts.Add(Dump(b.Complete()));
        }

        await Assert.That(layouts[0]).IsEquivalentTo(Expected.ReuseRegular);
        await Assert.That(layouts[1]).IsEquivalentTo(Expected.ReuseLate);
        await Assert.That(layouts[2]).IsEquivalentTo(Expected.ReuseRegular);
    }

    [Test]
    public async Task Document_WithEveryNodeKind_ReportsTheSameNodesThroughTheNodeApi()
    {
        var tree = Document(b =>
        {
            b.StartElement(N(b, "r"), default);
            b.NamespaceDeclaration(b.Names.Intern("p"), b.Names.Intern("urn:p"));
            b.Attribute(N(b, "a"), "1");
            b.Attribute(N(b, "b"), "2");
            b.EndAttributes();
            b.Text("t", XmlTextKind.Text);
            Open(b, "c");
            Close(b, "c");
            Close(b, "r");
        });

        var root = tree.Document.FirstChild;
        var attributes = new List<string>();
        for (var attribute = root.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            attributes.Add(attribute.Kind + "=" + attribute.StringValue);
        }

        var children = new List<string>();
        for (var child = root.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            children.Add(child.Kind + ":" + child.StringValue);
        }

        await Assert.That(attributes).IsEquivalentTo(["Attribute=1", "Attribute=2"]);
        await Assert.That(children).IsEquivalentTo(["Text:t", "Element:"]);
    }

    private static class Expected
    {
        public static readonly string[] LateAfterText =
        [
            "0 Document parent=-1 end=5 child=1 visibleChild=1 attribute=-1 nextAttribute=-1 namespace=-1",
            "1 Element parent=0 end=5 child=2 visibleChild=2 attribute=3 nextAttribute=-1 namespace=-1 owner",
            "2 Text parent=1 end=3 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "3 Attribute parent=1 end=4 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "4 Element parent=1 end=5 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
        ];
        public static readonly string[] LateAfterChild =
        [
            "0 Document parent=-1 end=6 child=1 visibleChild=1 attribute=-1 nextAttribute=-1 namespace=-1",
            "1 Element parent=0 end=6 child=3 visibleChild=3 attribute=2 nextAttribute=-1 namespace=-1 owner",
            "2 Attribute parent=1 end=3 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "3 Element parent=1 end=4 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "4 Attribute parent=1 end=5 child=-1 visibleChild=-1 attribute=-1 nextAttribute=5 namespace=-1",
            "5 Attribute parent=1 end=6 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
        ];
        public static readonly string[] LateAfterComment =
        [
            "0 Document parent=-1 end=5 child=1 visibleChild=1 attribute=-1 nextAttribute=-1 namespace=-1",
            "1 Element parent=0 end=5 child=3 visibleChild=3 attribute=4 nextAttribute=-1 namespace=2 owner",
            "2 Namespace parent=1 end=3 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "3 Comment parent=1 end=4 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "4 Attribute parent=1 end=5 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
        ];
        public static readonly string[] OnlyHolders =
        [
            "0 Document parent=-1 end=11 child=1 visibleChild=1 attribute=-1 nextAttribute=-1 namespace=-1",
            "1 Element parent=0 end=11 child=5 visibleChild=5 attribute=3 nextAttribute=-1 namespace=2 owner",
            "2 Namespace parent=1 end=3 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "3 Attribute parent=1 end=4 child=-1 visibleChild=-1 attribute=-1 nextAttribute=4 namespace=-1",
            "4 Attribute parent=1 end=5 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "5 Element parent=1 end=7 child=-1 visibleChild=-1 attribute=6 nextAttribute=-1 namespace=2",
            "6 Attribute parent=5 end=7 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "7 Element parent=1 end=10 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=8 owner",
            "8 Namespace parent=7 end=9 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "9 Namespace parent=7 end=10 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "10 Element parent=1 end=11 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=2",
        ];
        public static readonly string[] RedundantAndUndeclared =
        [
            "0 Document parent=-1 end=15 child=1 visibleChild=1 attribute=-1 nextAttribute=-1 namespace=-1",
            "1 Element parent=0 end=15 child=4 visibleChild=4 attribute=-1 nextAttribute=-1 namespace=2 owner",
            "2 Namespace parent=1 end=3 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "3 Namespace parent=1 end=4 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "4 Element parent=1 end=7 child=6 visibleChild=6 attribute=5 nextAttribute=-1 namespace=2",
            "5 Attribute parent=4 end=6 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "6 Element parent=4 end=7 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=2",
            "7 Element parent=1 end=11 child=10 visibleChild=10 attribute=9 nextAttribute=-1 namespace=8 owner",
            "8 Namespace parent=7 end=9 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "9 Attribute parent=7 end=10 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "10 Element parent=7 end=11 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=8",
            "11 Element parent=1 end=15 child=14 visibleChild=14 attribute=-1 nextAttribute=-1 namespace=12 owner",
            "12 Namespace parent=11 end=13 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "13 Namespace parent=11 end=14 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "14 Element parent=11 end=15 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=12",
        ];
        public static readonly string[] InheritOff =
        [
            "0 Document parent=-1 end=8 child=1 visibleChild=1 attribute=-1 nextAttribute=-1 namespace=-1",
            "1 Element parent=0 end=8 child=3 visibleChild=3 attribute=-1 nextAttribute=-1 namespace=2 owner",
            "2 Namespace parent=1 end=3 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "3 Element parent=1 end=7 child=6 visibleChild=6 attribute=5 nextAttribute=-1 namespace=4 owner",
            "4 Namespace parent=3 end=5 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "5 Attribute parent=3 end=6 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "6 Element parent=3 end=7 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=4",
            "7 Element parent=1 end=8 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1 owner",
        ];
        public static readonly string[] EntityReferences =
        [
            "0 Document parent=-1 end=11 child=1 visibleChild=2 attribute=-1 nextAttribute=-1 namespace=-1",
            "1 DocumentType parent=0 end=2 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "2 Element parent=0 end=11 child=4 visibleChild=5 attribute=3 nextAttribute=-1 namespace=-1 owner",
            "3 Attribute parent=2 end=4 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "4 EntityReference parent=2 end=6 child=5 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "5 Element parent=4 end=6 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "6 EntityReference parent=2 end=7 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "7 Element parent=2 end=11 child=9 visibleChild=10 attribute=8 nextAttribute=-1 namespace=-1",
            "8 Attribute parent=7 end=9 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "9 EntityReference parent=7 end=11 child=10 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "10 Text parent=9 end=11 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
        ];
        public static readonly string[] EntityFirst =
        [
            "0 Document parent=-1 end=5 child=1 visibleChild=1 attribute=-1 nextAttribute=-1 namespace=-1",
            "1 Element parent=0 end=5 child=2 visibleChild=4 attribute=-1 nextAttribute=-1 namespace=-1 owner",
            "2 EntityReference parent=1 end=5 child=3 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "3 EntityReference parent=2 end=5 child=4 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "4 Text parent=3 end=5 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
        ];
        public static readonly string[] Fragment =
        [
            "0 Comment parent=-1 end=1 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "1 Element parent=-1 end=3 child=-1 visibleChild=-1 attribute=2 nextAttribute=-1 namespace=-1 owner",
            "2 Attribute parent=1 end=3 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "3 Text parent=-1 end=4 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
        ];
        public static readonly string[] RootAttribute =
        [
            "0 Attribute parent=-1 end=1 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
        ];
        public static readonly string[] RootNamespace =
        [
            "0 Namespace parent=-1 end=1 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
        ];
        public static readonly string[] ReuseRegular =
        [
            "0 Element parent=-1 end=2 child=1 visibleChild=1 attribute=-1 nextAttribute=-1 namespace=-1 owner",
            "1 Text parent=0 end=2 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
        ];
        public static readonly string[] ReuseLate =
        [
            "0 Element parent=-1 end=3 child=1 visibleChild=1 attribute=2 nextAttribute=-1 namespace=-1 owner",
            "1 Text parent=0 end=2 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
            "2 Attribute parent=0 end=3 child=-1 visibleChild=-1 attribute=-1 nextAttribute=-1 namespace=-1",
        ];
    }
}
