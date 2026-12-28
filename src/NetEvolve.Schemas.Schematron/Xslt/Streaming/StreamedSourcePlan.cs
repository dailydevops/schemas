namespace NetEvolve.Schemas.Schematron.Xslt.Streaming;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Accumulators;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Grouping;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Schematron.Xslt.Templates;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// Decides at compile time whether an <c>xsl:source-document</c> is streamed: its constructor is guaranteed streamable and consists of
/// one <c>xsl:apply-templates</c>, <c>xsl:for-each</c>, <c>xsl:iterate</c>, or <c>xsl:copy-of</c> whose select walks child elements by name, or one
/// <c>xsl:sequence</c> or <c>xsl:value-of</c> that folds such a selection (<see cref="XsltStreamedFoldExecutable"/>). Everything
/// else keeps the tree evaluation.
/// </summary>
internal static class StreamedSourcePlan
{
    /// <summary>Replaces the tree executable of the instruction by a streamed one where that is possible.</summary>
    /// <param name="context">The compile context of the <c>xsl:source-document</c> element.</param>
    /// <param name="tree">The compiled tree evaluation.</param>
    /// <param name="isInstruction">Whether an element outside the XSLT namespace is an instruction.</param>
    /// <returns>The executable to run.</returns>
    internal static XsltExecutable Apply(
        XsltCompileContext context,
        XsltExecutable tree,
        Func<XPathQName, bool> isInstruction
    )
    {
        var element = context.Element;
        if (
            tree is not XsltForEachExecutable { Body.Single: { } single }
            || !TryGetOnlyChild(element, out var child)
            || Mentions(element, "last")
            // The streamed reader does not apply the XSLT 4.0 load options; the tree loads through document().
            || !XsltLoadOptions.TryRead(context, element, "xsl:source-document", out var options)
            || options is not null
            // Nor does it validate the document against the imported schema.
            || XsltElementReader.TryGetAttribute(element, "validation", out _)
            || XsltElementReader.TryGetAttribute(element, "type", out _)
            || !XsltUseAccumulators.TryRead(context, out var accumulators)
            || !AreStreamable(context, accumulators, isInstruction)
            || !new StreamabilityInstructionAnalyzer(isInstruction)
                .AnalyzeBody(element, StreamPosture.Striding)
                .IsStreamable
        )
        {
            return tree;
        }

        var streamed = TryPlanInstruction(context, single, child, out var depth);
        return
            streamed is not null
            && XsltElementReader.TryGetAttribute(element, "href", out var href)
            && AttributeValueTemplate.TryToXPath(context, element, "href", href, out var xpath)
            && FlowCompile.TryCompileExpression(
                context,
                $"string(resolve-uri({xpath}))",
                QueryExpressionKind.Value,
                out var uri
            )
            ? new XsltStreamedSourceExecutable(
                tree,
                streamed,
                uri,
                depth,
                accumulators,
                XsltElementResolver.LocationOf(element, null)
            )
            : tree;
    }

    /// <summary>Whether every declaration of the names is a streamable accumulator that the streamed reader can update.</summary>
    internal static bool AreStreamable(
        XsltCompileContext context,
        XPathQName[] names,
        Func<XPathQName, bool> isInstruction
    )
    {
        var analyzer = new StreamabilityInstructionAnalyzer(isInstruction);
        foreach (var (name, element) in context.Accumulators)
        {
            if (
                Array.IndexOf(names, name) >= 0
                && !(XsltStreamingRegistry.IsStreamable(element) && analyzer.AnalyzeAccumulator(element).IsStreamable)
            )
            {
                return false;
            }
        }

        return true;
    }

    // The one instruction of the constructor in its streamed form, or null when the tree evaluation has to run.
    private static XsltExecutable? TryPlanInstruction(
        XsltCompileContext context,
        XsltExecutable single,
        XPathNode child,
        out int depth
    )
    {
        depth = 0;
        if (single is XsltApplyTemplatesExecutable apply)
        {
            return TryPlanApply(apply, child, out depth) ? apply : null;
        }

        if (single is XsltForEachGroupExecutable group)
        {
            return
                XsltElementReader.IsXslt(child.Node, "for-each-group")
                && group.CanStream
                && StreamedGroupPlan.TryCheck(child, out depth, out _)
                ? group
                : null;
        }

        if (single is XsltFallbackExecutable fork)
        {
            return XsltElementReader.IsXslt(child.Node, "fork")
                ? XsltStreamedForkExecutable.TryCreate(context, fork, child, out depth)
                : null;
        }

        var isLoop = single switch
        {
            XsltForEachExecutable => XsltElementReader.IsXslt(child.Node, "for-each"),
            XsltIterateExecutable => XsltElementReader.IsXslt(child.Node, "iterate") && HasContextFreeParameters(child),
            XsltCopyOfExecutable => XsltElementReader.IsXslt(child.Node, "copy-of"),
            _ => false,
        };

        if (!isLoop)
        {
            return XsltStreamedFoldExecutable.TryCreate(context, child, out depth);
        }

        return
            XsltElementReader.TryGetAttribute(child, "select", out var select)
            && StreamabilityAnalyzer.TryGetBurstDepth(select, out depth)
            ? single
            : null;
    }

    // xsl:apply-templates without parameters and sort keys, over the children of the document node or over child elements by name.
    // Whether its mode is streamable is known at run time only.
    private static bool TryPlanApply(XsltApplyTemplatesExecutable apply, XPathNode child, out int depth)
    {
        depth = 1;
        if (
            !XsltElementReader.IsXslt(child.Node, "apply-templates")
            || HasElementChild(child)
            || (XsltElementReader.TryGetAttribute(child, "mode", out var mode) && mode.Trim() == XsltModes.Current)
            || XsltElementReader.TryGetAttribute(child, "separator", out _)
        )
        {
            return false;
        }

        if (
            !XsltElementReader.TryGetAttribute(child, "select", out var select)
            || select.Trim() is "node()" or "child::node()"
        )
        {
            apply.AppliesToChildren = true;
            return true;
        }

        return StreamabilityAnalyzer.TryGetBurstDepth(select, out depth);
    }

    private static bool HasElementChild(XPathNode element)
    {
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the element is the one instruction of an <c>xsl:source-document</c>, the only place where it is streamed.</summary>
    /// <param name="element">The element.</param>
    internal static bool IsSoleInstruction(XPathNode element)
    {
        var parent = element.Node.Parent;
        return !parent.IsEmpty
            && XsltElementReader.IsXslt(parent, "source-document")
            && TryGetOnlyChild(new XPathNode(parent), out var only)
            && only.Node == element.Node;
    }

    private static bool TryGetOnlyChild(XPathNode element, out XPathNode only)
    {
        only = default;
        var found = false;
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element && !found)
            {
                only = new XPathNode(child);
                found = true;
            }
            else if (
                child.Kind == XmlNodeKind.Element
                || (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            )
            {
                return false;
            }
        }

        return found;
    }

    // The initial values are evaluated with the document node as the focus, which a stream has not read: literals and variables only.
    private static bool HasContextFreeParameters(XPathNode iterate)
    {
        for (var child = iterate.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (
                XsltElementReader.IsXslt(child, "param")
                && XsltElementReader.TryGetAttribute(new XPathNode(child), "select", out var select)
                && !StreamabilityAnalyzer.IsContextFree(select)
            )
            {
                return false;
            }
        }

        return true;
    }

    // Whether an attribute of the element or of a descendant holds the text. The test is deliberately broad: last() needs the size
    // of the selection, which a stream does not know.
    internal static bool Mentions(XPathNode element, string text)
    {
        for (var attribute = element.Node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            if (attribute.StringValue.AsSpan().IndexOf(text.AsSpan()) >= 0)
            {
                return true;
            }
        }

        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element && Mentions(new XPathNode(child), text))
            {
                return true;
            }
        }

        return false;
    }
}
