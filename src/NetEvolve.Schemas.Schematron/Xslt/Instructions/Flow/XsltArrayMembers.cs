namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The JNode that <c>xsl:array-member</c> returns in the XSLT 4.0 draft: a root JNode whose value is the member. The enclosing <c>xsl:array</c>
/// reads every JNode of its content as its value, so an array item that the stylesheet selects stays one member.
/// </summary>
internal static class XsltArrayMembers
{
    /// <summary>Wraps the value of one member.</summary>
    /// <param name="member">The sequence of the member.</param>
    /// <returns>The item to push.</returns>
    internal static XdmItem Wrap(in XdmSequence member) =>
        XdmItem.FromJNode(new XPathJNode(XdmJNode.CreateRoot(in member)));

    /// <summary>Reads the member of a JNode.</summary>
    /// <param name="item">The item.</param>
    /// <param name="member">The value of the JNode when the item is one.</param>
    /// <returns><see langword="true"/> when the item is a JNode.</returns>
    internal static bool TryUnwrap(in XdmItem item, out XdmSequence member)
    {
        if (item.TryGetJNode(out var jnode))
        {
            member = jnode.Value;
            return true;
        }

        member = XdmSequence.Empty;
        return false;
    }
}
