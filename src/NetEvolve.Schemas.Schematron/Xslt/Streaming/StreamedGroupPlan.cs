namespace NetEvolve.Schemas.Schematron.Xslt.Streaming;

using System;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Grouping;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The shape of an <c>xsl:for-each-group</c> that is streamed (#2509): <c>group-adjacent</c>, <c>group-starting-with</c>, or
/// <c>group-ending-with</c> over a selection of child elements by name, without sort keys, without <c>last()</c>, and without an
/// accumulator in the body. The members of a group come from different bursts, each with a copy of the open ancestors, so the
/// expressions of the body are analyzed to navigate down from them only (<see cref="StreamBody.Group"/>). The analysis (strict
/// streaming) and the plan use the same rule, so that a construct the analysis accepts is the one that is streamed.
/// </summary>
internal static class StreamedGroupPlan
{
    private static readonly string[] Attributes =
    [
        "select",
        "group-adjacent",
        "group-starting-with",
        "group-ending-with",
        "composite",
        "collation",
    ];

    /// <summary>Checks the attributes and children of the <c>xsl:for-each-group</c> element.</summary>
    /// <param name="element">The element.</param>
    /// <param name="depth">The depth of the elements of a burst.</param>
    /// <param name="reason">Why the element is not streamed, when it is not.</param>
    internal static bool TryCheck(XPathNode element, out int depth, out string reason)
    {
        depth = 0;
        reason = string.Empty;
        var names = element.Tree!.Names;
        var kinds = 0;
        for (var attribute = element.Node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            var local = names.GetString(attribute.Name.Local);
            if (!attribute.Name.NamespaceUri.IsEmpty || Array.IndexOf(Attributes, local) < 0)
            {
                reason = $"the attribute {local} of xsl:for-each-group is outside the streamable subset";
                return false;
            }

            if (local.StartsWith("group-", StringComparison.Ordinal))
            {
                kinds++;
            }

            if (local is "composite" or "collation" && attribute.StringValue.AsSpan().IndexOfAny('{', '}') >= 0)
            {
                reason = $"the attribute {local} of xsl:for-each-group is not a constant";
                return false;
            }
        }

        if (kinds != 1)
        {
            reason = "only group-adjacent, group-starting-with, and group-ending-with are streamable";
            return false;
        }

        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (XsltElementReader.IsXslt(child, "sort"))
            {
                reason = "xsl:sort in xsl:for-each-group needs all groups";
                return false;
            }
        }

        if (
            !XsltElementReader.TryGetAttribute(element, "select", out var select)
            || !StreamabilityAnalyzer.TryGetBurstDepth(select, out depth)
        )
        {
            reason = "the selection of xsl:for-each-group is not a path of child elements by name";
            return false;
        }

        if (StreamedSourcePlan.Mentions(element, "last") || StreamedSourcePlan.Mentions(element, "accumulator-"))
        {
            reason = "last() and accumulators are outside the streamable subset of xsl:for-each-group";
            return false;
        }

        return true;
    }
}
