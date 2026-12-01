namespace NetEvolve.Schemas.Schematron.Tests.Integration.Goldens.Scapval;

using System.Xml.Linq;

public class ScapvalTemplateTests
{
    private const string Header =
        "<template xmlns='http://csrc.nist.gov/ns/decima/template/1.0' xmlns:a='urn:a' template='classpath:x.xml'>";

    private static XDocument Edit(string baseXml, string operations)
    {
        var document = XDocument.Parse(baseXml);
        ScapvalTemplate.Apply(document, XElement.Parse(Header + operations + "</template>"));
        return document;
    }

    [Test]
    public async Task Apply_Delete_RemovesEveryMatchingElement()
    {
        var document = Edit("<r xmlns:a='urn:a'><a:d/><a:d/><a:k/></r>", "<delete xpath='//a:d'/>");

        await Assert.That(document.Root!.Elements().Count()).IsEqualTo(1);
    }

    [Test]
    public async Task Apply_Delete_RemovesAnAttribute()
    {
        var document = Edit("<r xmlns:a='urn:a' a:x='1' y='2'/>", "<delete xpath='/r/@a:x'/>");

        await Assert.That(document.Root!.Attributes().Count(a => !a.IsNamespaceDeclaration)).IsEqualTo(1);
    }

    [Test]
    public async Task Apply_Delete_MatchesAnyNamespaceWithTheWildcardPrefix()
    {
        var document = Edit("<r xmlns:a='urn:a'><a:d/><d/></r>", "<delete xpath='//*:d'/>");

        await Assert.That(document.Root!.HasElements).IsFalse();
    }

    [Test]
    public async Task Apply_InsertChild_AppendsTheContentToEveryMatch()
    {
        var document = Edit(
            "<r xmlns:a='urn:a'><a:p/><a:p/></r>",
            "<insert-child xpath='//a:p'><a:c id='1'/><a:c id='2'/></insert-child>"
        );

        await Assert.That(document.Descendants().Count(e => e.Name.LocalName == "c")).IsEqualTo(4);
        await Assert
            .That(((XElement)document.Root!.FirstNode!).Elements().Select(e => e.Attribute("id")!.Value))
            .IsEquivalentTo(["1", "2"]);
    }

    [Test]
    public async Task Apply_Replace_SwapsEveryMatchForTheContent()
    {
        var document = Edit(
            "<r xmlns:a='urn:a'><a:p>1</a:p><a:p>2</a:p><a:k/></r>",
            "<replace xpath='//a:p'><a:c id='x'/></replace>"
        );

        await Assert.That(document.Root!.Elements().Select(e => e.Name.LocalName)).IsEquivalentTo(["c", "c", "k"]);
    }

    [Test]
    public async Task Apply_ModifyAttribute_SetsTheValueOfEveryMatchingAttribute()
    {
        var document = Edit(
            "<r xmlns:a='urn:a'><a:v op='x'/><a:v op='y'/></r>",
            "<modify-attribute xpath='//*:v/@op' value='bad'/>"
        );

        await Assert
            .That(document.Root!.Elements().Select(e => e.Attribute("op")!.Value))
            .IsEquivalentTo(["bad", "bad"]);
    }

    [Test]
    public async Task Apply_InsertSibling_PlacesTheContentAfterEveryMatch()
    {
        var document = Edit(
            "<r xmlns:a='urn:a'><a:p/><a:k/></r>",
            "<insert-sibling xpath='//a:p'><a:c/></insert-sibling>"
        );

        await Assert.That(document.Root!.Elements().Select(e => e.Name.LocalName)).IsEquivalentTo(["p", "c", "k"]);
        await Assert.That(document.Root!.Elements().ElementAt(1).Name.LocalName).IsEqualTo("c");
    }

    [Test]
    public async Task Apply_InsertSibling_WithBefore_PlacesTheContentBeforeTheMatch()
    {
        var document = Edit(
            "<r xmlns:a='urn:a'><a:p/><a:k/></r>",
            "<insert-sibling before='true' xpath='//a:k'><a:c/></insert-sibling>"
        );

        await Assert.That(document.Root!.Elements().ElementAt(1).Name.LocalName).IsEqualTo("c");
    }

    [Test]
    public async Task Apply_AddAttribute_SetsTheNamedAttributeOnEveryMatch()
    {
        var document = Edit(
            "<r xmlns:a='urn:a'><a:p/><a:p x='1'/></r>",
            "<add-attribute xpath='//a:p' name='negate' value='true'/>"
        );

        await Assert
            .That(document.Root!.Elements().Select(e => e.Attribute("negate")!.Value))
            .IsEquivalentTo(["true", "true"]);
    }

    [Test]
    public async Task Apply_UnknownOperation_Throws() =>
        _ = await Assert.That(() => Edit("<r/>", "<explode xpath='/r'/>")).Throws<NotSupportedException>();
}
