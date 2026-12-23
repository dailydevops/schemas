namespace NetEvolve.Schemas.Xml.Tests.Unit.Model;

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;

/// <summary>
/// Pins what every row of a tree holds besides its links: the name and the text or other value. The builder keeps the
/// starts of these values in its working columns, so a change of how it stores or derives them must leave every line as it is.
/// </summary>
public class XmlTreeBuilderValueColumnsTests
{
    private static string[] Dump(XmlDocumentTree tree)
    {
        var lines = new string[tree.Count];
        for (var i = 0; i < lines.Length; i++)
        {
            var kind = tree.GetKind(i);
            var name = tree.GetName(i);
            var sb = new StringBuilder();
            _ = sb.Append(i)
                .Append(' ')
                .Append(kind)
                .Append(" name=")
                .Append(tree.Names.GetString(name.Prefix))
                .Append('|')
                .Append(tree.Names.GetString(name.Local))
                .Append('|')
                .Append(tree.Names.GetString(name.NamespaceUri))
                .Append(" value=[")
                .Append(
                    kind is XmlNodeKind.Document or XmlNodeKind.Element ? string.Empty : tree.GetValueSpan(i).ToString()
                )
                .Append(']');
            lines[i] = sb.ToString();
        }

        return lines;
    }

    private static XmlName N(XmlTreeBuilder b, string local) => b.Names.Intern(string.Empty, local, string.Empty);

    private static void Open(XmlTreeBuilder b, string local)
    {
        b.StartElement(N(b, local), default);
        b.EndAttributes();
    }

    [Test]
    public async Task Document_WithEveryKindOfValueInterleaved_PinsNamesAndValues()
    {
        using var b = new XmlTreeBuilder { PreserveDtdNodes = true };
        b.StartDocument(new XmlDeclaration("1.0", null, null));
        b.Comment("before");
        b.Doctype(new XmlDoctypeInfo("r".AsSpan(), default, default, "<!ELEMENT r ANY>".AsSpan()));
        b.ProcessingInstruction(b.Names.Intern("pi0"), "d0");
        b.StartElement(N(b, "r"), default);
        b.Attribute(N(b, "a"), "one");
        b.Attribute(N(b, "b"), "two");
        b.EndAttributes();
        b.Text("t0", XmlTextKind.Text);
        b.Text("t0b", XmlTextKind.Reference);
        b.Comment("c1");
        b.Text("t1", XmlTextKind.Text);
        b.StartEntityReference(b.Names.Intern("e"));
        b.Text("in", XmlTextKind.Text);
        b.StartElement(N(b, "i"), default);
        b.Attribute(N(b, "x"), string.Empty);
        b.EndAttributes();
        b.EndElement(N(b, "i"));
        b.EndEntityReference(b.Names.Intern("e"));
        b.ProcessingInstruction(b.Names.Intern("pi1"), string.Empty);
        b.Text("tail", XmlTextKind.Text);
        b.EndElement(N(b, "r"));
        b.Comment("after");
        b.EndDocument();

        await Assert.That(Dump(b.Complete())).IsEquivalentTo(Expected.Mixed);
    }

    [Test]
    public async Task Fragment_WithATextOnlyOrAnAttributeOnlyRoot_PinsNamesAndValues()
    {
        using var b = new XmlTreeBuilder();
        b.Attribute(N(b, "a"), "v");
        var attribute = Dump(b.Complete());
        b.Text("only", XmlTextKind.Text);
        var text = Dump(b.Complete());
        b.Comment("c");
        b.Text("x", XmlTextKind.Text);
        b.ProcessingInstruction(b.Names.Intern("p"), "q");
        var top = Dump(b.Complete());

        await Assert.That(attribute).IsEquivalentTo(["0 Attribute name=|a| value=[v]"]);
        await Assert.That(text).IsEquivalentTo(["0 Text name=|| value=[only]"]);
        await Assert
            .That(top)
            .IsEquivalentTo([
                "0 Comment name=|| value=[c]",
                "1 Text name=|| value=[x]",
                "2 ProcessingInstruction name=|p| value=[q]",
            ]);
    }

    [Test]
    public async Task Builder_ReusedAfterALargeTree_PinsTheValuesOfTheSmallOne()
    {
        using var b = new XmlTreeBuilder();
        b.StartDocument(new XmlDeclaration("1.0", null, null));
        Open(b, "r");
        for (var i = 0; i < 700; i++)
        {
            b.Comment("c" + i);
            b.Text("t" + i, XmlTextKind.Text);
        }

        b.EndElement(N(b, "r"));
        b.EndDocument();
        var large = b.Complete();

        b.StartDocument(new XmlDeclaration("1.0", null, null));
        Open(b, "s");
        b.Text("u", XmlTextKind.Text);
        b.Comment("v");
        b.EndElement(N(b, "s"));
        b.EndDocument();
        var small = Dump(b.Complete());
        var last = Dump(large)[^1];

        await Assert.That(large.Count).IsEqualTo(1402);
        await Assert.That(last).IsEqualTo("1401 Text name=|| value=[t699]");
        await Assert
            .That(small)
            .IsEquivalentTo([
                "0 Document name=|| value=[]",
                "1 Element name=|s| value=[]",
                "2 Text name=|| value=[u]",
                "3 Comment name=|| value=[v]",
            ]);
    }

    private static class Expected
    {
        internal static readonly string[] Mixed =
        [
            "0 Document name=|| value=[]",
            "1 Comment name=|| value=[before]",
            "2 DocumentType name=|r| value=[<!ELEMENT r ANY>]",
            "3 ProcessingInstruction name=|pi0| value=[d0]",
            "4 Element name=|r| value=[]",
            "5 Attribute name=|a| value=[one]",
            "6 Attribute name=|b| value=[two]",
            "7 Text name=|| value=[t0t0b]",
            "8 Comment name=|| value=[c1]",
            "9 Text name=|| value=[t1]",
            "10 EntityReference name=|e| value=[]",
            "11 Text name=|| value=[in]",
            "12 Element name=|i| value=[]",
            "13 Attribute name=|x| value=[]",
            "14 ProcessingInstruction name=|pi1| value=[]",
            "15 Text name=|| value=[tail]",
            "16 Comment name=|| value=[after]",
        ];
    }
}
