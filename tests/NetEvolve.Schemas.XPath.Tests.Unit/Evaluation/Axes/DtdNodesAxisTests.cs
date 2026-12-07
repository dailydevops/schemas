namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Axes;

using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Interop;
using NetEvolve.Schemas.XPath.Evaluation.Axes;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using static AxisFixture;

public class DtdNodesAxisTests
{
    // Interchange tree: doctype, a( '1' &e( b 'x' ) '2' )  -- the XDM view has no doctype and no entity reference.
    private const string Source = "<!DOCTYPE a [<!ENTITY e \"<b/>x\">]><a>1&e;2</a>";

    private static readonly XmlTree Tree = Load();

    private static XmlTree Load()
    {
        var document = new XmlDocument { PreserveWhitespace = true, XmlResolver = null! };
        document.LoadXml(Source);
        return XmlInterop.FromXmlDocument(document, new XmlInteropOptions(true, true));
    }

    private static string Run(string step, XPathNode context)
    {
        var parsed = Parse(step);
        _ = XPathNodeTest.TryFromSyntax(parsed.Test, parsed.Axis, Statics, out var test);
        var iterator = new XPathAxisIterator(context, parsed.Axis, test.Bind(context.Tree!.Names));
        var text = new StringBuilder();
        while (iterator.MoveNext())
        {
            _ = text.Append(text.Length == 0 ? string.Empty : " ").Append(Label(iterator.Current));
        }

        return text.ToString();
    }

    [Test]
    [Arguments("child::node()")]
    [Arguments("descendant::node()")]
    [Arguments("descendant-or-self::node()")]
    public async Task Walk_ForwardAxes_NeverVisitDocumentTypeOrEntityReferenceNodes(string step)
    {
        var document = new XPathNode(Tree.Document);

        var visited = Run(step, document);

        await Assert.That(visited).DoesNotContain("?");
        await Assert.That(visited).DoesNotContain("&");
        await Assert.That(visited).DoesNotContain("!");
    }

    [Test]
    public async Task Walk_DescendantOfTheDocument_VisitsExpandedContentInPlace()
    {
        var document = new XPathNode(Tree.Document);

        await Assert.That(Run("descendant::node()", document)).IsEqualTo("a '1' b 'x' '2'");
        await Assert.That(Run("child::node()", document)).IsEqualTo("a");
        await Assert.That(Run("child::node()", document.FirstChild())).IsEqualTo("'1' b 'x' '2'");
    }

    [Test]
    public async Task Walk_SiblingAxes_SkipTheMarker()
    {
        var a = new XPathNode(Tree.Document).FirstChild();
        var b = a.FirstChild().NextSibling();

        await Assert.That(Label(b)).IsEqualTo("b");
        await Assert.That(Run("following-sibling::node()", b)).IsEqualTo("'x' '2'");
        await Assert.That(Run("preceding-sibling::node()", b)).IsEqualTo("'1'");
        await Assert.That(Run("parent::node()", b)).IsEqualTo("a");
        await Assert.That(Run("ancestor::node()", b)).IsEqualTo("a /");
    }
}
