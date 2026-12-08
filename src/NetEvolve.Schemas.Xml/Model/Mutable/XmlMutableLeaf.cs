namespace NetEvolve.Schemas.Xml.Model.Mutable;

using System.Text;

/// <summary>A text, comment, or processing instruction node; internal because the first slice edits elements, attributes, and text only.</summary>
internal sealed class XmlMutableLeaf : XmlMutableNode
{
    internal XmlMutableLeaf(XmlMutableDocument document, XmlLeafKind kind, string target, string value)
        : base(document)
    {
        Kind = kind;
        Target = target;
        Value = new StringBuilder(value);
    }

    internal XmlLeafKind Kind { get; }

    /// <summary>The target of a processing instruction; empty for the other kinds.</summary>
    internal string Target { get; }

    internal StringBuilder Value { get; }
}
