namespace NetEvolve.Schemas.Xml.Tests.Unit.Model;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;

/// <summary>Namespaces in XML 1.1: IRI namespace names, and the in-scope namespaces of the model after <c>xmlns:p=""</c>.</summary>
public class Xml11NamespaceModelTests
{
    private static readonly XmlReaderOptions Options = XmlReaderOptions.Default.WithXml11Processing(true);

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
    public async Task Load_UndeclaredPrefix_IsNotInScopeOnTheElementOrItsDescendants()
    {
        var tree = XmlDocumentLoader.Load(
            "<?xml version=\"1.1\"?><r xmlns:p=\"u\" xmlns:q=\"v\"><a xmlns:p=\"\"><b/></a><c/></r>".AsSpan(),
            Options
        );

        var root = tree.Document.FirstChild;
        var a = root.FirstChild;
        await Assert.That(InScope(root)).IsEquivalentTo(["p=u", "q=v"]);
        await Assert.That(InScope(a)).IsEquivalentTo(["q=v"]);
        await Assert.That(InScope(a.FirstChild)).IsEquivalentTo(["q=v"]);
        await Assert.That(InScope(a.NextSibling)).IsEquivalentTo(["p=u", "q=v"]);
    }

    [Test]
    public async Task Load_IriNamespaceNames_AreKeptVerbatim()
    {
        var tree = XmlDocumentLoader.Load(
            "<?xml version=\"1.1\"?><r xmlns=\"http://example.org/ü/中\" xmlns:p=\"urn:é\"><p:a/></r>".AsSpan(),
            Options
        );

        var root = tree.Document.FirstChild;
        await Assert.That(InScope(root)).IsEquivalentTo(["=http://example.org/ü/中", "p=urn:é"]);
        await Assert.That(tree.Names.GetString(root.FirstChild.Name.NamespaceUri)).IsEqualTo("urn:é");
    }
}
