namespace NetEvolve.Schemas.Xml.Contracts;

/// <summary>The node kinds of the XQuery 1.0 and XPath 2.0 Data Model.</summary>
public enum XmlNodeKind
{
    /// <summary>A document node.</summary>
    Document = 0,

    /// <summary>An element node.</summary>
    Element = 1,

    /// <summary>An attribute node.</summary>
    Attribute = 2,

    /// <summary>A text node; text and CDATA content merge into one node.</summary>
    Text = 3,

    /// <summary>A comment node.</summary>
    Comment = 4,

    /// <summary>A processing instruction node.</summary>
    ProcessingInstruction = 5,

    /// <summary>A namespace node, derived from the in-scope declarations of an element.</summary>
    Namespace = 6,

    /// <summary>
    /// A document type node: the name of the root element in <see cref="XmlNode.Name"/>, the internal subset as its string value, and
    /// the identifiers in <see cref="XmlNode.PublicId"/> and <see cref="XmlNode.SystemId"/>. It is not part of the XQuery 1.0 and XPath 2.0
    /// Data Model: no XPath axis and no <see cref="XmlNode.FirstChild"/> or <see cref="XmlNode.NextSibling"/> reaches it, only the
    /// interchange navigation of <see cref="XmlNode.FirstInterchangeChild"/>. A tree has such nodes only when it was built with the opt-in.
    /// </summary>
    DocumentType = 7,

    /// <summary>
    /// An entity reference node: the entity name in <see cref="XmlNode.Name"/>. Its interchange children are the nodes of the expansion;
    /// the Data Model has no such node, so <see cref="XmlNode.FirstChild"/> and the XPath axes skip it and see the expansion as content
    /// of the parent. A tree has such nodes only when it was built with the opt-in.
    /// </summary>
    EntityReference = 8,
}
