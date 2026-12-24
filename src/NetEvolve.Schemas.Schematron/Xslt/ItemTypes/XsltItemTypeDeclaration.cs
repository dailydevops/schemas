namespace NetEvolve.Schemas.Schematron.Xslt.ItemTypes;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The compiled form of an <c>xsl:item-type</c> declaration (XSLT 4.0 draft, "Named Item Types"): the expanded name, the item type of the
/// <see langword="as"/> attribute, and the visibility. It does nothing when executed, because a declaration produces no output; the
/// <see cref="XsltItemTypeTable"/> resolves the name wherever a sequence type is read.
/// </summary>
internal sealed class XsltItemTypeDeclaration : XsltExecutable
{
    internal XsltItemTypeDeclaration(XPathQName name, ItemType itemType, string visibility, XPathNode element)
    {
        ArgumentNullException.ThrowIfNull(itemType);
        ArgumentNullException.ThrowIfNull(visibility);

        Name = name;
        ItemType = itemType;
        Visibility = visibility;
        Element = element;
    }

    /// <summary>Gets the expanded name.</summary>
    internal XPathQName Name { get; }

    /// <summary>Gets the item type of the <see langword="as"/> attribute, parsed as XPath 4.0.</summary>
    internal ItemType ItemType { get; }

    /// <summary>Gets the visibility, <see langword="private"/> or <see langword="public"/>.</summary>
    internal string Visibility { get; }

    /// <summary>Gets the declaration element, whose in-scope namespaces resolve the names inside <see cref="ItemType"/>.</summary>
    internal XPathNode Element { get; }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        return QueryStatus.Ok;
    }
}
