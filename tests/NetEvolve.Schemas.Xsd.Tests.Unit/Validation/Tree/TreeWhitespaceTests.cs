namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Tree;

using System.Threading;

/// <summary>The annotated tree drops whitespace-only text of element-only content, as the PSVI mapping of the data model does (#2478).</summary>
public class TreeWhitespaceTests
{
    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:element name="root">
            <xs:complexType>
              <xs:sequence>
                <xs:element name="a" type="xs:string"/>
                <xs:element name="m">
                  <xs:complexType mixed="true">
                    <xs:sequence><xs:element name="x" type="xs:string" minOccurs="0"/></xs:sequence>
                  </xs:complexType>
                </xs:element>
              </xs:sequence>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    [Test]
    public async Task Validate_ElementOnlyContent_DropsWhitespaceOnlyText(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var input = TreeFixture.Load("<root>\n  <a> x </a>\n  <m> <x/> </m>\n</root>");

        var result = TreeFixture.Validator(Schema).Validate(input.Document, cancellationToken);

        await Assert.That(TreeFixture.Element(result.Document, "root").StringValue).IsEqualTo(" x   ");
        await Assert.That(TreeFixture.Element(result.Document, "a").StringValue).IsEqualTo(" x ");
        await Assert.That(TreeFixture.Element(result.Document, "m").StringValue).IsEqualTo("  ");
    }
}
