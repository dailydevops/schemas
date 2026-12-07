namespace NetEvolve.Schemas.Xml.Interop;

/// <summary>Options of the interop adapters.</summary>
public sealed class XmlInteropOptions
{
    /// <summary>Initializes a new instance of the <see cref="XmlInteropOptions"/> class.</summary>
    /// <param name="allowDocumentType"><see langword="true"/> to accept input that carries a document type declaration.</param>
    public XmlInteropOptions(bool allowDocumentType = false) => AllowDocumentType = allowDocumentType;

    /// <summary>Initializes a new instance of the <see cref="XmlInteropOptions"/> class that can keep the document type declaration and entity references as nodes.</summary>
    /// <param name="allowDocumentType"><see langword="true"/> to accept input that carries a document type declaration.</param>
    /// <param name="preserveDtdNodes"><see langword="true"/> to keep the document type declaration and the entity references as nodes of the tree.</param>
    public XmlInteropOptions(bool allowDocumentType, bool preserveDtdNodes)
    {
        AllowDocumentType = allowDocumentType;
        PreserveDtdNodes = preserveDtdNodes;
    }

    /// <summary>Gets a value indicating whether input with a document type declaration is accepted; by default it is rejected.</summary>
    public bool AllowDocumentType { get; }

    /// <summary>
    /// Gets a value indicating whether an import keeps the document type declaration as a <see cref="Contracts.XmlNodeKind.DocumentType"/> node
    /// and each entity reference of an <see cref="System.Xml.XmlDocument"/> or an <see cref="System.Xml.XmlReader"/> that does not expand
    /// entities as an <see cref="Contracts.XmlNodeKind.EntityReference"/> node; by default both are dropped and the expansion is plain content.
    /// </summary>
    /// <remarks>
    /// Input with a document type declaration still needs <see cref="AllowDocumentType"/>. The nodes are not part of the Data Model, so
    /// XPath and the validators do not see them; see <see cref="Contracts.XmlNode.FirstInterchangeChild"/>.
    /// </remarks>
    public bool PreserveDtdNodes { get; }
}
