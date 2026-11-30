namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:id</c> finds an element by <c>xml:id</c> when the reader option is on, and not when it is off (DEF-67, #79).</summary>
public class XmlIdTests
{
    private const string Xml = "<r><item xml:id=\"a\" n=\"1\"/><item xml:id=\" b \"/></r>";

    private static string Run(string expression, bool xmlId)
    {
        using var context = new XPathEvaluationContext();
        var tree = XmlDocumentLoader.Load(Xml.AsSpan(), XmlReaderOptions.Default.WithXmlId(xmlId));
        context.SetContextItem(XdmItem.FromNode(new XPathNode(tree.Document)));

        return DocumentsHarness.Run(expression, context);
    }

    [Test]
    public async Task On_IdFindsTheElementWithoutADtd()
    {
        await Assert.That(Run("id('a')/@n", true)).IsEqualTo("a:n=1");
        await Assert.That(Run("count(id('b'))", true)).IsEqualTo("1");
    }

    [Test]
    public async Task Off_IdFindsNothing() => await Assert.That(Run("count(id('a'))", false)).IsEqualTo("0");
}
