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

    // The first outer element is open on the program that the hint on its own child makes stale; the second one is matched by the
    // rebuilt program, which has a new pool index. The item type is not stale and has pooled runs of its own, which the new index
    // must not share, and the pool arrays must have grown for it.
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Hint_RebuiltProgramWhileTheFrameIsOpenOnTheOldOne_KeepsPoolsAndMatchesTheMemberLater(
        bool allGroup
    )
    {
        var outer = allGroup
            ? "<xs:all><xs:element ref=\"head\"/><xs:element ref=\"item\"/></xs:all>"
            : "<xs:sequence><xs:element ref=\"head\" maxOccurs=\"3\"/><xs:element ref=\"item\" maxOccurs=\"3\"/></xs:sequence>";
        var headSchema =
            "<xs:schema xmlns:xs=\""
            + HintFixture.Xs
            + "\" xmlns=\"urn:a\" targetNamespace=\"urn:a\">"
            + "<xs:element name=\"list\"><xs:complexType><xs:sequence><xs:element ref=\"outer\" maxOccurs=\"unbounded\"/></xs:sequence></xs:complexType></xs:element>"
            + "<xs:element name=\"outer\"><xs:complexType>"
            + outer
            + "</xs:complexType></xs:element>"
            + "<xs:element name=\"item\"><xs:complexType><xs:sequence><xs:element name=\"leaf\" form=\"qualified\" type=\"xs:string\" maxOccurs=\"3\"/></xs:sequence></xs:complexType></xs:element>"
            + "<xs:element name=\"head\" type=\"xs:string\"/></xs:schema>";
        var resolver = new MapResolver().Add("file:///b.xsd", Member).Add("file:///a.xsd", headSchema);
        var validator = HintFixture.Build(resolver);
        var instance =
            "<a:list xmlns:a=\"urn:a\" xmlns:b=\"urn:b\" xmlns:xsi=\""
            + HintFixture.Xsi
            + "\" xsi:schemaLocation=\"urn:a a.xsd\">"
            + "<a:outer><a:head xsi:schemaLocation=\"urn:b b.xsd\">x</a:head><a:item><a:leaf>1</a:leaf></a:item></a:outer>"
            + "<a:outer><b:member>y</b:member><a:item><a:leaf>2</a:leaf></a:item></a:outer>"
            + "<a:outer><a:head>z</a:head><a:item><a:leaf>3</a:leaf></a:item></a:outer></a:list>";

        var result = HintFixture.Run(validator, instance);

        await Assert.That(HintFixture.Errors(result)).IsEmpty();
    }
}
