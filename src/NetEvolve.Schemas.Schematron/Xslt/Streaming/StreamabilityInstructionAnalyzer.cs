namespace NetEvolve.Schemas.Schematron.Xslt.Streaming;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Schematron.Xslt.Templates;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The streamability analysis of sequence constructors and accumulators, with the same rule as <see cref="StreamabilityAnalyzer"/>: an
/// element or attribute that the subset does not describe is reported as not streamable, never as streamable.
/// </summary>
/// <remarks>
/// A sequence constructor is grounded: it returns no streamed node, and at most one of its operands consumes the stream. The subset is
/// <c>xsl:apply-templates</c>, <c>xsl:copy</c>, <c>xsl:value-of</c>, <c>xsl:text</c>, <c>xsl:sequence</c>, <c>xsl:copy-of</c>, <c>xsl:if</c>, <c>xsl:choose</c>, <c>xsl:for-each</c>,
/// <c>xsl:iterate</c>, <c>xsl:variable</c>, <c>xsl:element</c>, <c>xsl:attribute</c>, <c>xsl:comment</c>,
/// <c>xsl:processing-instruction</c>, <c>xsl:namespace</c>, and literal result elements.
/// </remarks>
/// <param name="isInstruction">Whether an element outside the XSLT namespace is an instruction rather than a literal result element.</param>
internal sealed class StreamabilityInstructionAnalyzer(Func<XPathQName, bool> isInstruction)
{
    private static readonly StreamAnalysis Motionless = StreamAnalysis.Streamable(
        StreamPosture.Grounded,
        StreamSweep.Motionless
    );

    private readonly List<string> _appliedModes = [];

    /// <summary>Gets the modes that the analyzed constructs apply to streamed nodes.</summary>
    internal IReadOnlyList<string> AppliedModes => _appliedModes;

    /// <summary>Analyzes a template rule of a streamable mode: a motionless pattern and a grounded constructor.</summary>
    /// <param name="template">The <c>xsl:template</c> element.</param>
    internal StreamAnalysis AnalyzeTemplate(XPathNode template)
    {
        if (XsltElementReader.TryGetAttribute(template, "match", out var match))
        {
            var pattern = StreamabilityAnalyzer.AnalyzePattern(match);
            if (!pattern.IsStreamable)
            {
                return pattern;
            }
        }

        return AnalyzeBody(template, StreamPosture.Striding);
    }

    /// <summary>Analyzes the sequence constructor of an element.</summary>
    /// <param name="parent">The element that holds the constructor.</param>
    /// <param name="context">The posture of the context item.</param>
    /// <returns>A grounded analysis, or the reason the constructor is not guaranteed to be streamable.</returns>
    internal StreamAnalysis AnalyzeBody(XPathNode parent, StreamPosture context)
    {
        var total = Motionless;
        for (var child = parent.Node.FirstChild; !child.IsEmpty && total.IsStreamable; child = child.NextSibling)
        {
            total = Combine(total, AnalyzeNode(child, context));
        }

        return total;
    }

    /// <summary>Analyzes a streamable accumulator: the initial value and every rule must be motionless.</summary>
    /// <param name="accumulator">The <c>xsl:accumulator</c> element.</param>
    /// <returns>A motionless analysis, or the reason the accumulator is not guaranteed to be streamable.</returns>
    internal StreamAnalysis AnalyzeAccumulator(XPathNode accumulator)
    {
        // A rule that reads another accumulator would depend on the order of the updates.
        if (ReadsAccumulator(accumulator))
        {
            return StreamAnalysis.NotStreamable("a rule that reads an accumulator is outside the streamable subset");
        }

        var result = Value(accumulator, "initial-value", StreamPosture.Striding);
        for (var child = accumulator.Node.FirstChild; !child.IsEmpty && IsMotionless(result); child = child.NextSibling)
        {
            if (child.Kind != XmlNodeKind.Element)
            {
                continue;
            }

            var rule = new XPathNode(child);
            if (XsltElementReader.TryGetAttribute(rule, "capture", out _))
            {
                return StreamAnalysis.NotStreamable("a capturing rule is outside the streamable subset");
            }

            if (XsltElementReader.TryGetAttribute(rule, "match", out var match))
            {
                result = StreamabilityAnalyzer.AnalyzePattern(match);
            }

            if (result.IsStreamable)
            {
                result = XsltElementReader.TryGetAttribute(rule, "select", out _)
                    ? Value(rule, "select", StreamPosture.Striding)
                    : AnalyzeBody(rule, StreamPosture.Striding);
            }
        }

        return !result.IsStreamable || IsMotionless(result)
            ? result
            : StreamAnalysis.NotStreamable("an accumulator must not read beyond the matched node");
    }

    private static bool ReadsAccumulator(XPathNode accumulator)
    {
        if (
            XsltElementReader.TryGetAttribute(accumulator, "initial-value", out var initial)
            && initial.AsSpan().IndexOf("accumulator-".AsSpan()) >= 0
        )
        {
            return true;
        }

        for (var child = accumulator.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element && StreamedSourcePlan.Mentions(new XPathNode(child), "accumulator-"))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsMotionless(StreamAnalysis analysis) =>
        analysis.IsStreamable && analysis.Sweep == StreamSweep.Motionless;

    // Two operands of one construct: at most one of them may consume the stream.
    private static StreamAnalysis Combine(StreamAnalysis left, StreamAnalysis right)
    {
        if (!left.IsStreamable)
        {
            return left;
        }

        if (!right.IsStreamable || left.Sweep == StreamSweep.Motionless)
        {
            return right;
        }

        return right.Sweep == StreamSweep.Motionless
            ? left
            : StreamAnalysis.NotStreamable("more than one operand consumes the stream");
    }

    // Alternative branches: one of them runs.
    private static StreamAnalysis Either(StreamAnalysis left, StreamAnalysis right) =>
        !left.IsStreamable || (right.IsStreamable && left.Sweep == StreamSweep.Consuming) ? left : right;

    private StreamAnalysis AnalyzeNode(XmlNode node, StreamPosture context)
    {
        if (node.Kind == XmlNodeKind.Text)
        {
            // Braces may be a text value template (expand-text), which is not analyzed.
            return node.StringValue.IndexOfAny(['{', '}']) < 0
                ? Motionless
                : StreamAnalysis.NotStreamable("a text value template is outside the streamable subset");
        }

        if (node.Kind != XmlNodeKind.Element)
        {
            return Motionless;
        }

        var element = new XPathNode(node);
        var names = element.Tree!.Names;
        var name = node.Name;
        var uri = name.NamespaceUri.IsEmpty ? string.Empty : names.GetString(name.NamespaceUri);
        var local = names.GetString(name.Local);
        if (string.Equals(uri, XsltInstructionRegistry.Namespace, StringComparison.Ordinal))
        {
            return AnalyzeInstruction(element, local, context);
        }

        return isInstruction(new XPathQName(uri, local))
            ? StreamAnalysis.NotStreamable($"the instruction {local} is outside the streamable subset")
            : AnalyzeLiteralElement(element, context);
    }

    private StreamAnalysis AnalyzeInstruction(XPathNode element, string local, StreamPosture context) =>
        local switch
        {
            "text" => Allow(element, "disable-output-escaping") ?? AnalyzeBody(element, context),
            "value-of" => Allow(element, "select", "separator", "disable-output-escaping")
                ?? Combine(Template(element, "separator", context), ValueOrBody(element, context)),
            "sequence" => Allow(element, "select") ?? GroundedOrBody(element, context),
            "copy-of" => Allow(element, "select", "copy-namespaces") ?? Value(element, "select", context),
            "attribute" or "element" or "namespace" or "processing-instruction" or "comment" => Allow(
                element,
                "name",
                "namespace",
                "select",
                "separator"
            )
                ?? Combine(
                    Combine(Template(element, "name", context), Template(element, "namespace", context)),
                    Combine(Template(element, "separator", context), ValueOrBody(element, context))
                ),
            "if" => Allow(element, "test") ?? Combine(Value(element, "test", context), AnalyzeBody(element, context)),
            "choose" => Allow(element) ?? AnalyzeChoose(element, context),
            "for-each" or "iterate" => Allow(element, "select") ?? AnalyzeForEach(element, context),
            "param" or "with-param" or "variable" => Allow(element, "name", "select", "as", "required", "tunnel")
                ?? GroundedOrBody(element, context),
            "apply-templates" => Allow(element, "select", "mode") ?? AnalyzeApplyTemplates(element, context),
            "copy" => Allow(element, "copy-namespaces", "inherit-namespaces") ?? AnalyzeBody(element, context),
            "on-completion" => Allow(element, "select") ?? GroundedOrBody(element, StreamPosture.Grounded),
            "break" => Allow(element, "select") ?? GroundedOrBody(element, context),
            "next-iteration" => Allow(element) ?? AnalyzeBody(element, context),
            _ => StreamAnalysis.NotStreamable($"xsl:{local} is outside the streamable subset"),
        };

    private static StreamAnalysis? Allow(XPathNode element, params string[] allowed)
    {
        var names = element.Tree!.Names;
        for (var attribute = element.Node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            var qualified = attribute.Name;
            var local = names.GetString(qualified.Local);
            if (!qualified.NamespaceUri.IsEmpty || Array.IndexOf(allowed, local) < 0)
            {
                return StreamAnalysis.NotStreamable($"the attribute {local} is outside the streamable subset");
            }
        }

        return null;
    }

    // An expression whose items are read and not returned as streamed nodes; an absent attribute reads nothing.
    private static StreamAnalysis Value(XPathNode element, string attribute, StreamPosture context) =>
        XsltElementReader.TryGetAttribute(element, attribute, out var text)
            ? StreamabilityAnalyzer.Atomize(StreamabilityAnalyzer.AnalyzeExpression(text, context))
            : Motionless;

    private StreamAnalysis ValueOrBody(XPathNode element, StreamPosture context) =>
        XsltElementReader.TryGetAttribute(element, "select", out _)
            ? Value(element, "select", context)
            : AnalyzeBody(element, context);

    // An expression whose value is kept, so it must not hold a streamed node.
    private static StreamAnalysis Grounded(string text, StreamPosture context)
    {
        var result = StreamabilityAnalyzer.AnalyzeExpression(text, context);
        return !result.IsStreamable || result.Posture == StreamPosture.Grounded
            ? result
            : StreamAnalysis.NotStreamable("the value would hold streamed nodes");
    }

    private StreamAnalysis GroundedOrBody(XPathNode element, StreamPosture context) =>
        XsltElementReader.TryGetAttribute(element, "select", out var text)
            ? Grounded(text, context)
            : AnalyzeBody(element, context);

    private StreamAnalysis AnalyzeChoose(XPathNode element, StreamPosture context)
    {
        var tests = Motionless;
        var branches = Motionless;
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind != XmlNodeKind.Element)
            {
                continue;
            }

            var branch = new XPathNode(child);
            if (XsltElementReader.IsXslt(child, "when") && Allow(branch, "test") is null)
            {
                tests = Combine(tests, Value(branch, "test", context));
            }
            else if (!XsltElementReader.IsXslt(child, "otherwise") || Allow(branch) is not null)
            {
                return StreamAnalysis.NotStreamable("the content of xsl:choose is outside the streamable subset");
            }

            branches = Either(branches, AnalyzeBody(branch, context));
        }

        return Combine(tests, branches);
    }

    // xsl:for-each and xsl:iterate: the content runs once per item of select, with the item as the context item.
    private StreamAnalysis AnalyzeForEach(XPathNode element, StreamPosture context)
    {
        if (!XsltElementReader.TryGetAttribute(element, "select", out var text))
        {
            return Motionless;
        }

        var select = StreamabilityAnalyzer.AnalyzeExpression(text, context);
        if (!select.IsStreamable)
        {
            return select;
        }

        var body = AnalyzeBody(element, select.Posture);
        if (!body.IsStreamable)
        {
            return body;
        }

        if (select.Posture == StreamPosture.Crawling && body.Sweep == StreamSweep.Consuming)
        {
            return StreamAnalysis.NotStreamable("a body over a crawling selection must not read its subtree");
        }

        return StreamAnalysis.Streamable(
            StreamPosture.Grounded,
            select.Sweep == StreamSweep.Consuming ? StreamSweep.Consuming : body.Sweep
        );
    }

    // The templates of the mode run once per selected node, so the selection must not nest, and the mode must be streamable.
    private StreamAnalysis AnalyzeApplyTemplates(XPathNode element, StreamPosture context)
    {
        var text = XsltElementReader.TryGetAttribute(element, "select", out var written) ? written : "child::node()";
        var select = StreamabilityAnalyzer.AnalyzeExpression(text, context);
        if (!select.IsStreamable)
        {
            return select;
        }

        if (select.Posture == StreamPosture.Crawling)
        {
            return StreamAnalysis.NotStreamable("templates must not be applied to a crawling selection");
        }

        if (select.Posture != StreamPosture.Grounded)
        {
            var mode = XsltElementReader.TryGetAttribute(element, "mode", out var name)
                ? name.Trim()
                : XsltModes.Default;
            if (mode != XsltModes.Current)
            {
                _appliedModes.Add(
                    mode == XsltModes.Default ? XsltModes.DefaultOf(element) : XsltModes.KeyOfWritten(element, mode)
                );
            }
        }

        return Combine(StreamAnalysis.Streamable(StreamPosture.Grounded, select.Sweep), AnalyzeBody(element, context));
    }

    private StreamAnalysis AnalyzeLiteralElement(XPathNode element, StreamPosture context)
    {
        var total = Motionless;
        var names = element.Tree!.Names;
        for (var attribute = element.Node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            var uri = attribute.Name.NamespaceUri;
            if (
                !uri.IsEmpty
                && string.Equals(names.GetString(uri), XsltInstructionRegistry.Namespace, StringComparison.Ordinal)
            )
            {
                return StreamAnalysis.NotStreamable(
                    "an XSLT attribute of a literal result element is outside the streamable subset"
                );
            }

            total = Combine(total, TemplateText(attribute.StringValue, context));
        }

        return Combine(total, AnalyzeBody(element, context));
    }

    private static StreamAnalysis Template(XPathNode element, string attribute, StreamPosture context) =>
        XsltElementReader.TryGetAttribute(element, attribute, out var text) ? TemplateText(text, context) : Motionless;

    // The expressions of an attribute value template.
    private static StreamAnalysis TemplateText(string text, StreamPosture context)
    {
        var total = Motionless;
        for (var i = 0; i < text.Length && total.IsStreamable; i++)
        {
            if (text[i] is not ('{' or '}'))
            {
                continue;
            }

            if (i + 1 < text.Length && text[i + 1] == text[i])
            {
                i++;
                continue;
            }

            var end = text[i] == '{' ? AttributeValueTemplate.FindEnd(text, i + 1) : -1;
            if (end < 0)
            {
                return StreamAnalysis.NotStreamable("the attribute value template does not parse");
            }

            var source = text.Substring(i + 1, end - i - 1);
            total = Combine(
                total,
                StreamabilityAnalyzer.Atomize(StreamabilityAnalyzer.AnalyzeExpression(source, context))
            );
            i = end;
        }

        return total;
    }
}
