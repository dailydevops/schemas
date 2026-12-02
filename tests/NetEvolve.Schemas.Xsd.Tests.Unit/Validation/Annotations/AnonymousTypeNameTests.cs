namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Annotations;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;

public sealed class AnonymousTypeNameTests
{
    private const string Prefix = "urn:netevolve:schemas:xsd:anonymous:";

    // The numbering is one sequence per document in start-tag order: a's complex type, its nested simple type, then b's.
    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:element name="r">
            <xs:complexType>
              <xs:sequence>
                <xs:element name="a">
                  <xs:complexType>
                    <xs:sequence>
                      <xs:element name="n">
                        <xs:simpleType><xs:restriction base="xs:integer"/></xs:simpleType>
                      </xs:element>
                    </xs:sequence>
                  </xs:complexType>
                </xs:element>
                <xs:element name="b">
                  <xs:simpleType><xs:restriction base="xs:string"/></xs:simpleType>
                </xs:element>
              </xs:sequence>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private const string Instance = "<r><a><n>1</n></a><b>x</b></r>";

    [Test]
    public async Task TypeName_AnonymousTypes_AreNumberedInDocumentOrderPerDocument(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (r, a, n, b) = await NamesAsync(Schema, "urn:test:a.xsd", cancellationToken);

        await Assert.That(r.IsAnonymous).IsTrue();
        await Assert.That(r.NamespaceName).IsEqualTo($"{Prefix}urn%3Atest%3Aa.xsd");
        await Assert.That(r.LocalName).IsEqualTo("type-1");
        await Assert.That(a.LocalName).IsEqualTo("type-2");
        await Assert.That(n.LocalName).IsEqualTo("type-3");
        await Assert.That(b.LocalName).IsEqualTo("type-4");
    }

    [Test]
    public async Task TypeName_AnonymousType_IsStableAcrossBuilds(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (_, _, _, first) = await NamesAsync(Schema, "urn:test:a.xsd", cancellationToken);
        var (_, _, _, second) = await NamesAsync(Schema, "urn:test:a.xsd", cancellationToken);

        await Assert.That(second).IsEqualTo(first);
    }

    [Test]
    public async Task TypeName_AnonymousType_WithoutSystemId_HasTheEmptyDocument(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (r, _, _, _) = await NamesAsync(Schema, null, cancellationToken);

        await Assert.That(r.IsAnonymous).IsTrue();
        await Assert.That(r.LocalName).StartsWith("type-");
        await Assert.That(r.NamespaceName).StartsWith(Prefix);
    }

    [Test]
    public async Task TypeName_AnonymousType_WithAVeryLongSystemId_EscapesEveryCharacter(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var systemId = "data:application/xml," + new string('a', 70_000);
        var (r, _, _, _) = await NamesAsync(Schema, systemId, cancellationToken);

        await Assert
            .That(r.NamespaceName)
            .IsEqualTo(Prefix + "data%3Aapplication%2Fxml%2C" + new string('a', 70_000));
    }

    [Test]
    public async Task TypeName_AnonymousType_WithALoneSurrogateAndNonAscii_EscapesTheUtf8Octets(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (r, _, _, _) = await NamesAsync(Schema, "urn:t:\u00e4-\ud800-\ud83d\ude00~_.", cancellationToken);

        await Assert.That(r.NamespaceName).IsEqualTo(Prefix + "urn%3At%3A%C3%A4-%EF%BF%BD-%F0%9F%98%80~_.");
    }

    private static async Task<(XsdTypeName R, XsdTypeName A, XsdTypeName N, XsdTypeName B)> NamesAsync(
        string schema,
        string? systemId,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await SchemaValidator
            .ForXsd()
            .AddSchema(schema.AsMemory(), systemId)
            .BuildAsync(cancellationToken);
        var annotated = validator.ValidateTree(XmlDocumentLoader.Load(Instance.AsSpan()), cancellationToken);
        var r = annotated.Document.Document.FirstChild;
        var a = r.FirstChild;
        var b = a.NextSibling;

        return (Of(r), Of(a), Of(a.FirstChild), Of(b));

        XsdTypeName Of(XmlNode node)
        {
            _ = annotated.TryGetAnnotation(node, out var annotation);
            return annotation.TypeName;
        }
    }
}
