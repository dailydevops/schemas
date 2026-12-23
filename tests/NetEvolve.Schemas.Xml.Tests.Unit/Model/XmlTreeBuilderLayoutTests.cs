namespace NetEvolve.Schemas.Xml.Tests.Unit.Model;

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;

/// <summary>
/// Pins the row layout of the trees that <see cref="XmlTreeBuilder"/> and the loaders produce: for every row its kind, parent,
/// subtree end, first child, first attribute, and namespace ownership. The links are derived data, so a change of how the builder
/// derives them must leave every line of these dumps as it is.
/// </summary>
public class XmlTreeBuilderLayoutTests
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
                .Append(" attribute=")
                .Append(tree.GetFirstAttribute(i))
                .Append(tree.IsNamespaceOwner(i) ? " owner" : string.Empty);
            lines[i] = sb.ToString();
        }

        return lines;
    }

    private static XmlName N(XmlTreeBuilder b, string local, string prefix = "", string uri = "") =>
        b.Names.Intern(prefix, local, uri);

    private static void Open(XmlTreeBuilder b, string local, string prefix = "", string uri = "")
    {
        b.StartElement(N(b, local, prefix, uri), default);
        b.EndAttributes();
    }

    private static void Close(XmlTreeBuilder b, string local, string prefix = "", string uri = "") =>
        b.EndElement(N(b, local, prefix, uri));

    private static XmlDocumentTree Document(Action<XmlTreeBuilder> content, bool preserveDtdNodes = false)
    {
        using var b = new XmlTreeBuilder { PreserveDtdNodes = preserveDtdNodes };
        b.StartDocument(new XmlDeclaration("1.0", null, null));
        content(b);
        b.EndDocument();
        return b.Complete();
    }

    [Test]
    public async Task Document_WithNamespacesAttributesAndMixedContent_PinsTheLayout()
    {
        var tree = Document(b =>
        {
            b.StartElement(N(b, "a", "", "urn:d"), default);
            b.NamespaceDeclaration(default, b.Names.Intern("urn:d"));
            b.NamespaceDeclaration(b.Names.Intern("p"), b.Names.Intern("urn:p"));
            b.Attribute(N(b, "id"), "1");
            b.Attribute(N(b, "lang", "p", "urn:p"), "en");
            b.EndAttributes();
            b.Text("t0", XmlTextKind.Text);
            Open(b, "b", "", "urn:d");
            b.Text("t1", XmlTextKind.Text);
            Close(b, "b", "", "urn:d");
            b.Comment("c");
            b.ProcessingInstruction(b.Names.Intern("pi"), "d");
            b.StartElement(N(b, "e", "", "urn:d"), default);
            b.Attribute(N(b, "x"), "y");
            b.EndAttributes();
            b.EndElement(N(b, "e", "", "urn:d"));
            b.StartElement(N(b, "f", "", "urn:d"), default);
            b.NamespaceDeclaration(b.Names.Intern("q"), b.Names.Intern("urn:q"));
            b.EndAttributes();
            Open(b, "g", "", "urn:d");
            Close(b, "g", "", "urn:d");
            b.EndElement(N(b, "f", "", "urn:d"));
            b.Text("tail", XmlTextKind.Text);
            b.EndElement(N(b, "a", "", "urn:d"));
        });

        await Assert.That(Dump(tree)).IsEquivalentTo(Expected.Mixed);
    }

    [Test]
    public async Task Document_WithATextNodeSplitByAnEventAndEmptyText_PinsTheLayout()
    {
        var tree = Document(b =>
        {
            Open(b, "r");
            b.Text("a", XmlTextKind.Text);
            b.Text(string.Empty, XmlTextKind.Text);
            b.Text("b", XmlTextKind.Reference);
            b.Comment("c");
            b.Text("d", XmlTextKind.Text);
            Close(b, "r");
        });

        await Assert.That(Dump(tree)).IsEquivalentTo(Expected.Text);
    }

    [Test]
    public async Task Fragment_WithTopLevelNodes_PinsTheLayout()
    {
        using var b = new XmlTreeBuilder();
        Open(b, "r");
        b.Attribute(N(b, "late"), "v");
        b.Text("x", XmlTextKind.Text);
        Close(b, "r");
        b.Comment("after");

        await Assert.That(Dump(b.Complete())).IsEquivalentTo(Expected.Fragment);
    }

    [Test]
    public async Task Fragment_WithOneAttributeOrOneNamespace_PinsTheLayout()
    {
        using var b = new XmlTreeBuilder();
        b.Attribute(N(b, "a"), "v");
        var attribute = Dump(b.Complete());
        b.NamespaceDeclaration(b.Names.Intern("p"), b.Names.Intern("urn:p"));
        var space = Dump(b.Complete());

        await Assert.That(attribute).IsEquivalentTo(Expected.Attribute);
        await Assert.That(space).IsEquivalentTo(Expected.Space);
    }

    [Test]
    public async Task Document_LeftOpenAtComplete_PinsTheLayout()
    {
        using var b = new XmlTreeBuilder();
        b.StartDocument(new XmlDeclaration("1.0", null, null));
        Open(b, "r");
        Open(b, "c");
        Close(b, "c");
        Close(b, "r");

        await Assert.That(Dump(b.Complete())).IsEquivalentTo(Expected.Open);
    }

    [Test]
    public async Task Document_WithDtdNodesAndEntityReferences_PinsTheLayout()
    {
        var tree = Document(
            b =>
            {
                b.Doctype(new XmlDoctypeInfo("r".AsSpan(), default, default, default));
                Open(b, "r");
                b.StartEntityReference(b.Names.Intern("e"));
                b.Text("x", XmlTextKind.Text);
                Open(b, "i");
                Close(b, "i");
                b.EndEntityReference(b.Names.Intern("e"));
                b.Text("y", XmlTextKind.Text);
                Close(b, "r");
            },
            preserveDtdNodes: true
        );

        await Assert.That(Dump(tree)).IsEquivalentTo(Expected.Dtd);
    }

    [Test]
    public async Task Builder_ReusedForSeveralTrees_PinsTheLayoutOfEach()
    {
        using var b = new XmlTreeBuilder();
        var layouts = new List<string[]>();
        for (var round = 0; round < 3; round++)
        {
            b.StartDocument(new XmlDeclaration("1.0", null, null));
            Open(b, "r");
            for (var i = 0; i <= round * 400; i++)
            {
                b.StartElement(N(b, "k"), default);
                b.Attribute(N(b, "n"), "v");
                b.EndAttributes();
                b.Text("t", XmlTextKind.Text);
                Close(b, "k");
            }

            Close(b, "r");
            b.EndDocument();
            layouts.Add(Dump(b.Complete()));
        }

        await Assert.That(layouts[0]).IsEquivalentTo(Expected.Reused0);
        await Assert.That(layouts[1].Length).IsEqualTo(1 + 1 + 401 * 3);
        await Assert.That(Checksum(layouts[1])).IsEqualTo(Expected.Reused1Checksum);
        await Assert.That(Checksum(layouts[2])).IsEqualTo(Expected.Reused2Checksum);
    }

    [Test]
    public async Task Load_WithEntitiesCdataCommentsAndDeclaredNamespaces_PinsTheLayout()
    {
        const string body =
            "<r xmlns=\"urn:d\" xmlns:p=\"urn:p\" a=\"1\">&amp;<![CDATA[z]]>"
            + "<!--c--><?pi d?><p:k p:b=\"2\"/><m xmlns=\"\"><n/></m></r>";
        const string declaredBody =
            "<!DOCTYPE r [<!ENTITY e \"<i>x</i>y\">]><r xmlns=\"urn:d\" xmlns:p=\"urn:p\" a=\"1\">&e;<![CDATA[z]]>"
            + "<!--c--><?pi d?><p:k p:b=\"2\"/><m xmlns=\"\"><n/></m></r>";
        var plain = XmlDocumentLoader.Load(body.AsSpan());
        var declared = XmlDocumentLoader.Load(declaredBody.AsSpan(), XmlReaderOptions.Default.WithDtdProcessing(true));

        var plainLayout = Dump(plain);
        var declaredLayout = Dump(declared);

        await Assert.That(plainLayout).IsEquivalentTo(Expected.Loaded);
        await Assert.That(declaredLayout).IsEquivalentTo(Expected.LoadedWithDtd);
    }

    private static string Checksum(string[] lines) =>
        Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', lines)))
        );

    private static class Expected
    {
        internal static readonly string[] Mixed =
        [
            "0 Document parent=-1 end=19 child=1 attribute=-1",
            "1 Element parent=0 end=19 child=6 attribute=4 owner",
            "2 Namespace parent=1 end=3 child=-1 attribute=-1",
            "3 Namespace parent=1 end=4 child=-1 attribute=-1",
            "4 Attribute parent=1 end=5 child=-1 attribute=-1",
            "5 Attribute parent=1 end=6 child=-1 attribute=-1",
            "6 Text parent=1 end=7 child=-1 attribute=-1",
            "7 Element parent=1 end=9 child=8 attribute=-1",
            "8 Text parent=7 end=9 child=-1 attribute=-1",
            "9 Comment parent=1 end=10 child=-1 attribute=-1",
            "10 ProcessingInstruction parent=1 end=11 child=-1 attribute=-1",
            "11 Element parent=1 end=13 child=-1 attribute=12",
            "12 Attribute parent=11 end=13 child=-1 attribute=-1",
            "13 Element parent=1 end=18 child=17 attribute=-1 owner",
            "14 Namespace parent=13 end=15 child=-1 attribute=-1",
            "15 Namespace parent=13 end=16 child=-1 attribute=-1",
            "16 Namespace parent=13 end=17 child=-1 attribute=-1",
            "17 Element parent=13 end=18 child=-1 attribute=-1",
            "18 Text parent=1 end=19 child=-1 attribute=-1",
        ];
        internal static readonly string[] Text =
        [
            "0 Document parent=-1 end=5 child=1 attribute=-1",
            "1 Element parent=0 end=5 child=2 attribute=-1 owner",
            "2 Text parent=1 end=3 child=-1 attribute=-1",
            "3 Comment parent=1 end=4 child=-1 attribute=-1",
            "4 Text parent=1 end=5 child=-1 attribute=-1",
        ];
        internal static readonly string[] Fragment =
        [
            "0 Element parent=-1 end=3 child=2 attribute=1 owner",
            "1 Attribute parent=0 end=2 child=-1 attribute=-1",
            "2 Text parent=0 end=3 child=-1 attribute=-1",
            "3 Comment parent=-1 end=4 child=-1 attribute=-1",
        ];
        internal static readonly string[] Attribute = ["0 Attribute parent=-1 end=1 child=-1 attribute=-1"];
        internal static readonly string[] Space = ["0 Namespace parent=-1 end=1 child=-1 attribute=-1"];
        internal static readonly string[] Open =
        [
            "0 Document parent=-1 end=3 child=1 attribute=-1",
            "1 Element parent=0 end=3 child=2 attribute=-1 owner",
            "2 Element parent=1 end=3 child=-1 attribute=-1",
        ];
        internal static readonly string[] Dtd =
        [
            "0 Document parent=-1 end=7 child=1 attribute=-1",
            "1 DocumentType parent=0 end=2 child=-1 attribute=-1",
            "2 Element parent=0 end=7 child=3 attribute=-1 owner",
            "3 EntityReference parent=2 end=6 child=4 attribute=-1",
            "4 Text parent=3 end=5 child=-1 attribute=-1",
            "5 Element parent=3 end=6 child=-1 attribute=-1",
            "6 Text parent=2 end=7 child=-1 attribute=-1",
        ];
        internal static readonly string[] Reused0 =
        [
            "0 Document parent=-1 end=5 child=1 attribute=-1",
            "1 Element parent=0 end=5 child=2 attribute=-1 owner",
            "2 Element parent=1 end=5 child=4 attribute=3",
            "3 Attribute parent=2 end=4 child=-1 attribute=-1",
            "4 Text parent=2 end=5 child=-1 attribute=-1",
        ];
        internal static readonly string[] Loaded =
        [
            "0 Document parent=-1 end=13 child=1 attribute=-1",
            "1 Element parent=0 end=13 child=5 attribute=4 owner",
            "2 Namespace parent=1 end=3 child=-1 attribute=-1",
            "3 Namespace parent=1 end=4 child=-1 attribute=-1",
            "4 Attribute parent=1 end=5 child=-1 attribute=-1",
            "5 Text parent=1 end=6 child=-1 attribute=-1",
            "6 Comment parent=1 end=7 child=-1 attribute=-1",
            "7 ProcessingInstruction parent=1 end=8 child=-1 attribute=-1",
            "8 Element parent=1 end=10 child=-1 attribute=9",
            "9 Attribute parent=8 end=10 child=-1 attribute=-1",
            "10 Element parent=1 end=13 child=12 attribute=-1 owner",
            "11 Namespace parent=10 end=12 child=-1 attribute=-1",
            "12 Element parent=10 end=13 child=-1 attribute=-1",
        ];
        internal static readonly string[] LoadedWithDtd =
        [
            "0 Document parent=-1 end=15 child=1 attribute=-1",
            "1 Element parent=0 end=15 child=5 attribute=4 owner",
            "2 Namespace parent=1 end=3 child=-1 attribute=-1",
            "3 Namespace parent=1 end=4 child=-1 attribute=-1",
            "4 Attribute parent=1 end=5 child=-1 attribute=-1",
            "5 Element parent=1 end=7 child=6 attribute=-1",
            "6 Text parent=5 end=7 child=-1 attribute=-1",
            "7 Text parent=1 end=8 child=-1 attribute=-1",
            "8 Comment parent=1 end=9 child=-1 attribute=-1",
            "9 ProcessingInstruction parent=1 end=10 child=-1 attribute=-1",
            "10 Element parent=1 end=12 child=-1 attribute=11",
            "11 Attribute parent=10 end=12 child=-1 attribute=-1",
            "12 Element parent=1 end=15 child=14 attribute=-1 owner",
            "13 Namespace parent=12 end=14 child=-1 attribute=-1",
            "14 Element parent=12 end=15 child=-1 attribute=-1",
        ];
        internal const string Reused1Checksum = "F4E8ABAD17C057522EB4363124EDE84B16B8D05CAA0D3CDE9F44DF67CB5D52FD";
        internal const string Reused2Checksum = "252377273D6ACE17CA7C379B656815F4B978E9EC49F7FF5AF9A1F71C5976E923";
    }
}
