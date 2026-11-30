namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.SchemaLocation;

using System.Threading.Tasks;
using NetEvolve.Schemas.Xsd.Tests.Unit.Composition;

public class HintSubstitutionTests
{
    private const string Head =
        "<xs:schema xmlns:xs=\""
        + HintFixture.Xs
        + "\" xmlns=\"urn:a\" targetNamespace=\"urn:a\">"
        + "<xs:element name=\"root\"><xs:complexType><xs:sequence><xs:element ref=\"head\"/></xs:sequence></xs:complexType></xs:element>"
        + "<xs:element name=\"head\" type=\"xs:string\"/></xs:schema>";

    private const string Member =
        "<xs:schema xmlns:xs=\""
        + HintFixture.Xs
        + "\" xmlns:a=\"urn:a\" targetNamespace=\"urn:b\">"
        + "<xs:import namespace=\"urn:a\" schemaLocation=\"a.xsd\"/>"
        + "<xs:element name=\"member\" type=\"xs:string\" substitutionGroup=\"a:head\"/></xs:schema>";

    [Test]
    public async Task Hint_MemberOfAnImportedHead_IsAcceptedWhereTheHeadIsExpected()
    {
        var resolver = new MapResolver().Add("file:///b.xsd", Member).Add("file:///a.xsd", Head);
        var validator = HintFixture.Build(resolver);
        var instance =
            "<a:root xmlns:a=\"urn:a\" xmlns:b=\"urn:b\" xmlns:xsi=\""
            + HintFixture.Xsi
            + "\" xsi:schemaLocation=\"urn:b b.xsd\"><b:member>x</b:member></a:root>";

        var result = HintFixture.Run(validator, instance);

        await Assert.That(HintFixture.Errors(result)).IsEmpty();
    }

    [Test]
    public async Task Hint_MemberOfAnEarlierHintHead_IsAcceptedWhereTheHeadIsExpected()
    {
        var resolver = new MapResolver().Add("file:///b.xsd", Member).Add("file:///a.xsd", Head);
        var validator = HintFixture.Build(resolver);
        var instance =
            "<a:root xmlns:a=\"urn:a\" xmlns:b=\"urn:b\" xmlns:xsi=\""
            + HintFixture.Xsi
            + "\" xsi:schemaLocation=\"urn:a a.xsd urn:b b.xsd\"><b:member>x</b:member></a:root>";

        var result = HintFixture.Run(validator, instance);

        await Assert.That(HintFixture.Errors(result)).IsEmpty();
    }

    [Test]
    public async Task Hint_MemberOfAnEarlierHintHeadOnALaterElement_IsAcceptedWhereTheHeadIsExpected()
    {
        var resolver = new MapResolver().Add("file:///b.xsd", Member).Add("file:///a.xsd", Head);
        var validator = HintFixture.Build(resolver);
        var instance =
            "<a:root xmlns:a=\"urn:a\" xmlns:b=\"urn:b\" xmlns:xsi=\""
            + HintFixture.Xsi
            + "\" xsi:schemaLocation=\"urn:a a.xsd\"><b:member xsi:schemaLocation=\"urn:b b.xsd\">x</b:member></a:root>";

        var result = HintFixture.Run(validator, instance);

        await Assert.That(HintFixture.Errors(result)).IsEmpty();
    }
}
