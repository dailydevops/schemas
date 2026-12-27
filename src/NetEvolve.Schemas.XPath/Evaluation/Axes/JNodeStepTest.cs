namespace NetEvolve.Schemas.XPath.Evaluation.Axes;

using System;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The node test of an axis step applied to a JNode (XPath 4.0, "Selectors for JNodes"): <c>*</c> and <c>node()</c> match every JNode; an
/// unprefixed name matches a key that is the string of the name; any other name or wildcard matches an <c>xs:QName</c> key. The tests of
/// XNode kinds match no JNode.
/// </summary>
internal static class JNodeStepTest
{
    /// <summary>Determines whether a JNode passes the node test of a step.</summary>
    /// <param name="test">The node test.</param>
    /// <param name="node">The node.</param>
    /// <returns><see langword="true"/> when the node passes.</returns>
    public static bool Matches(in XPathNodeTest test, XdmJNode node)
    {
        test.Deconstruct(out var kind, out var local, out var namespaceUri, out _, out var nameForm);
        switch (kind)
        {
            case XPathNodeTestKind.AnyNode:
                return true;
            case XPathNodeTestKind.Element:
                // element() and element(N) are kind tests of XNodes; only a name test or wildcard of a step selects by key.
                if (nameForm == XPathNameForm.None)
                {
                    return false;
                }

                if (local is null && namespaceUri is null)
                {
                    return true;
                }

                return node.Key is { } key
                    && MatchesKey(in key, local, namespaceUri, nameForm == XPathNameForm.Unprefixed);
            default:
                return false;
        }
    }

    private static bool MatchesKey(in XdmItem key, string? local, string? namespaceUri, bool unprefixed)
    {
        if (unprefixed)
        {
            return IsStringLike(in key, out var text) && string.Equals(text, local, StringComparison.Ordinal);
        }

        if (!key.TryGetQName(out var qname) || qname is null)
        {
            return false;
        }

        return (local is null || string.Equals(qname.Name.LocalName, local, StringComparison.Ordinal))
            && (
                namespaceUri is null
                || string.Equals(qname.Name.NamespaceName ?? string.Empty, namespaceUri, StringComparison.Ordinal)
            );
    }

    /// <summary>Determines whether a key is an <c>xs:string</c>, <c>xs:untypedAtomic</c>, or <c>xs:anyURI</c> and gets its characters.</summary>
    /// <param name="key">The key.</param>
    /// <param name="text">The characters.</param>
    /// <returns><see langword="true"/> for a key of one of the three types.</returns>
    public static bool IsStringLike(in XdmItem key, out string? text) =>
        key.TryGetString(out text) || key.TryGetUntypedAtomic(out text) || key.TryGetAnyUri(out text);
}
