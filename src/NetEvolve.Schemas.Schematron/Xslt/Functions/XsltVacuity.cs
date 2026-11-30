namespace NetEvolve.Schemas.Schematron.Xslt.Functions;

using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The two emptiness tests of XSLT 3.0 section 8.4: vacuous items (<c>xsl:on-empty</c>) and deemed-empty items (<c>xsl:where-populated</c>).</summary>
/// <remarks>Limitation: arrays (XPath 3.1) do not exist in this package, so the array case of a vacuous item has no counterpart.</remarks>
internal static class XsltVacuity
{
    /// <summary>A zero-length text node, a document node with no children, or an atomic value whose string form is zero-length.</summary>
    /// <param name="item">The item.</param>
    /// <returns><see langword="true"/> when the item is vacuous.</returns>
    internal static bool IsVacuous(in XdmItem item)
    {
        if (item.TryGetNode(out var node))
        {
            var xml = node.Node;
            return xml.Kind switch
            {
                XmlNodeKind.Text => xml.StringValue.Length == 0,
                XmlNodeKind.Document => xml.FirstChild.IsEmpty,
                _ => false,
            };
        }

        return AtomicText.TryGet(in item, out var text) && text.Length == 0;
    }

    /// <summary>A document or element node without children, or another node whose string value is zero-length.</summary>
    /// <param name="item">The item.</param>
    /// <returns><see langword="true"/> when the item is deemed empty.</returns>
    internal static bool IsDeemedEmpty(in XdmItem item)
    {
        if (!item.TryGetNode(out var node))
        {
            return false;
        }

        var xml = node.Node;
        return xml.Kind is XmlNodeKind.Document or XmlNodeKind.Element
            ? xml.FirstChild.IsEmpty
            : xml.StringValue.Length == 0;
    }
}
