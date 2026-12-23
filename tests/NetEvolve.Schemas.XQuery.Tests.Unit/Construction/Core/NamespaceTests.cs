namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Core;

using NetEvolve.Schemas.XQuery.Construction.Core;
using static ConstructionTestSupport;

public class NamespaceTests
{
    [Test]
    public async Task Element_WithAnUndeclaredPrefix_DeclaresTheNamespace()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a", "p", "urn:p"));
        sink.EndElement();

        var element = sink.Complete();

        await Assert.That(element.InScope()).IsEquivalentTo(["p=urn:p"]);
    }

    [Test]
    public async Task Attribute_WithAnUndeclaredPrefix_DeclaresTheNamespaceOnItsElement()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.Attribute(sink.N("x", "p", "urn:p"), "1");
        sink.EndElement();

        var element = sink.Complete();

        await Assert.That(element.InScope()).IsEquivalentTo(["p=urn:p"]);
        await Assert.That(element.Dump()).IsEqualTo("<a p:x=\"1\"></a>");
    }

    [Test]
    public async Task Child_ReusingTheBindingOfItsParent_DeclaresNothingNew()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a", "p", "urn:p"));
        sink.StartElement(sink.N("b", "p", "urn:p"));
        sink.EndElement();
        sink.EndElement();

        var child = sink.Complete().FirstChild;

        await Assert.That(child.InScope()).IsEquivalentTo(["p=urn:p"]);
    }

    [Test]
    public async Task Element_InNoNamespaceBelowADefaultNamespace_UndeclaresIt()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a", "", "urn:d"));
        sink.StartElement(sink.N("b"));
        sink.EndElement();
        sink.EndElement();

        var root = sink.Complete();

        await Assert.That(root.InScope()).IsEquivalentTo(["=urn:d"]);
        await Assert.That(root.FirstChild.InScope()).IsEmpty();
    }

    [Test]
    public async Task Attribute_WithANamespaceAndNoPrefix_GetsAGeneratedPrefix()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a", "", "urn:d"));
        sink.Attribute(sink.N("x", "", "urn:x"), "1");
        sink.EndElement();

        var element = sink.Complete();
        var attribute = element.FirstAttribute;

        await Assert.That(attribute.Name.Prefix.IsEmpty).IsFalse();
        await Assert.That(element.InScope().Length).IsEqualTo(2);
    }

    [Test]
    public async Task Attribute_WithAPrefixBoundToAnotherNamespaceOnTheElement_GetsAnotherPrefix()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a", "p", "urn:one"));
        sink.Attribute(sink.N("x", "p", "urn:two"), "1");
        sink.EndElement();

        var element = sink.Complete();
        var attribute = element.FirstAttribute;
        var names = element.Tree!.Names;

        await Assert.That(names.GetString(attribute.Name.NamespaceUri)).IsEqualTo("urn:two");
        await Assert.That(attribute.Name.Prefix == element.Name.Prefix).IsFalse();
        await Assert.That(element.InScope().Length).IsEqualTo(2);
    }

    [Test]
    public async Task CopyNode_WithPreserve_KeepsTheNamespacesOfTheSource()
    {
        var source = SourceTree().Child(0).Child(0); // p:c below r, which declares p and q
        using var sink = NewSink(preserve: true);
        sink.StartElement(sink.N("a"));
        sink.CopyNode(source);
        sink.EndElement();

        var copy = sink.Complete().FirstChild;

        await Assert.That(copy.InScope()).IsEquivalentTo(["p=urn:p", "q=urn:q"]);
    }

    [Test]
    public async Task CopyNode_WithNoPreserve_KeepsOnlyTheNamespacesTheNamesNeed()
    {
        var source = SourceTree().Child(0).Child(0);
        using var sink = NewSink(preserve: false);
        sink.StartElement(sink.N("a"));
        sink.CopyNode(source);
        sink.EndElement();

        var copy = sink.Complete().FirstChild;

        await Assert.That(copy.InScope()).IsEquivalentTo(["p=urn:p"]);
        await Assert.That(copy.Dump()).IsEqualTo("<p:c p:a=\"1\">[t]</p:c>");
    }

    [Test]
    public async Task CopyNode_WithInherit_TakesTheNamespacesOfTheNewParent()
    {
        var source = SourceTree().Child(0).Child(0);
        using var sink = NewSink(preserve: false, inherit: true);
        sink.StartElement(sink.N("a", "z", "urn:z"));
        sink.CopyNode(source);
        sink.EndElement();

        var copy = sink.Complete().FirstChild;

        await Assert.That(copy.InScope()).IsEquivalentTo(["p=urn:p", "z=urn:z"]);
    }

    [Test]
    public async Task CopyNode_WithNoInherit_LeavesTheNamespacesOfTheNewParentOut()
    {
        var source = SourceTree().Child(0).Child(0);
        using var sink = NewSink(preserve: false, inherit: false);
        sink.StartElement(sink.N("a", "z", "urn:z"));
        sink.CopyNode(source);
        sink.EndElement();

        var copy = sink.Complete().FirstChild;

        await Assert.That(copy.InScope()).IsEquivalentTo(["p=urn:p"]);
    }

    [Test]
    public async Task CopyNode_WithPreserveAndNoInherit_KeepsTheSourceNamespacesButNotTheParentOnes()
    {
        var source = SourceTree().Child(0).Child(0);
        using var sink = NewSink(preserve: true, inherit: false);
        sink.StartElement(sink.N("a", "z", "urn:z"));
        sink.CopyNode(source);
        sink.EndElement();

        var copy = sink.Complete().FirstChild;

        await Assert.That(copy.InScope()).IsEquivalentTo(["p=urn:p", "q=urn:q"]);
    }

    [Test]
    public async Task ConstructedChild_AlwaysInheritsTheNamespacesOfItsParent()
    {
        using var sink = NewSink(preserve: false, inherit: false);
        sink.StartElement(sink.N("a", "z", "urn:z"));
        sink.StartElement(sink.N("b"));
        sink.EndElement();
        sink.EndElement();

        var child = sink.Complete().FirstChild;

        await Assert.That(child.InScope()).Contains("z=urn:z");
    }
}
