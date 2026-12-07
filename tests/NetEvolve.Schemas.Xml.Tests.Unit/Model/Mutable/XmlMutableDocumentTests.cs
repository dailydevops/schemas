namespace NetEvolve.Schemas.Xml.Tests.Unit.Model.Mutable;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Model.Mutable;
using NetEvolve.Schemas.Xml.Tests.Unit.Model.Mutation;

/// <summary>The mutable document model (#407): edit in place, then <c>Freeze</c> into an immutable tree.</summary>
public class XmlMutableDocumentTests
{
    private const string Ns = "urn:example:a";

    [Test]
    public async Task NewDocument_HasNoRoot_AndFreezeThrows(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = new XmlMutableDocument();

        await Assert.That(document.Root).IsNull();
        await Assert.That(() => document.Freeze()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Build_ElementsAttributesAndText_FreezesToTheExpectedTree(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = new XmlMutableDocument();
        var root = document.SetRoot("a");
        root.SetAttribute("id", "1");
        var b = root.AppendElement("b");
        b.AppendText("one");
        b.AppendText("+two");
        root.AppendElement("c").SetAttribute("x", "y");

        var tree = document.Freeze();

        await Assert
            .That(ImmutableModelTests.Describe(tree.Document))
            .IsEqualTo("#document[a[@id=1,b[one+two],c[@x=y]]]");
        await Assert.That(document.Root).IsSameReferenceAs(root);
        await Assert.That(root.Document).IsSameReferenceAs(document);
        await Assert.That(b.Parent).IsSameReferenceAs(root);
        await Assert.That(root.Parent).IsNull();
    }

    [Test]
    public async Task SetAttribute_ExistingName_ReplacesTheValue_AndRemoveAttributeDeletes(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = new XmlMutableDocument();
        var root = document.SetRoot("a");
        root.SetAttribute("id", "1");
        root.SetAttribute("other", "o");
        root.SetAttribute("id", "2");

        await Assert.That(root.GetAttribute("id")).IsEqualTo("2");
        await Assert.That(root.RemoveAttribute("other")).IsTrue();
        await Assert.That(root.RemoveAttribute("other")).IsFalse();
        await Assert.That(root.GetAttribute("other")).IsNull();
        await Assert.That(ImmutableModelTests.Describe(document.Freeze().Document)).IsEqualTo("#document[a[@id=2]]");
    }

    [Test]
    public async Task Attributes_AreMatchedByNamespaceAndLocalName(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = new XmlMutableDocument();
        var root = document.SetRoot("a");
        root.SetAttribute("id", "plain");
        root.SetAttribute("id", "qualified", Ns, "p");

        await Assert.That(root.GetAttribute("id")).IsEqualTo("plain");
        await Assert.That(root.GetAttribute("id", Ns)).IsEqualTo("qualified");
        await Assert.That(root.RemoveAttribute("id", Ns)).IsTrue();
        await Assert.That(root.GetAttribute("id")).IsEqualTo("plain");
    }

    [Test]
    public async Task Remove_DetachesTheNodeAndItsSubtree(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = new XmlMutableDocument();
        var root = document.SetRoot("a");
        var b = root.AppendElement("b");
        b.AppendElement("deep");
        root.AppendElement("c");

        b.Remove();
        b.Remove(); // a detached node stays detached

        await Assert.That(b.Parent).IsNull();
        await Assert.That(ImmutableModelTests.Describe(document.Freeze().Document)).IsEqualTo("#document[a[c[]]]");
    }

    [Test]
    public async Task Remove_Root_ClearsTheRoot_AndAllowsANewOne(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = new XmlMutableDocument();
        var first = document.SetRoot("a");
        first.Remove();

        await Assert.That(document.Root).IsNull();

        document.SetRoot("z");

        await Assert.That(ImmutableModelTests.Describe(document.Freeze().Document)).IsEqualTo("#document[z[]]");
    }

    [Test]
    public async Task SetRoot_ReplacesTheCurrentRoot(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = new XmlMutableDocument();
        var first = document.SetRoot("a");
        var second = document.SetRoot("b");

        await Assert.That(first.Parent).IsNull();
        await Assert.That(document.Root).IsSameReferenceAs(second);
        await Assert.That(ImmutableModelTests.Describe(document.Freeze().Document)).IsEqualTo("#document[b[]]");
    }

    [Test]
    public async Task Freeze_IsASnapshot_LaterEditsDoNotChangeIt(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = new XmlMutableDocument();
        var root = document.SetRoot("a");
        var snapshot = document.Freeze();

        root.AppendElement("late");
        var second = document.Freeze();

        await Assert.That(ImmutableModelTests.Describe(snapshot.Document)).IsEqualTo("#document[a[]]");
        await Assert.That(ImmutableModelTests.Describe(second.Document)).IsEqualTo("#document[a[late[]]]");
        await Assert.That(second.TreeId).IsNotEqualTo(snapshot.TreeId);
    }

    [Test]
    public async Task Freeze_DerivesNamespaceDeclarations(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = new XmlMutableDocument();
        var root = document.SetRoot("a", Ns, "p");
        root.AppendElement("b", Ns, "p");
        root.AppendElement("d", "urn:example:d"); // default namespace
        root.AppendElement("plain"); // no namespace below a prefixed parent
        root.SetAttribute("q", "v", "urn:example:q"); // namespaced attribute without a prefix

        var tree = document.Freeze();
        var a = tree.Document.FirstChild;

        await Assert.That(tree.Names.GetString(a.Name.NamespaceUri)).IsEqualTo(Ns);
        await Assert.That(tree.Names.GetString(a.Name.Prefix)).IsEqualTo("p");
        var b = a.FirstChild;
        await Assert.That(tree.Names.GetString(b.Name.NamespaceUri)).IsEqualTo(Ns);
        var d = b.NextSibling;
        await Assert.That(tree.Names.GetString(d.Name.NamespaceUri)).IsEqualTo("urn:example:d");
        await Assert.That(d.Name.Prefix.IsEmpty).IsTrue();
        var plain = d.NextSibling;
        await Assert.That(plain.Name.NamespaceUri.IsEmpty).IsTrue();
        var attribute = a.FirstAttribute;
        await Assert.That(tree.Names.GetString(attribute.Name.NamespaceUri)).IsEqualTo("urn:example:q");
        await Assert.That(attribute.Name.Prefix.IsEmpty).IsFalse();
        await Assert.That(attribute.StringValue).IsEqualTo("v");

        // The namespace rows of the root list every binding the names need.
        var bindings = 0;
        for (var ns = a.FirstNamespace; !ns.IsEmpty; ns = ns.NextNamespace)
        {
            bindings++;
        }

        await Assert.That(bindings).IsGreaterThanOrEqualTo(2);
    }

    [Test]
    public async Task Freeze_UndeclaresTheDefaultNamespace_ForAnUnqualifiedChild(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = new XmlMutableDocument();
        var root = document.SetRoot("a", Ns);
        root.AppendElement("b");

        var tree = document.Freeze();
        var b = tree.Document.FirstChild.FirstChild;

        await Assert.That(b.Name.NamespaceUri.IsEmpty).IsTrue();
        await Assert.That(b.FirstNamespace.IsEmpty).IsTrue();
    }

    [Test]
    public async Task FromTree_CopiesTheTree_AndLeavesTheSourceAlone(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var source = XmlDocumentLoader.Load(
            "<a id=\"1\"><b>one</b><!--c--><?pi d?><n:c xmlns:n=\"urn:n\" n:x=\"y\"/></a>".AsSpan()
        );
        var before = ImmutableModelTests.Describe(source.Document);

        var document = XmlMutableDocument.FromTree(source);
        document.Root!.AppendElement("added");
        var frozen = document.Freeze();

        await Assert.That(ImmutableModelTests.Describe(source.Document)).IsEqualTo(before);
        await Assert
            .That(ImmutableModelTests.Describe(frozen.Document))
            .IsEqualTo("#document[a[@id=1,b[one],<c>,?pi,c[@x=y],added[]]]");
        var copied = frozen.Document.FirstChild.FirstChild.NextSibling.NextSibling.NextSibling;
        await Assert.That(frozen.Names.GetString(copied.Name.NamespaceUri)).IsEqualTo("urn:n");
        await Assert.That(frozen.Names.GetString(copied.FirstAttribute.Name.NamespaceUri)).IsEqualTo("urn:n");
        await Assert.That(frozen.Document.FirstChild.FirstChild.StringValue).IsEqualTo("one");
        await Assert.That(document.Root.Parent).IsNull();
    }

    [Test]
    public async Task FromTree_ThenFreeze_RoundTripsTheContent(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var source = XmlDocumentLoader.Load("<r xmlns=\"urn:d\"><x a=\"1\">t</x><y/></r>".AsSpan());

        var frozen = XmlMutableDocument.FromTree(source).Freeze();

        await Assert
            .That(ImmutableModelTests.Describe(frozen.Document))
            .IsEqualTo(ImmutableModelTests.Describe(source.Document));
        await Assert.That(frozen.Names.GetString(frozen.Document.FirstChild.Name.NamespaceUri)).IsEqualTo("urn:d");
    }

    [Test]
    public async Task FromTree_Fragment_WithoutElement_GivesNoRoot(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var builder = new XmlTreeBuilder();
        builder.StartDocument(default);
        builder.Comment("only".AsSpan());
        builder.EndDocument();
        var source = builder.Complete();

        var document = XmlMutableDocument.FromTree(source);

        await Assert.That(document.Root).IsNull();
    }

    [Test]
    public async Task Guards_RejectNullAndInvalidArguments(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = new XmlMutableDocument();
        var root = document.SetRoot("a");

        await Assert.That(() => XmlMutableDocument.FromTree(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => document.SetRoot(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => document.SetRoot("")).Throws<ArgumentException>();
        await Assert.That(() => document.SetRoot("1bad")).Throws<ArgumentException>();
        await Assert.That(() => document.SetRoot("a", prefix: "bad:prefix")).Throws<ArgumentException>();
        await Assert.That(() => root.AppendElement("has space")).Throws<ArgumentException>();
        await Assert.That(() => root.AppendText(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => root.AppendText("bad\u0000char")).Throws<ArgumentException>();
        await Assert.That(() => root.SetAttribute("x", null!)).Throws<ArgumentNullException>();
        await Assert.That(() => root.SetAttribute("x", "bad\u0001")).Throws<ArgumentException>();
        await Assert.That(() => root.SetAttribute("x", "v", prefix: "p")).Throws<ArgumentException>(); // prefix needs a URI
        await Assert.That(() => root.RemoveAttribute("")).Throws<ArgumentException>();
        await Assert.That(() => root.GetAttribute(null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task AppendText_EmptyString_AddsNothing_AndAdjacentTextMerges(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = new XmlMutableDocument();
        var root = document.SetRoot("a");
        root.AppendText("");
        root.AppendText("x");
        root.AppendElement("b");
        root.AppendText("y");

        await Assert.That(ImmutableModelTests.Describe(document.Freeze().Document)).IsEqualTo("#document[a[x,b[],y]]");
    }

    [Test]
    public async Task Limits_BoundDepthAttributesAndTextLength(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var limits = XmlReaderLimits
            .Default.WithMaxElementDepth(2)
            .WithMaxAttributesPerElement(1)
            .WithMaxTextNodeLength(4);
        var document = new XmlMutableDocument(limits);
        var root = document.SetRoot("a");
        var child = root.AppendElement("b");
        root.SetAttribute("x", "1");
        root.SetAttribute("x", "2"); // a replacement is not a new attribute
        root.AppendText("abc");

        var depth = Assert.Throws<XmlParseException>(() => child.AppendElement("c"));
        var attributes = Assert.Throws<XmlParseException>(() => root.SetAttribute("y", "1"));
        var text = Assert.Throws<XmlParseException>(() => child.AppendText("12345"));

        await Assert.That(depth.Diagnostic!.Code).IsEqualTo(XmlErrorCodes.XML1102);
        await Assert.That(attributes.Diagnostic!.Code).IsEqualTo(XmlErrorCodes.XML1103);
        await Assert.That(text.Diagnostic!.Code).IsEqualTo(XmlErrorCodes.XML1107);
    }

    [Test]
    public async Task EditingARemovedNode_StillWorks_ButDoesNotReachTheDocument(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = new XmlMutableDocument();
        var root = document.SetRoot("a");
        var b = root.AppendElement("b");
        b.Remove();

        b.AppendElement("inside");

        await Assert.That(ImmutableModelTests.Describe(document.Freeze().Document)).IsEqualTo("#document[a[]]");
    }

    [Test]
    public async Task Freeze_ResolvesPrefixConflicts_AndKeepsTheXmlPrefix(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = new XmlMutableDocument();
        var root = document.SetRoot("a", Ns, "p");
        root.SetAttribute("one", "1", "urn:other", "p"); // "p" is bound to Ns on this element: a new prefix is chosen
        root.SetAttribute("two", "2", "urn:other"); // reuses the prefix that was just declared
        root.SetAttribute("lang", "en", "http://www.w3.org/XML/1998/namespace");
        var child = root.AppendElement("b");
        child.SetAttribute("three", "3", "urn:other"); // the binding is in scope, so the child declares nothing

        var tree = document.Freeze();
        var a = tree.Document.FirstChild;
        var first = a.FirstAttribute;
        var second = first.NextAttribute;
        var lang = second.NextAttribute;

        await Assert.That(tree.Names.GetString(first.Name.NamespaceUri)).IsEqualTo("urn:other");
        await Assert.That(tree.Names.GetString(first.Name.Prefix)).IsNotEqualTo("p");
        await Assert.That(second.Name.Prefix).IsEqualTo(first.Name.Prefix);
        await Assert.That(tree.Names.GetString(lang.Name.Prefix)).IsEqualTo("xml");
        await Assert.That(a.FirstChild.FirstNamespace.IsEmpty).IsFalse(); // inherited rows
        await Assert
            .That(tree.Names.GetString(a.FirstChild.FirstAttribute.Name.Prefix))
            .IsEqualTo(tree.Names.GetString(first.Name.Prefix));
    }
}
