namespace NetEvolve.Schemas.Xml.Tests.Unit.Model;

using System.Collections.Generic;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;

public class XmlTreeBuilderInheritNamespacesTests
{
    private static List<string> InScope(XmlNode element)
    {
        var names = element.Tree!.Names;
        var result = new List<string>();
        for (var ns = element.FirstNamespace; !ns.IsEmpty; ns = ns.NextNamespace)
        {
            result.Add(names.GetString(ns.Name.Local) + "=" + ns.StringValue);
        }

        result.Sort(System.StringComparer.Ordinal);
        return result;
    }

    // <a xmlns:p="urn:p" xmlns:q="urn:q"><b [inherit] xmlns:r="urn:r"><c/></b></a>
    private static XmlDocumentTree Build(bool? inherit, string? childDeclares = "r", string? undeclare = null)
    {
        using var builder = new XmlTreeBuilder();
        var n = builder.Names;
        builder.StartDocument(default);
        var a = n.Intern("", "a", "");
        builder.StartElement(a, default);
        builder.NamespaceDeclaration(n.Intern("p"), n.Intern("urn:p"));
        builder.NamespaceDeclaration(n.Intern("q"), n.Intern("urn:q"));
        builder.EndAttributes();
        var b = n.Intern("", "b", "");
        if (inherit is { } flag)
        {
            builder.StartElement(b, default, flag);
        }
        else
        {
            builder.StartElement(b, default);
        }

        if (childDeclares is not null)
        {
            builder.NamespaceDeclaration(n.Intern(childDeclares), n.Intern("urn:" + childDeclares));
        }

        if (undeclare is not null)
        {
            builder.NamespaceDeclaration(n.Intern(undeclare), n.Intern(""));
        }

        builder.EndAttributes();
        var c = n.Intern("", "c", "");
        builder.StartElement(c, default);
        builder.EndAttributes();
        builder.EndElement(c);
        builder.EndElement(b);
        builder.EndElement(a);
        builder.EndDocument();
        return builder.Complete();
    }

    private static (XmlNode B, XmlNode C) BAndC(XmlDocumentTree tree)
    {
        var b = tree.Document.FirstChild.FirstChild;
        return (b, b.FirstChild);
    }

    [Test]
    public async Task StartElement_InheritTrue_CopiesTheNamespaceNodesOfTheParent()
    {
        var (b, c) = BAndC(Build(true));

        await Assert.That(InScope(b)).IsEquivalentTo(["p=urn:p", "q=urn:q", "r=urn:r"]);
        await Assert.That(InScope(c)).IsEquivalentTo(["p=urn:p", "q=urn:q", "r=urn:r"]);
    }

    [Test]
    public async Task StartElement_WithoutFlag_BehavesLikeInheritTrue()
    {
        var (b, _) = BAndC(Build(null));

        await Assert.That(InScope(b)).IsEquivalentTo(["p=urn:p", "q=urn:q", "r=urn:r"]);
    }

    [Test]
    public async Task StartElement_InheritFalse_KeepsOnlyTheDeclaredNamespaces()
    {
        var (b, _) = BAndC(Build(false));

        await Assert.That(InScope(b)).IsEquivalentTo(["r=urn:r"]);
    }

    [Test]
    public async Task StartElement_InheritFalse_DescendantsInheritFromTheElement()
    {
        var (_, c) = BAndC(Build(false));

        await Assert.That(InScope(c)).IsEquivalentTo(["r=urn:r"]);
    }

    [Test]
    public async Task StartElement_InheritFalseWithoutDeclarations_HasNoNamespaceNodes()
    {
        var (b, c) = BAndC(Build(false, null));

        await Assert.That(InScope(b)).IsEmpty();
        await Assert.That(InScope(c)).IsEmpty();
    }

    [Test]
    public async Task StartElement_InheritFalseWithUndeclaration_StillWorks()
    {
        var (b, _) = BAndC(Build(false, "r", "p"));

        await Assert.That(InScope(b)).IsEquivalentTo(["r=urn:r"]);
    }

    [Test]
    public async Task StartElement_InheritTrueWithUndeclaration_RemovesTheUndeclaredPrefix()
    {
        var (b, c) = BAndC(Build(true, "r", "p"));

        await Assert.That(InScope(b)).IsEquivalentTo(["q=urn:q", "r=urn:r"]);
        await Assert.That(InScope(c)).IsEquivalentTo(["q=urn:q", "r=urn:r"]);
    }
}
