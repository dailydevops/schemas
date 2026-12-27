namespace NetEvolve.Schemas.Xsd.Tests.Unit.XPathSchema;

using System;
using System.Threading;
using System.Xml;
using System.Xml.Schema;
using System.Xml.XPath;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Interop;

/// <summary>The navigator over a validated tree reports the annotations of a real validation (#2702, slice 2).</summary>
public class XsdTypedNavigatorTests
{
    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:t="urn:example:typed"
                   targetNamespace="urn:example:typed" elementFormDefault="qualified">
          <xs:simpleType name="Percent">
            <xs:restriction base="xs:integer"><xs:minInclusive value="0"/><xs:maxInclusive value="100"/></xs:restriction>
          </xs:simpleType>
          <xs:simpleType name="SmallPercent">
            <xs:restriction base="t:Percent"><xs:maxInclusive value="10"/></xs:restriction>
          </xs:simpleType>
          <xs:simpleType name="Ints"><xs:list itemType="xs:integer"/></xs:simpleType>
          <xs:element name="root">
            <xs:complexType>
              <xs:sequence>
                <xs:element name="small" type="t:SmallPercent"/>
                <xs:element name="plain" type="xs:string"/>
                <xs:element name="when" type="xs:date"/>
                <xs:element name="list" type="t:Ints"/>
                <xs:element name="gone" type="xs:integer" nillable="true"/>
                <xs:element name="empty" type="t:Ints"/>
              </xs:sequence>
              <xs:attribute name="level" type="t:Percent"/>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private const string Instance =
        "<root xmlns='urn:example:typed' level='42'><small>7</small><plain>x</plain><when>2020-01-02</when>"
        + "<list>1 2 3</list><gone xmlns:xsi='http://www.w3.org/2001/XMLSchema-instance' xsi:nil='true'/><empty/></root>";

    private static readonly decimal[] Items = [1m, 2m, 3m];

    private static readonly IXsdValidator Validator = SchemaValidator
        .ForXsd()
        .AddSchema(Schema.AsMemory(), "file:///s.xsd")
        .Build();

    private static XPathNavigator Navigator()
    {
        var tree = XmlDocumentLoader.Load(Instance.AsSpan(), null, new Uri("file:///i.xml"));
        var result = Validator.ValidateTree(tree, CancellationToken.None);
        if (!result.Result.IsValid)
        {
            throw new InvalidOperationException("The fixture instance must be valid.");
        }

        return result.Document.CreateNavigator(XPathNavigatorOptions.Default.WithTypedDocument(result));
    }

    private static XPathNavigator Move(string name)
    {
        var navigator = Navigator();
        navigator.MoveToFirstChild();
        if (name.Length > 0)
        {
            var moved =
                name[0] == '@'
                    ? navigator.MoveToAttribute(name.Substring(1), string.Empty)
                    : navigator.MoveToChild(name, "urn:example:typed");
            if (!moved)
            {
                throw new InvalidOperationException(name);
            }
        }

        return navigator;
    }

    [Test]
    public async Task UserDefinedType_ReportsItsNearestBuiltInBase_AndTheValueOfThatType()
    {
        var small = Move("small");

        await Assert
            .That(small.SchemaInfo!.SchemaType!.QualifiedName)
            .IsEqualTo(new XmlQualifiedName("integer", "http://www.w3.org/2001/XMLSchema"));
        await Assert.That(small.SchemaInfo.Validity).IsEqualTo(XmlSchemaValidity.Valid);
        await Assert.That(small.TypedValue).IsEqualTo(7m);
        await Assert.That(small.ValueType).IsEqualTo(typeof(decimal));
        await Assert.That(small.ValueAsInt).IsEqualTo(7);
    }

    [Test]
    public async Task Attribute_IsTyped()
    {
        var level = Move("@level");

        await Assert.That(level.TypedValue).IsEqualTo(42m);
        await Assert.That(level.SchemaInfo!.SchemaType!.TypeCode).IsEqualTo(XmlTypeCode.Integer);
    }

    [Test]
    public async Task BuiltInTypes_AreMapped()
    {
        await Assert.That(Move("plain").TypedValue).IsEqualTo("x");
        await Assert.That(Move("when").TypedValue).IsEqualTo(new DateTime(2020, 1, 2));
        await Assert.That(Move("when").SchemaInfo!.SchemaType!.TypeCode).IsEqualTo(XmlTypeCode.Date);
    }

    [Test]
    public async Task List_IsAnArray_OfTheItemType()
    {
        var list = Move("list");

        await Assert.That(list.TypedValue).IsEquivalentTo(Items);
        await Assert.That(list.ValueType).IsEqualTo(typeof(decimal[]));
        await Assert.That(list.SchemaInfo!.SchemaType!.QualifiedName.Name).IsEqualTo("anySimpleType");
        await Assert.That(((Array)Move("empty").TypedValue).Length).IsEqualTo(0);
    }

    [Test]
    public async Task NilledElement_IsNil_AndHasNoTypedValue()
    {
        var gone = Move("gone");

        await Assert.That(gone.SchemaInfo!.IsNil).IsTrue();
        await Assert.That(() => gone.TypedValue).Throws<XmlSchemaException>();
    }

    [Test]
    public async Task ElementOnlyContent_IsTheStringValue()
    {
        var root = Move(string.Empty);

        await Assert.That(root.TypedValue).IsEqualTo(root.Value);
    }
}
