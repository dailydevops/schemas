namespace NetEvolve.Schemas.XPath.Tests.Unit.Interop;

using System;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using System.Xml.XPath;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Interop;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Interop;

/// <summary>The navigator source (#2702, slice 3): a snapshot of any <see cref="XPathNavigator"/> in the library tree.</summary>
public class XPathNavigatorImportTests
{
    private static string Dump(XPathNavigatorImport import) => NavigatorCorpus.Dump(import.Tree.CreateNavigator());

    private static XPathNavigatorImport Import(XPathNavigator source, XPathNavigatorImportOptions? options = null) =>
        XPathNavigatorInterop.Import(source, options);

    [Test]
    [Arguments(NavigatorCorpus.Compact)]
    [Arguments(NavigatorCorpus.Mixed)]
    public async Task Import_OfEveryNavigator_EqualsTheXDocumentAdapter(string xml)
    {
        var own = XmlDocumentLoader.Load(xml.AsSpan(), null, new Uri(NavigatorCorpus.DocumentUri)).CreateNavigator();
        var expected = NavigatorCorpus.Dump(own);

        foreach (var (name, navigator) in NavigatorCorpus.References(xml))
        {
            await Assert.That(name + Dump(Import(navigator))).IsEqualTo(name + expected);
        }

        await Assert.That(Dump(Import(own))).IsEqualTo(expected);
    }

    [Test]
    public async Task Import_OfAnInnerElement_KeepsTheInheritedNamespaces_AndDoesNotMoveTheSource()
    {
        const string Xml = "<a xmlns=\"urn:d\" xmlns:p=\"urn:p\"><b p:x=\"1\">t<c/></b><d/></a>";
        foreach (var (name, navigator) in NavigatorCorpus.References(Xml))
        {
            _ = navigator.MoveToFirstChild();
            _ = navigator.MoveToFirstChild();

            var import = Import(navigator);

            await Assert.That(navigator.LocalName).IsEqualTo("b");
            await Assert
                .That(name + Dump(import))
                .IsEqualTo(
                    name
                        + "Root |=t\n  Element b|urn:d=\n   ns =urn:d,p=urn:p\n   @p:x|urn:p=1\n"
                        + "    Text |=t\n    Element c|urn:d=\n     ns =urn:d,p=urn:p\n"
                );
        }
    }

    [Test]
    public async Task Import_OfNamesWithoutDeclarations_AddsThem()
    {
        XNamespace ns = "urn:n";
        XNamespace other = "urn:o";
        var document = new XDocument(
            new XElement(ns + "a", new XAttribute(other + "k", "v"), new XElement("plain"), new XElement(ns + "b"))
        );

        var import = Import(document.CreateNavigator());

        await Assert
            .That(Dump(import))
            .IsEqualTo(NavigatorCorpus.Dump(XmlInterop.FromXDocument(document).CreateNavigator()));
    }

    [Test]
    public async Task Import_MergesAdjacentText()
    {
        var element = new XElement("a", new XText("x"), new XCData("y"), new XText(string.Empty), new XText("z"));

        var import = Import(element.CreateNavigator());

        var text = import.Tree.Document.FirstChild.FirstChild;
        await Assert.That(text.StringValue).IsEqualTo("xyz");
        await Assert.That(text.NextSibling.IsEmpty).IsTrue();
    }

    [Test]
    public async Task Import_TakesTheBaseUriOfTheNavigator()
    {
        var import = Import(NavigatorCorpus.FromXPathDocument(NavigatorCorpus.Compact));

        await Assert.That(import.Root.Node.BaseUri).IsEqualTo(new Uri(NavigatorCorpus.DocumentUri));
    }

    [Test]
    [Arguments(XPathNodeType.Attribute)]
    [Arguments(XPathNodeType.Text)]
    public async Task Import_OfAnotherCursorKind_Throws(XPathNodeType kind)
    {
        var navigator = NavigatorCorpus.FromXDocument("<a k=\"1\">t</a>");
        _ = navigator.MoveToFirstChild();
        _ = kind == XPathNodeType.Attribute ? navigator.MoveToFirstAttribute() : navigator.MoveToFirstChild();

        _ = await Assert.That(() => Import(navigator)).Throws<ArgumentException>();
    }

    [Test]
    public async Task Import_BeyondTheLimits_Throws()
    {
        var navigator = NavigatorCorpus.FromXDocument("<a><b><c/></b></a>");
        var options = XPathNavigatorImportOptions.Default;

        var depth = await Assert
            .That(() => Import(navigator, options.WithLimits(ValidationLimits.Default.WithMaxDepth(2))))
            .Throws<XmlParseException>();
        var nodes = await Assert.That(() => Import(navigator, options.WithMaxNodes(3))).Throws<XmlParseException>();

        await Assert.That(depth!.Diagnostic!.Code).IsEqualTo(XmlErrorCodes.XML1102);
        await Assert.That(nodes!.Diagnostic!.Code).IsEqualTo(XmlErrorCodes.XML1108);
        await Assert.That(Import(navigator, options.WithMaxNodes(4)).Tree).IsNotNull();
    }

    [Test]
    public async Task Import_WithACancelledToken_Throws()
    {
        var navigator = NavigatorCorpus.FromXDocument("<a/>");

        _ = await Assert
            .That(() => XPathNavigatorInterop.Import(navigator, null, new CancellationToken(true)))
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task SourceMap_GivesThePositionInTheSource()
    {
        var source = NavigatorCorpus.FromXDocument(NavigatorCorpus.Compact);

        var import = Import(source, XPathNavigatorImportOptions.Default.WithKeepSourceMap(true));

        var checkedNodes = 0;
        var nodes = import.Tree.CreateNavigator().Select("//node() | //@* | /");
        while (nodes.MoveNext())
        {
            _ = XPathTreeNavigator.TryGet(nodes.Current!, out var node);
            var found = import.TryGetSourceNavigator(node, out var position);
            await Assert.That(found).IsTrue();
            await Assert.That(position!.NodeType).IsEqualTo(nodes.Current!.NodeType);
            await Assert.That(position!.Name).IsEqualTo(nodes.Current!.Name);
            await Assert.That(position!.Value).IsEqualTo(nodes.Current!.Value);
            checkedNodes++;
        }

        await Assert.That(checkedNodes).IsGreaterThan(10);
    }

    [Test]
    public async Task SourceMap_IsOffByDefault_AndAbsentForTheDocumentOfASubtree()
    {
        var source = NavigatorCorpus.FromXDocument("<a/>");
        var plain = Import(source);
        _ = source.MoveToFirstChild();
        var subtree = Import(source, XPathNavigatorImportOptions.Default.WithKeepSourceMap(true));

        await Assert.That(plain.TryGetSourceNavigator(plain.Root, out _)).IsFalse();
        await Assert.That(subtree.TryGetSourceNavigator(subtree.Root, out _)).IsFalse();
        await Assert.That(subtree.TryGetSourceNavigator(default, out _)).IsFalse();
    }
}
