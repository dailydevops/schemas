namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.SchemaLocation;

using System.Threading.Tasks;
using NetEvolve.Schemas.Xsd.Tests.Unit.Composition;

public class HintImportTests
{
    private const string NsA = "urn:a";
    private const string NsB = "urn:b";

    private const string SchemaA =
        "<xs:schema xmlns:xs=\""
        + HintFixture.Xs
        + "\" targetNamespace=\""
        + NsA
        + "\"><xs:complexType name=\"foo\"><xs:sequence><xs:element name=\"x\" type=\"xs:int\"/></xs:sequence></xs:complexType></xs:schema>";

    private const string SchemaB =
        "<xs:schema xmlns:xs=\""
        + HintFixture.Xs
        + "\" xmlns:a=\""
        + NsA
        + "\" targetNamespace=\""
        + NsB
        + "\"><xs:import namespace=\""
        + NsA
        + "\" schemaLocation=\"a.xsd\"/><xs:element name=\"root\" type=\"a:foo\"/></xs:schema>";

    [Test]
    public async Task Hints_SecondDocumentImportsTheFirst_IsNotADuplicate()
    {
        var resolver = new MapResolver().Add("file:///a.xsd", SchemaA).Add("file:///b.xsd", SchemaB);
        var validator = HintFixture.Build(resolver);

        var result = HintFixture.Run(
            validator,
            "<b:root xmlns:b=\""
                + NsB
                + "\" xmlns:xsi=\""
                + HintFixture.Xsi
                + "\" xsi:schemaLocation=\""
                + NsA
                + " a.xsd "
                + NsB
                + " b.xsd\"><x>1</x></b:root>"
        );

        await Assert.That(HintFixture.Errors(result)).IsEmpty();
    }
}
