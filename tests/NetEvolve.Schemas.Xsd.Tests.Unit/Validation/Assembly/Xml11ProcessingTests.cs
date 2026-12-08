namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Assembly;

using System.Threading.Tasks;

public class Xml11ProcessingTests
{
    private const string Instance = "<?xml version=\"1.1\"?><root xmlns=\"urn:t\"><item>1</item></root>";

    private static IXsdValidator Build(bool? xml11)
    {
        var builder = SchemaValidator.ForXsd().AddSchema(AssemblyFixture.Schema.AsMemory(), AssemblyFixture.SchemaId);
        if (xml11 is { } value)
        {
            _ = builder.WithXml11Processing(value);
        }

        return builder.Build();
    }

    private static IXsdValidator BuildXml11(string schema) =>
        SchemaValidator
            .ForXsd()
            .AddSchema(schema.AsMemory(), AssemblyFixture.SchemaId)
            .WithXml11Processing(true)
            .Build();

    [Test]
    public async Task WithXml11Processing_ReturnsTheSameBuilder()
    {
        var builder = SchemaValidator.ForXsd();

        await Assert.That(builder.WithXml11Processing(true)).IsSameReferenceAs(builder);
    }

    [Test]
    [Arguments(null)]
    [Arguments(false)]
    public async Task Validate_Xml11Declaration_IsRejectedByDefault(bool? xml11)
    {
        var result = AssemblyFixture.Run(Build(xml11), Instance);

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[^1].Code.Number).IsBetween(1000, 1999);
    }

    [Test]
    public async Task Validate_Xml11DeclarationWithTheOption_IsRead()
    {
        var result = AssemblyFixture.Run(Build(true), Instance);

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task Validate_Xml10Declaration_IsReadWithAndWithoutTheOption()
    {
        const string xml10 = "<?xml version=\"1.0\"?><root xmlns=\"urn:t\"><item>1</item></root>";

        await Assert.That(AssemblyFixture.Run(Build(null), xml10).IsValid).IsTrue();
        await Assert.That(AssemblyFixture.Run(Build(true), xml10).IsValid).IsTrue();
    }

    [Test]
    public async Task Validate_ControlCharacterReference_IsAcceptedOnlyInAnXml11Instance()
    {
        const string body = "<root xmlns=\"urn:t\"><item>1</item><s>a&#x07;b</s></root>";
        var schema = AssemblyFixture.WrapSchema(
            """
            <xs:element name="root"><xs:complexType><xs:sequence>
              <xs:element name="item" type="xs:int"/><xs:element name="s" type="xs:string"/>
            </xs:sequence></xs:complexType></xs:element>
            """
        );
        var validator = BuildXml11(schema);

        await Assert.That(AssemblyFixture.Run(validator, "<?xml version=\"1.1\"?>" + body).IsValid).IsTrue();
        await Assert.That(AssemblyFixture.Run(validator, "<?xml version=\"1.0\"?>" + body).IsValid).IsFalse();
    }
}
