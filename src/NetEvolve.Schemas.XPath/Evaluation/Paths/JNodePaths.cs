namespace NetEvolve.Schemas.XPath.Evaluation.Paths;

using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>What the path operator does with an item that is not an XNode (XPath 4.0, "Path operator"): a JNode is the origin as it is, and a map or an array becomes the root of a new tree, as by <c>fn:jtree</c>.</summary>
internal static class JNodePaths
{
    /// <summary>Gets the JNode that an item stands for as the origin of a step.</summary>
    /// <param name="input">The item.</param>
    /// <param name="implicitJTree">Whether a map or an array is converted; the lowering allows it under V40 only.</param>
    /// <param name="origin">The JNode: the item itself, or a new root over the map or the array.</param>
    /// <returns><see langword="false"/> for any other item.</returns>
    public static bool TryGetOrigin(in XdmItem input, bool implicitJTree, out XdmJNode origin)
    {
        if (input.TryGetJNode(out var jnode))
        {
            origin = jnode.Node;
            return true;
        }

        if (implicitJTree && (XdmArray.TryGet(input, out _) || XdmMap.TryRead(XdmSequence.Create(input), out _)))
        {
            origin = XdmJNode.CreateRoot(XdmSequence.Create(input));
            return true;
        }

        origin = null!;
        return false;
    }

    /// <summary>Wraps a JNode in an item.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The item.</returns>
    public static XdmItem ToItem(XdmJNode node) => XdmItem.FromJNode(new XPathJNode(node));
}
