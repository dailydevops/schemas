namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:element-with-id</c> reads the ID typing of element content from the annotation source of the context, and the ID attributes of the document type (#91).</summary>
public class ElementWithIdTests
{
    private const string Typed =
        "<r><p n=\"1\"><k>a</k></p><p n=\"2\"><k>b</k><k>c</k></p><p n=\"3\"><n>b</n></p><p n=\"4\"><k>a</k></p></r>";

    private const string WithDtd =
        "<!DOCTYPE r [<!ELEMENT r ANY><!ATTLIST item id ID #IMPLIED>]>"
        + "<r><item id=\"x\" n=\"1\"/><p n=\"2\"><k>y</k></p></r>";

    private static string Run(string xml, IdAnnotations? annotations, string[] arguments)
    {
        using var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(DocumentsHarness.LoadWithDtd(xml)));
        if (annotations is not null)
        {
            context.Annotations = annotations;
        }

        return DocumentsHarness.RunFunction(
            "element-with-id",
            XPathVersion.V31,
            XPathHostRequirements.None,
            context,
            arguments
        );
    }

    private static string Numbers(string xml, IdAnnotations? annotations, string id)
    {
        using var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(DocumentsHarness.LoadWithDtd(xml)));
        if (annotations is not null)
        {
            context.Annotations = annotations;
        }

        return DocumentsHarness.Run(
            $"element-with-id('{id}')/@n/string()",
            context,
            XPathVersion.V31,
            XPathHostRequirements.None
        );
    }

    [Test]
    [Arguments(XPathVersion.V30, true)]
    [Arguments(XPathVersion.V31, true)]
    [Arguments(XPathVersion.V20, false)]
    public async Task Registration_IsLimitedToXPath3(XPathVersion version, bool expected) =>
        await Assert.That(DocumentsHarness.TryResolve("element-with-id", 1, out _, version)).IsEqualTo(expected);

    [Test]
    public async Task ElementWithId_ReturnsTheParentOfAnElementOfTypeId()
    {
        var annotations = new IdAnnotations(("k", "ID"));

        await Assert.That(Numbers(Typed, annotations, "b")).IsEqualTo("2");
        await Assert.That(Numbers(Typed, annotations, "c")).IsEqualTo("2");
        await Assert.That(Numbers(Typed, annotations, "zz")).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task ElementWithId_AnElementOfTheBaseTypeOfId_IsNoId() =>
        await Assert.That(Numbers(Typed, new IdAnnotations(("k", "NCName")), "b")).IsEqualTo(string.Empty);

    [Test]
    public async Task ElementWithId_AnElementOfAnotherType_IsNoId()
    {
        var annotations = new IdAnnotations(("k", "ID"), ("n", "string"));

        await Assert.That(Numbers(Typed, annotations, "b")).IsEqualTo("2");
    }

    [Test]
    public async Task ElementWithId_OfSeveralElementsWithTheSameId_ReturnsTheFirstInDocumentOrder() =>
        await Assert.That(Numbers(Typed, new IdAnnotations(("k", "ID")), "a")).IsEqualTo("1");

    [Test]
    public async Task ElementWithId_WithSeveralTokens_ReturnsTheElementsInDocumentOrderWithoutDuplicates()
    {
        var annotations = new IdAnnotations(("k", "ID"));
        using var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(DocumentsHarness.LoadWithDtd(Typed)));
        context.Annotations = annotations;

        var result = DocumentsHarness.Run(
            "element-with-id(('c b', 'a b'))/@n/string()",
            context,
            XPathVersion.V31,
            XPathHostRequirements.None
        );

        await Assert.That(result).IsEqualTo("1|2");
    }

    [Test]
    public async Task ElementWithId_AnIdAttributeOfTheDocumentType_ReturnsItsElement()
    {
        var annotations = new IdAnnotations(("k", "ID"));

        await Assert.That(Numbers(WithDtd, annotations, "x")).IsEqualTo("1");
        await Assert.That(Numbers(WithDtd, annotations, "y")).IsEqualTo("2");
    }

    [Test]
    public async Task ElementWithId_WithoutAnnotations_KnowsTheIdAttributesOnly()
    {
        await Assert.That(Numbers(WithDtd, null, "x")).IsEqualTo("1");
        await Assert.That(Numbers(WithDtd, null, "y")).IsEqualTo(string.Empty);
        await Assert.That(Numbers(Typed, null, "b")).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task ElementWithId_ResultsAreStableAcrossCalls()
    {
        var annotations = new IdAnnotations(("k", "ID"));

        await Assert.That(Numbers(Typed, annotations, "b")).IsEqualTo(Numbers(Typed, annotations, "b"));
    }

    [Test]
    public async Task ElementWithId_EmptyArgument_GivesTheEmptySequence() =>
        await Assert.That(Run(Typed, new IdAnnotations(("k", "ID")), ["()"])).IsEqualTo(string.Empty);

    [Test]
    public async Task ElementWithId_WithoutAContextItem_RaisesXPDY0002()
    {
        using var context = new XPathEvaluationContext();

        var result = DocumentsHarness.RunFunction(
            "element-with-id",
            XPathVersion.V31,
            XPathHostRequirements.None,
            context,
            "a"
        );

        await Assert.That(result).IsEqualTo("error:XPDY0002");
    }
}
