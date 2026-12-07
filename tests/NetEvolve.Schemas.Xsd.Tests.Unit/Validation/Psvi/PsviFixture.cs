namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Psvi;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xsd.Validation.Tree;

/// <summary>A small schema that has a union, defaults, fixed values, and an attribute, and runs it through the tree validator at a PSVI level.</summary>
internal static class PsviFixture
{
    public const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:simpleType name="num">
            <xs:union memberTypes="xs:integer xs:boolean"/>
          </xs:simpleType>
          <xs:element name="root">
            <xs:complexType>
              <xs:sequence>
                <xs:element name="u" type="num"/>
                <xs:element name="d" type="xs:string" default="dv" minOccurs="0"/>
                <xs:element name="f" type="xs:int" fixed="5" minOccurs="0"/>
                <xs:element name="p" type="xs:string" minOccurs="0"/>
              </xs:sequence>
              <xs:attribute name="a" type="xs:int" default="7"/>
              <xs:attribute name="b" type="xs:string" fixed="x"/>
              <xs:attribute name="c" type="xs:string"/>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    public const string Instance = "<root a=\"3\" c=\"z\"><u>7</u><d/><f>5</f><p>t</p></root>";

    public static XsdAnnotatedResult Run(XsdPsviLevel level, string xml = Instance, string schema = Schema)
    {
        var validator = SchemaValidator
            .ForXsd()
            .AddSchema(schema.AsMemory(), "file:///s.xsd")
            .WithPsviLevel(level)
            .Build();
        return validator.ValidateTree(XmlDocumentLoader.Load(xml.AsSpan(), null, new Uri("file:///i.xml")));
    }

    public static XsdAnnotation Element(XsdAnnotatedResult result, string local) =>
        result.TryGetAnnotation(Find(result.Document.Document, result.Document, local), out var annotation)
            ? annotation
            : throw new InvalidOperationException("The element is not annotated.");

    public static XsdAnnotation Attribute(XsdAnnotatedResult result, string element, string local)
    {
        var owner = Find(result.Document.Document, result.Document, element);
        for (var a = owner.FirstAttribute; !a.IsEmpty; a = a.NextAttribute)
        {
            if (string.Equals(result.Document.Names.GetString(a.Name.Local), local, StringComparison.Ordinal))
            {
                return result.TryGetAnnotation(a, out var annotation)
                    ? annotation
                    : throw new InvalidOperationException("The attribute is not annotated.");
            }
        }

        throw new InvalidOperationException("No such attribute.");
    }

    public static XmlNode Node(XsdAnnotatedResult result, string local) =>
        Find(result.Document.Document, result.Document, local);

    private static XmlNode Find(XmlNode node, XmlTree tree, string local)
    {
        if (
            node.Kind == XmlNodeKind.Element
            && string.Equals(tree.Names.GetString(node.Name.Local), local, StringComparison.Ordinal)
        )
        {
            return node;
        }

        for (var child = node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            var found = Find(child, tree, local);
            if (!found.IsEmpty)
            {
                return found;
            }
        }

        return default;
    }
}
