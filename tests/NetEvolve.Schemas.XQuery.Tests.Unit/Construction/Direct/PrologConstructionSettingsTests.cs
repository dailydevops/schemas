namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Direct;

using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Core;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Direct.DirectTestSupport;

/// <summary>The prolog settings base-uri and copy-namespaces reach the nodes that the constructors build.</summary>
public class PrologConstructionSettingsTests
{
    [Test]
    public async Task DirectElement_TakesTheDeclaredBaseUri()
    {
        var (node, code) = EvalNode("declare base-uri \"http://example.test/base/\"; <a/>");

        await Assert.That(code).IsEqualTo(string.Empty);
        await Assert.That(node!.Value.BaseUri?.OriginalString).IsEqualTo("http://example.test/base/");
    }

    [Test]
    public async Task DirectElement_XmlBaseIsResolvedAgainstTheDeclaredBaseUri()
    {
        var (node, _) = EvalNode("declare base-uri \"http://example.test/base/\"; <a xml:base=\"rel\"/>");

        await Assert.That(node!.Value.BaseUri?.OriginalString).IsEqualTo("http://example.test/base/rel");
    }

    [Test]
    public async Task DirectElement_ChildTakesTheBaseUriThroughItsParent()
    {
        var (node, _) = EvalNode("declare base-uri \"http://example.test/base/\"; <a xml:base=\"rel\"><b/></a>");

        await Assert.That(node!.Value.FirstChild.BaseUri?.OriginalString).IsEqualTo("http://example.test/base/rel");
    }

    [Test]
    public async Task ComputedDocument_TakesTheDeclaredBaseUri()
    {
        var (node, _) = EvalNode("declare base-uri \"http://example.test/doc\"; document { <a/> }");

        await Assert.That(node!.Value.BaseUri?.OriginalString).IsEqualTo("http://example.test/doc");
    }

    [Test]
    public async Task ComputedElement_TakesTheDeclaredBaseUri()
    {
        var (node, _) = EvalNode("declare base-uri \"http://example.test/el\"; element a { 1 }");

        await Assert.That(node!.Value.BaseUri?.OriginalString).IsEqualTo("http://example.test/el");
    }

    [Test]
    public async Task UserFunctionBody_TakesTheDeclaredBaseUri()
    {
        var (node, code) = EvalNode(
            "declare base-uri \"http://example.test/fn\"; declare function local:make() { <a/> }; local:make()"
        );

        await Assert.That(code).IsEqualTo(string.Empty);
        await Assert.That(node!.Value.BaseUri?.OriginalString).IsEqualTo("http://example.test/fn");
    }

    [Test]
    public async Task NoPreserve_DropsTheNamespacesOfACopiedElement()
    {
        var (node, _) = EvalNode(
            "declare copy-namespaces no-preserve, inherit; <doc><a>{<b xmlns:p=\"urn:p\"/>}</a></doc>"
        );

        var b = node!.Value.FirstChild.FirstChild;

        await Assert.That(b.InScope()).DoesNotContain("p=urn:p");
    }

    [Test]
    public async Task NoPreserve_AnAttributeOfADescendant_KeepsItsPrefix()
    {
        var (node, _) = EvalNode(
            "declare copy-namespaces no-preserve, inherit; "
                + "<w xmlns:p=\"urn:w\">{ <q:b xmlns:q=\"urn:q\"><c p:a=\"1\" xmlns:p=\"urn:p\"/></q:b> }</w>"
        );

        var c = node!.Value.FirstChild.FirstChild;

        await Assert.That(c.InScope()).Contains("p=urn:p");
    }

    [Test]
    [Arguments("inherit", "w=urn:w")]
    [Arguments("no-inherit", "")]
    public async Task NoPreserve_DescendantsOfACopy_DoNotTakeTheNamespacesThatTheirCopiedParentNeeds(
        string mode,
        string expected
    )
    {
        var (node, _) = EvalNode(
            $"declare copy-namespaces no-preserve, {mode}; "
                + "<w:r xmlns:w=\"urn:w\">{ <n:b xmlns:n=\"urn:n\"><c><d/></c></n:b> }</w:r>"
        );

        var copy = node!.Value.FirstChild;

        await Assert.That(copy.InScope()).Contains("n=urn:n");
        await Assert.That(string.Join(",", copy.FirstChild.InScope())).IsEqualTo(expected);
        await Assert.That(string.Join(",", copy.FirstChild.FirstChild.InScope())).IsEqualTo(expected);
    }

    [Test]
    public async Task NoPreserve_Inherit_DoesNotReplaceTheBindingsThatADescendantNeedsForItself()
    {
        var (node, _) = EvalNode(
            "declare copy-namespaces no-preserve, inherit; "
                + "<p:w xmlns:p=\"urn:w\" xmlns=\"urn:d\">{ <q:b xmlns:q=\"urn:q\">"
                + "<p:c xmlns:p=\"urn:p\"/><q:d p:a=\"1\" xmlns:p=\"urn:p\"/></q:b> }</p:w>"
        );

        var c = node!.Value.FirstChild.FirstChild;

        await Assert.That(c.InScope()).Contains("p=urn:p");
        await Assert.That(c.InScope()).DoesNotContain("p=urn:w");
        await Assert.That(c.NextSibling.InScope()).Contains("p=urn:p");
        await Assert.That(c.NextSibling.InScope()).DoesNotContain("p=urn:w");
    }

    [Test]
    public async Task Preserve_KeepsTheNamespacesOfACopiedElement()
    {
        var (node, _) = EvalNode(
            "declare copy-namespaces preserve, inherit; <doc><a>{<b xmlns:p=\"urn:p\"/>}</a></doc>"
        );

        var b = node!.Value.FirstChild.FirstChild;

        await Assert.That(b.InScope()).Contains("p=urn:p");
    }

    [Test]
    public async Task NoInherit_DoesNotTakeTheNamespacesOfTheNewParent()
    {
        var (node, _) = EvalNode(
            "declare copy-namespaces preserve, no-inherit; let $b := <b/> return <doc xmlns:q=\"urn:q\">{$b}</doc>"
        );

        var b = node!.Value.FirstChild;

        await Assert.That(b.InScope()).DoesNotContain("q=urn:q");
    }

    [Test]
    public async Task Inherit_TakesTheNamespacesOfTheNewParent()
    {
        var (node, _) = EvalNode(
            "declare copy-namespaces preserve, inherit; let $b := <b/> return <doc xmlns:q=\"urn:q\">{$b}</doc>"
        );

        var b = node!.Value.FirstChild;

        await Assert.That(b.InScope()).Contains("q=urn:q");
    }

    [Test]
    public async Task NoInherit_KeepsTheBoundaryWhenTheTreeIsCopiedAgain()
    {
        var (node, _) = EvalNode(
            "declare copy-namespaces preserve, no-inherit; "
                + "let $e1 := <e1 xmlns:a=\"urn:a\"/> let $e2 := <e2 xmlns:b=\"urn:b\">{$e1}</e2> "
                + "return <e3 xmlns:c=\"urn:c\">{$e2}</e3>"
        );

        var e1 = node!.Value.FirstChild.FirstChild;

        await Assert.That(e1.InScope()).Contains("a=urn:a");
        await Assert.That(e1.InScope()).DoesNotContain("b=urn:b");
        await Assert.That(e1.InScope()).DoesNotContain("c=urn:c");
    }

    [Test]
    [Arguments("comment { \"c\" }")]
    [Arguments("processing-instruction t { \"d\" }")]
    [Arguments("attribute n { \"v\" }")]
    public async Task ParentlessNode_OtherThanElementAndDocument_HasNoBaseUri(string constructor)
    {
        var (node, code) = EvalNode("declare base-uri \"http://example.test/x\"; " + constructor);

        await Assert.That(code).IsEqualTo(string.Empty);
        await Assert.That(node!.Value.BaseUri).IsNull();
    }

    [Test]
    public async Task ComputedElement_InsideADirectConstructor_HasItsNamespacesInScope()
    {
        var (node, code) = EvalNode("<e xmlns:p=\"urn:p\">{ count(in-scope-prefixes(element f {()})) }</e>");

        await Assert.That(code).IsEqualTo(string.Empty);
        await Assert.That(node!.Value.StringValue).IsEqualTo("2");
    }
}
