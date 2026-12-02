namespace NetEvolve.Schemas.Xml.Tests.Unit.Model;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;

/// <summary>#1886: the namespace rows of a tree are bounded by the node limit, and a redundant redeclaration adds none.</summary>
public class XmlTreeBuilderNamespaceRowsTests
{
    private static readonly string[] Expected = ["p0=other", "p1=u", "p2=u"];

    private static string Root(int prefixes) =>
        "<r " + string.Join(" ", Enumerable.Range(0, prefixes).Select(i => $"xmlns:p{i}=\"u\"")) + ">";

    private static List<string> InScope(XmlNode element)
    {
        var names = element.Tree!.Names;
        var result = new List<string>();
        for (var ns = element.FirstNamespace; !ns.IsEmpty; ns = ns.NextNamespace)
        {
            result.Add($"{names.GetString(ns.Name.Local)}={ns.StringValue}");
        }

        result.Sort(StringComparer.Ordinal);

        return result;
    }

    [Test]
    public async Task Load_ChildrenThatDeclareAnotherNamespace_FailWithTheNodeLimit(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var xml = Root(10) + string.Concat(Enumerable.Repeat("<a xmlns:q=\"v\"/>", 50)) + "</r>";
        var options = XmlReaderOptions.Default.WithLimits(XmlReaderLimits.Default.WithMaxNodeCount(200));

        var exception = Assert.Throws<XmlParseException>(() => XmlDocumentLoader.Load(xml.AsSpan(), options));

        await Assert.That(exception.Diagnostic!.Code).IsEqualTo(XmlErrorCodes.XML1108);
    }

    [Test]
    public async Task Load_ChildrenThatDeclareAnotherNamespace_PassWithTheDefaultLimit(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var xml = Root(10) + string.Concat(Enumerable.Repeat("<a xmlns:q=\"v\"/>", 50)) + "</r>";

        var tree = XmlDocumentLoader.Load(xml.AsSpan());

        await Assert.That(InScope(tree.Document.FirstChild.FirstChild).Count).IsEqualTo(11);
    }

    [Test]
    public async Task Load_RedundantRedeclarations_AddNoRowsAndKeepTheScope(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var xml = Root(10) + string.Concat(Enumerable.Repeat("<a xmlns:p0=\"u\"/>", 50)) + "</r>";
        var options = XmlReaderOptions.Default.WithLimits(XmlReaderLimits.Default.WithMaxNodeCount(200));

        var tree = XmlDocumentLoader.Load(xml.AsSpan(), options);

        var child = tree.Document.FirstChild.FirstChild;
        await Assert.That(InScope(child).Count).IsEqualTo(10);
        await Assert.That(InScope(child)).IsEquivalentTo(InScope(tree.Document.FirstChild));
        await Assert.That(tree.Count).IsEqualTo(1 + 1 + 10 + 50);
    }

    [Test]
    public async Task Load_RedeclarationWithAnotherUri_KeepsItsOwnRows(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var xml = Root(3) + "<a xmlns:p0=\"other\"/></r>";

        var tree = XmlDocumentLoader.Load(Encoding.UTF8.GetBytes(xml));

        var scope = InScope(tree.Document.FirstChild.FirstChild);
        await Assert.That(scope).IsEquivalentTo(Expected);
    }
}
