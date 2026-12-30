namespace NetEvolve.Schemas.Schematron.Xslt.Streaming;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Merge;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// Decides at compile time which <c>xsl:merge-source</c> elements are read while the merge runs (#2509): a source with
/// <c>streamable="yes"</c> and <c>for-each-source</c> whose <see langword="select"/> walks child elements by name, whose merge keys read nothing
/// beyond their item, and which is not sorted first, and a merge action that is grounded. The analysis (strict streaming) and the plan
/// use the same rule, so that a construct the analysis accepts is the one that is streamed.
/// </summary>
internal static class StreamedMergePlan
{
    private static readonly string[] SourceAttributes =
    [
        "name",
        "streamable",
        "for-each-source",
        "select",
        "sort-before-merge",
    ];

    private static readonly string[] KeyAttributes =
    [
        "select",
        "order",
        "data-type",
        "lang",
        "case-order",
        "collation",
    ];

    /// <summary>Checks one <c>xsl:merge-source</c> element.</summary>
    /// <param name="source">The element.</param>
    /// <param name="depth">The depth of the elements of a burst.</param>
    /// <param name="reason">Why the source is not streamed, when it is not.</param>
    internal static bool TryCheck(XPathNode source, out int depth, out string reason)
    {
        depth = 0;
        reason = string.Empty;
        var names = source.Tree!.Names;
        for (var attribute = source.Node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            var local = names.GetString(attribute.Name.Local);
            if (!attribute.Name.NamespaceUri.IsEmpty || Array.IndexOf(SourceAttributes, local) < 0)
            {
                reason = $"the attribute {local} of xsl:merge-source is outside the streamable subset";
                return false;
            }
        }

        if (
            XsltElementReader.TryGetAttribute(source, "sort-before-merge", out var sort)
            && sort.Trim() is "yes" or "true" or "1"
        )
        {
            reason = "sort-before-merge needs the whole input";
            return false;
        }

        if (
            !XsltElementReader.TryGetAttribute(source, "for-each-source", out _)
            || !XsltElementReader.TryGetAttribute(source, "select", out var select)
            || !StreamabilityAnalyzer.TryGetBurstDepth(select, out depth)
        )
        {
            reason =
                "a streamed merge source needs for-each-source and a select that is a path of child elements by name";
            return false;
        }

        for (var child = source.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            {
                reason = "xsl:merge-source holds text";
                return false;
            }

            if (child.Kind != XmlNodeKind.Element)
            {
                continue;
            }

            if (!XsltElementReader.IsXslt(child, "merge-key") || !TryCheckKey(new XPathNode(child), out reason))
            {
                reason = reason.Length > 0 ? reason : "xsl:merge-source holds an element other than xsl:merge-key";
                return false;
            }
        }

        return true;
    }

    private static bool TryCheckKey(XPathNode key, out string reason)
    {
        reason = string.Empty;
        var names = key.Tree!.Names;
        for (var attribute = key.Node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            var local = names.GetString(attribute.Name.Local);
            if (
                !attribute.Name.NamespaceUri.IsEmpty
                || Array.IndexOf(KeyAttributes, local) < 0
                || (local != "select" && attribute.StringValue.AsSpan().IndexOfAny('{', '}') >= 0)
            )
            {
                reason = $"the attribute {local} of xsl:merge-key is outside the streamable subset";
                return false;
            }
        }

        var analysis = StreamabilityInstructionAnalyzer.AnalyzeMergeKey(key);
        reason = analysis.Reason ?? string.Empty;
        return analysis.IsStreamable;
    }

    /// <summary>Marks the sources of a compiled merge that are read while it runs.</summary>
    /// <param name="context">The compile context of the <c>xsl:merge</c> element.</param>
    /// <param name="executable">The compiled merge.</param>
    /// <param name="isInstruction">Whether an element outside the XSLT namespace is an instruction.</param>
    /// <returns>The same executable.</returns>
    internal static XsltExecutable Apply(
        XsltCompileContext context,
        XsltExecutable executable,
        Func<XPathQName, bool> isInstruction
    )
    {
        if (executable is not XsltMergeExecutable merge || !IsActionStreamable(context.Element, isInstruction))
        {
            return executable;
        }

        var index = 0;
        for (var child = context.Element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (!XsltElementReader.IsXslt(child, "merge-source"))
            {
                continue;
            }

            var source = new XPathNode(child);
            if (index >= merge.Sources.Length)
            {
                break;
            }

            if (
                XsltStreamingRegistry.IsStreamable(source)
                && TryCheck(source, out var depth, out _)
                && FlowCompile.TryCompileExpression(
                    context,
                    "string(resolve-uri(.))",
                    QueryExpressionKind.Value,
                    out var uri
                )
            )
            {
                merge.Sources[index].Streamed = new StreamedMergeSource(uri, depth);
            }

            index++;
        }

        return executable;
    }

    /// <summary>Whether the merge action of the merge is grounded.</summary>
    /// <param name="merge">The <c>xsl:merge</c> element.</param>
    /// <param name="isInstruction">Whether an element outside the XSLT namespace is an instruction.</param>
    internal static bool IsActionStreamable(XPathNode merge, Func<XPathQName, bool> isInstruction) =>
        Analyze(merge, isInstruction).IsStreamable;

    /// <summary>Analyzes the merge action of the merge.</summary>
    /// <param name="merge">The <c>xsl:merge</c> element.</param>
    /// <param name="isInstruction">Whether an element outside the XSLT namespace is an instruction.</param>
    internal static StreamAnalysis Analyze(XPathNode merge, Func<XPathQName, bool> isInstruction)
    {
        for (var child = merge.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (XsltElementReader.IsXslt(child, "merge-action"))
            {
                return new StreamabilityInstructionAnalyzer(isInstruction).AnalyzeMergeAction(new XPathNode(child));
            }
        }

        return StreamAnalysis.NotStreamable("the merge has no merge action");
    }
}
