namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The stand-in for the JNode that <c>xsl:array-member</c> returns in the XSLT 4.0 draft: no XSLT instruction produces a JNode yet (slice 6 of #3011), so the instruction
/// pushes a one-member array that this class remembers by reference, and the enclosing <c>xsl:array</c> reads the member back. A
/// real array item is never one of them, so an array that the stylesheet selects stays one member.
/// </summary>
internal static class XsltArrayMembers
{
    private static readonly ConditionalWeakTable<XdmArray, object> Wrappers = new();

    /// <summary>Wraps the value of one member.</summary>
    /// <param name="member">The sequence of the member.</param>
    /// <returns>The item to push.</returns>
    internal static XdmItem Wrap(in XdmSequence member)
    {
        var array = XdmArray.Create([member]);
        Wrappers.Add(array, array);
        return array.ToItem();
    }

    /// <summary>Reads the member of a wrapper.</summary>
    /// <param name="item">The item.</param>
    /// <param name="member">The sequence of the member when the item is a wrapper.</param>
    /// <returns><see langword="true"/> when the item came from <c>xsl:array-member</c>.</returns>
    internal static bool TryUnwrap(in XdmItem item, out XdmSequence member)
    {
        member = XdmSequence.Empty;
        if (
            item.Kind != XdmItemKind.Function
            || !item.TryGetFunction(out var function)
            || function is not XdmArray array
            || !Wrappers.TryGetValue(array, out _)
        )
        {
            return false;
        }

        member = array[0];
        return true;
    }
}
