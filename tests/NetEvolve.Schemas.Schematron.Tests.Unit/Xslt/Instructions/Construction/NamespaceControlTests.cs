namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Construction;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The namespace controls of the node construction (XSLT 2.0 sections 5.7.1, 11.1.3, 11.9.1, and 11.9.2): <c>inherit-namespaces</c>
/// of <c>xsl:element</c>, <c>xsl:copy</c>, and the literal result element, and <c>copy-namespaces</c> of <c>xsl:copy</c> and
/// <c>xsl:copy-of</c>. A test reads the namespace nodes in scope of the elements, because the dump of a node shows only what an
/// element adds to its parent.
/// </summary>
public class NamespaceControlTests
{
    private const string Source = "<p:s xmlns:p=\"urn:p\" xmlns:q=\"urn:q\" p:k=\"1\"><q:a/><b/></p:s>";

    private static string Scope(TreeContentSink sink, string path, int index = 0)
    {
        var found = PathQuery.Select(sink.Document, path);
        _ = found[index].TryGetNode(out var node);
        return Scope(node.Node);
    }

    private static string Scope(XmlNode element)
    {
        var names = element.Tree!.Names;
        var list = new List<string>();
        for (var ns = element.FirstNamespace; !ns.IsEmpty; ns = ns.NextNamespace)
        {
            list.Add(names.GetString(ns.Name.Local) + "=" + ns.StringValue);
        }

        list.Sort(StringComparer.Ordinal);
        return string.Join(" ", list);
    }

    private static XdmSequence One(XPathNode node) => XdmSequence.Create(XdmItem.FromNode(node));

    [Test]
    [Arguments("yes", "p=urn:e")]
    [Arguments("no", "")]
    public async Task XslElement_InheritNamespaces_DecidesWhetherAChildTakesTheNamespacesOfTheElement(
        string value,
        string expected
    )
    {
        var harness = new ConstructionHarness(
            $"<xsl:element name=\"p:e\" namespace=\"urn:e\" inherit-namespaces=\"{value}\"><c/></xsl:element>"
        );
        using var sink = ConstructionHarness.NewTree();

        var status = harness.Execute(sink);

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(Scope(sink, "/*")).IsEqualTo("p=urn:e");
        await Assert.That(Scope(sink, "/*/c")).IsEqualTo(expected);
    }

    [Test]
    [Arguments("yes", "p=urn:p")]
    [Arguments("no", "")]
    public async Task LiteralResultElement_InheritNamespaces_DecidesWhetherAChildTakesTheNamespacesOfTheElement(
        string value,
        string expected
    )
    {
        var harness = new ConstructionHarness(
            $"<out xmlns:p=\"urn:p\" xsl:inherit-namespaces=\"{value}\"><xsl:element name=\"c\"/></out>",
            "exclude-result-prefixes=\"#all\""
        );
        using var sink = ConstructionHarness.NewTree();

        var status = harness.Execute(sink);

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(Scope(sink, "/out")).IsEqualTo("p=urn:p");
        await Assert.That(Scope(sink, "/out/c")).IsEqualTo(expected);
    }

    [Test]
    public async Task LiteralResultElement_InheritNamespacesNo_AChildKeepsItsOwnDeclarationsAndPassesThemOn()
    {
        var harness = new ConstructionHarness(
            "<out xmlns:p=\"urn:p\" xsl:inherit-namespaces=\"no\"><xsl:element name=\"q:c\" namespace=\"urn:q\"><xsl:element name=\"d\"/></xsl:element></out>"
        );
        using var sink = ConstructionHarness.NewTree();

        _ = harness.Execute(sink);

        await Assert.That(Scope(sink, "/out/*")).IsEqualTo("q=urn:q");
        await Assert.That(Scope(sink, "/out/*/d")).IsEqualTo("q=urn:q");
    }

    [Test]
    public async Task LiteralResultElement_InheritNamespacesNo_AChildNameStillGetsItsNamespaceDeclared()
    {
        var harness = new ConstructionHarness(
            "<out xmlns:p=\"urn:p\" xsl:inherit-namespaces=\"no\"><xsl:element name=\"x:c\" namespace=\"urn:x\"/></out>"
        );
        using var sink = ConstructionHarness.NewTree();

        _ = harness.Execute(sink);

        await Assert.That(Scope(sink, "/out/*")).IsEqualTo("x=urn:x");
    }

    [Test]
    public async Task LiteralResultElement_InheritNamespacesNo_AChildInNoNamespaceHasNoNamespaceNodes()
    {
        var harness = new ConstructionHarness(
            "<out xmlns=\"urn:d\" xsl:inherit-namespaces=\"no\"><xsl:element name=\"c\" namespace=\"\"/></out>"
        );
        using var sink = ConstructionHarness.NewTree();

        _ = harness.Execute(sink);

        await Assert.That(Scope(sink, "/*/c")).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task LiteralResultElement_InheritNamespacesNo_CopiedChildrenDoNotInheritEither()
    {
        var source = ConstructionSheet.Source("<s xmlns:q=\"urn:q\"><t/></s>");
        var harness = new ConstructionHarness(
            "<out xmlns:p=\"urn:p\" xsl:inherit-namespaces=\"no\"><xsl:copy-of select=\"$src\"/></out>",
            variables: ["src"]
        );
        harness.Bind("src", One(source));
        using var sink = ConstructionHarness.NewTree();

        _ = harness.Execute(sink);

        await Assert.That(Scope(sink, "/out/s")).IsEqualTo("q=urn:q");
        await Assert.That(Scope(sink, "/out/s/t")).IsEqualTo("q=urn:q");
    }

    [Test]
    public async Task LiteralResultElement_InheritNamespacesNo_IntoAnItemSequenceStillBuilds()
    {
        var harness = new ConstructionHarness("<out xmlns:p=\"urn:p\" xsl:inherit-namespaces=\"no\"><c/></out>");

        await Assert.That(harness.Items()).IsEqualTo("<out xmlns:p='urn:p'><c/></out>");
    }

    [Test]
    [Arguments("yes", "p=urn:p q=urn:q")]
    [Arguments("no", "")]
    public async Task XslCopy_InheritNamespaces_DecidesWhetherAChildTakesTheNamespacesOfTheCopy(
        string value,
        string expected
    )
    {
        var source = ConstructionSheet.Source("<s xmlns:p=\"urn:p\" xmlns:q=\"urn:q\"/>");
        var harness = new ConstructionHarness($"<xsl:copy inherit-namespaces=\"{value}\"><c/></xsl:copy>");
        harness.Focus(source);
        using var sink = ConstructionHarness.NewTree();

        _ = harness.Execute(sink);

        await Assert.That(Scope(sink, "/s")).IsEqualTo("p=urn:p q=urn:q");
        await Assert.That(Scope(sink, "/s/c")).IsEqualTo(expected);
    }

    [Test]
    [Arguments("yes", "p=urn:p q=urn:q")]
    [Arguments("no", "p=urn:p")]
    public async Task XslCopy_CopyNamespaces_NoKeepsOnlyTheNamespacesThatTheNameNeeds(string value, string expected)
    {
        var source = ConstructionSheet.Source("<p:s xmlns:p=\"urn:p\" xmlns:q=\"urn:q\"/>");
        var harness = new ConstructionHarness($"<xsl:copy copy-namespaces=\"{value}\"/>");
        harness.Focus(source);
        using var sink = ConstructionHarness.NewTree();

        var status = harness.Execute(sink);

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(Scope(sink, "/*")).IsEqualTo(expected);
    }

    [Test]
    public async Task XslCopy_CopyNamespacesNo_AnElementInNoNamespaceHasNoNamespaceNodes()
    {
        var source = ConstructionSheet.Source("<s xmlns:q=\"urn:q\"/>");
        var harness = new ConstructionHarness("<xsl:copy copy-namespaces=\"no\"/>");
        harness.Focus(source);
        using var sink = ConstructionHarness.NewTree();

        _ = harness.Execute(sink);

        await Assert.That(Scope(sink, "/s")).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task XslCopy_CopyNamespacesNo_AnElementInNoNamespaceUndeclaresTheDefaultNamespaceOfTheParent()
    {
        var source = ConstructionSheet.Source("<s/>");
        var harness = new ConstructionHarness(
            "<r xmlns=\"urn:d\"><xsl:copy copy-namespaces=\"no\"/></r>",
            "exclude-result-prefixes=\"#all\""
        );
        harness.Focus(source);
        using var sink = ConstructionHarness.NewTree();

        _ = harness.Execute(sink);

        await Assert.That(Scope(sink, "/*")).IsEqualTo("=urn:d");
        await Assert.That(Scope(sink, "/*/*")).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task XslCopyOf_CopyNamespacesNo_AnElementInNoNamespaceUndeclaresTheDefaultNamespaceOfTheParent()
    {
        var source = ConstructionSheet.Source("<s/>");
        var harness = new ConstructionHarness(
            "<r xmlns=\"urn:d\"><xsl:copy-of select=\"$src\" copy-namespaces=\"no\"/></r>",
            "exclude-result-prefixes=\"#all\"",
            variables: ["src"]
        );
        harness.Bind("src", One(source));
        using var sink = ConstructionHarness.NewTree();

        _ = harness.Execute(sink);

        await Assert.That(Scope(sink, "/*/*")).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task XslCopyOf_CopyNamespacesNo_KeepsTheDeclarationsOfTheNamesOnly()
    {
        var source = ConstructionSheet.Source(Source);
        var harness = new ConstructionHarness(
            "<r><xsl:copy-of select=\"$src\" copy-namespaces=\"no\"/></r>",
            variables: ["src"]
        );
        harness.Bind("src", One(source));
        using var sink = ConstructionHarness.NewTree();

        var status = harness.Execute(sink);

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(Scope(sink, "/r/*")).IsEqualTo("p=urn:p");
        await Assert.That(Scope(sink, "/r/*/*", 0)).IsEqualTo("p=urn:p q=urn:q");
        await Assert.That(Scope(sink, "/r/*/*", 1)).IsEqualTo("p=urn:p");
        await Assert
            .That(NodeDump.Of(sink.Document))
            .IsEqualTo("<r><p:s xmlns:p='urn:p' p:k='1'><q:a xmlns:q='urn:q'/><b/></p:s></r>");
    }

    [Test]
    public async Task XslCopyOf_CopyNamespacesYes_KeepsEveryNamespaceOfTheSource()
    {
        var source = ConstructionSheet.Source(Source);
        var harness = new ConstructionHarness(
            "<r><xsl:copy-of select=\"$src\" copy-namespaces=\"yes\"/></r>",
            variables: ["src"]
        );
        harness.Bind("src", One(source));
        using var sink = ConstructionHarness.NewTree();

        _ = harness.Execute(sink);

        await Assert.That(Scope(sink, "/r/*")).IsEqualTo("p=urn:p q=urn:q");
    }

    [Test]
    public async Task XslCopyOf_CopyNamespacesNo_IntoAnItemSequence_ReturnsCopiesWithoutTheUnusedNamespaces()
    {
        var source = ConstructionSheet.Source(Source);
        var harness = new ConstructionHarness(
            "<xsl:copy-of select=\"($src, 1)\" copy-namespaces=\"no\"/>",
            variables: ["src"]
        );
        harness.Bind("src", One(source));

        await Assert
            .That(harness.Items())
            .IsEqualTo("<p:s xmlns:p='urn:p' p:k='1'><q:a xmlns:q='urn:q'/><b/></p:s>|atomic");
    }

    [Test]
    public async Task XslCopyOf_CopyNamespacesNo_OfADocumentIntoTheContentOfADocument_DropsTheUnusedNamespaces()
    {
        var document = ConstructionSheet.Parse("<d xmlns:u=\"urn:u\"><x/></d>").Document;
        var harness = new ConstructionHarness("<xsl:copy-of select=\"$d\" copy-namespaces=\"no\"/>", variables: ["d"]);
        harness.Bind("d", One(new XPathNode(document)));
        using var sink = ConstructionHarness.NewTree();

        var status = harness.Execute(sink);

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(Scope(sink, "/d")).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task XslCopyOf_CopyNamespacesNo_AttributesAndAtomicValuesPassUnchanged()
    {
        var source = ConstructionSheet.Source(Source);
        var harness = new ConstructionHarness(
            "<r><xsl:copy-of select=\"($att, 1)\" copy-namespaces=\"no\"/></r>",
            variables: ["att"]
        );
        harness.Bind("att", One(new XPathNode(source.Node.FirstAttribute)));

        await Assert.That(harness.Tree()).IsEqualTo("<r xmlns:p='urn:p' p:k='1'>1</r>");
    }

    [Test]
    [Arguments("<xsl:element name=\"e\" inherit-namespaces=\"no\"/>")]
    [Arguments("<xsl:copy copy-namespaces=\"no\"/>")]
    [Arguments("<xsl:copy inherit-namespaces=\"no\"/>")]
    [Arguments("<xsl:copy-of select=\"1\" copy-namespaces=\"no\"/>")]
    [Arguments("<out xsl:inherit-namespaces=\"no\"/>")]
    public async Task NamespaceSwitchNo_Compiles(string fragment)
    {
        var harness = new ConstructionHarness(fragment);

        await Assert.That(harness.Executable).IsNotNull();
        await Assert.That(harness.CompileCodes).IsEqualTo(string.Empty);
    }
}
