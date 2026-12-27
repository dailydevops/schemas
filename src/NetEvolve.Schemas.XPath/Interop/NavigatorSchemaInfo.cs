namespace NetEvolve.Schemas.XPath.Interop;

using System.Xml.Schema;

/// <summary>The <see cref="IXmlSchemaInfo"/> of an annotated node: the built-in type, nilled, and validity (decision D2).</summary>
internal sealed class NavigatorSchemaInfo(XmlSchemaType? schemaType, bool isNil, XmlSchemaValidity validity)
    : IXmlSchemaInfo
{
    /// <inheritdoc />
    public XmlSchemaType? SchemaType { get; } = schemaType;

    /// <inheritdoc />
    public XmlSchemaValidity Validity { get; } = validity;

    /// <inheritdoc />
    public bool IsDefault => false;

    /// <inheritdoc />
    public bool IsNil { get; } = isNil;

    /// <inheritdoc />
    public XmlSchemaSimpleType? MemberType => null;

    /// <inheritdoc />
    public XmlSchemaAttribute? SchemaAttribute => null;

    /// <inheritdoc />
    public XmlSchemaElement? SchemaElement => null;
}
