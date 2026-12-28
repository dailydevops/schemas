namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:sort</c> (XSLT 2.0 section 13.1): one sort key component. It is a structural child, registered for
/// <see cref="XsltPosition.Child"/>, so it is misplaced everywhere else; the instruction that sorts reads its keys with
/// <see cref="TryReadKeys"/>. The registry holds one entry per name, so every instruction that takes a sort key specification
/// uses this entry and <see cref="XsltSorter"/>, and none registers <c>xsl:sort</c> again.
/// </summary>
/// <remarks>
/// Limitations: the codepoint collation is the only collation (DEF-43, #55), so <c>lang</c> and <c>case-order</c> are
/// unsupported unless a <c>collation</c> is given, which makes XSLT 2.0 ignore them; <c>data-type</c> is <c>text</c>, <c>number</c> or
/// absent (a QName value is not supported); the attributes are attribute value templates (#681), and a template is checked after its
/// evaluation. The sort is always stable, which <c>stable="no"</c> permits.
/// </remarks>
internal sealed class XsltSortInstruction : IXsltInstruction
{
    private const string CodepointCollation = "http://www.w3.org/2005/xpath-functions/collation/codepoint";
    private const string SortLocalName = "sort";
    private static readonly string[] Orders = ["ascending", "descending"];
    private static readonly string[] YesNo = ["yes", "no"];

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, SortLocalName);

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Child;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        problem = default;
        var ok = TryRead(context, context.Element, true, out var key);
        executable = ok ? key : null!;
        return ok;
    }

    /// <summary>Reads the <c>xsl:sort</c> elements at the start of the content of an element, skipping white space between them.</summary>
    /// <param name="context">The compile context of the element; its scope is the scope the sort keys are compiled in.</param>
    /// <param name="keys">The keys in order.</param>
    /// <param name="first">The first node after the sort keys; an empty node for none.</param>
    /// <returns><see langword="true"/> when every key compiled.</returns>
    internal static bool TryReadKeys(XsltCompileContext context, List<XsltSortKey> keys, out XmlNode first)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(keys);

        var ok = true;
        var child = context.Element.Node.FirstChild;
        for (; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Text && XsltElementReader.IsWhitespace(child.StringValue))
            {
                continue;
            }

            if (!XsltElementReader.IsXslt(child, SortLocalName))
            {
                break;
            }

            // A false use-when removes the key (#1524).
            if (!XsltUseWhen.TryIsExcluded(context, new XPathNode(child), out var excluded))
            {
                ok = false;
            }
            else if (excluded)
            {
                continue;
            }
            else if (TryRead(context, new XPathNode(child), keys.Count == 0, out var key))
            {
                keys.Add(key);
            }
            else
            {
                ok = false;
            }
        }

        first = child;
        return ok;
    }

    private static bool TryRead(XsltCompileContext context, XPathNode element, bool isFirst, out XsltSortKey key)
    {
        context = context.InRoleOf(element);
        key = null!;
        var ok = FlowCompile.TryReadChoiceTemplate(
            context,
            element,
            "order",
            "xsl:sort",
            Orders,
            out var order,
            out var orderTemplate
        );
        ok &= FlowCompile.TryReadChoiceTemplate(
            context,
            element,
            "stable",
            "xsl:sort",
            YesNo,
            out var stable,
            out var stableTemplate
        );
        ok &= FlowCompile.TryReadTemplate(context, element, "data-type", out var dataType, out var dataTypeTemplate);
        ok &= FlowCompile.TryReadTemplate(context, element, "collation", out var collation, out var collationTemplate);
        ok &= FlowCompile.TryReadTemplate(context, element, "lang", out var lang, out var langTemplate);
        ok &= FlowCompile.TryReadTemplate(context, element, "case-order", out var caseOrder, out var caseOrderTemplate);

        if ((stable is not null || stableTemplate is not null) && !isFirst)
        {
            FlowCompile.Report(
                context,
                SchematronDiagnosticCodes.AttributeInvalid,
                "Only the first xsl:sort element of a sort key specification has a stable attribute.",
                element,
                "XTSE1017"
            );
            ok = false;
        }

        // The combination of the four is checked after the evaluation when any of them is a template.
        var dynamic =
            dataTypeTemplate is not null
            || collationTemplate is not null
            || langTemplate is not null
            || caseOrderTemplate is not null;
        if (!dynamic)
        {
            ok &= CheckSupported(context, element, dataType, collation, lang, caseOrder);
        }

        ok &= TryCompileSelect(context, element, out var select, out var body, out var slotEnd);
        if (!ok)
        {
            return false;
        }

        // A key without a collation attribute orders its text by the default collation of the scope (#1576); the codepoint one is the fast path.
        var defaultCollation =
            collation is null && collationTemplate is null
                ? QueryCollations.DefaultOf(context.Binding, context.Scope)
                : null;
        key = new XsltSortKey(
            select,
            body,
            slotEnd,
            string.Equals(order, "descending", StringComparison.Ordinal),
            string.Equals(dataType, "text", StringComparison.Ordinal),
            string.Equals(dataType, "number", StringComparison.Ordinal),
            XsltElementResolver.LocationOf(element, null),
            orderTemplate is null
            && stableTemplate is null
            && dataTypeTemplate is null
            && collationTemplate is null
            && langTemplate is null
            && caseOrderTemplate is null
                ? null
                : new XsltSortAttributes(
                    new(order, orderTemplate),
                    new(stable, stableTemplate),
                    new(dataType, dataTypeTemplate),
                    new(collation, collationTemplate),
                    new(lang, langTemplate),
                    new(caseOrder, caseOrderTemplate)
                ),
            defaultCollation is not null
            && !string.Equals(defaultCollation.Uri, CodepointCollation, StringComparison.Ordinal)
                ? defaultCollation
                : null,
            QueryBindingNames.IsXslt4(context.Binding?.Name)
        );
        return true;
    }

    private static bool CheckSupported(
        XsltCompileContext context,
        XPathNode element,
        string? dataType,
        string? collation,
        string? lang,
        string? caseOrder
    )
    {
        var reason = UnsupportedReason(dataType, collation, lang, caseOrder);
        if (reason is null)
        {
            return true;
        }

        FlowCompile.Report(context, SchematronDiagnosticCodes.XsltUnsupported, reason, element, null);
        return false;
    }

    /// <summary>Tells why a combination of effective values is not supported, or <see langword="null"/> when it is.</summary>
    internal static string? UnsupportedReason(string? dataType, string? collation, string? lang, string? caseOrder)
    {
        string? reason = null;
        if (
            dataType is not null
            && !string.Equals(dataType, "text", StringComparison.Ordinal)
            && !string.Equals(dataType, "number", StringComparison.Ordinal)
        )
        {
            reason = $"The data-type '{dataType}' is not supported; text and number are.";
        }
        else if (collation is not null && !string.Equals(collation, CodepointCollation, StringComparison.Ordinal))
        {
            reason = $"The collation '{collation}' is not supported; only the codepoint collation is (DEF-43, #55).";
        }
        else if (collation is null && (lang is not null || caseOrder is not null))
        {
            reason =
                "The lang and case-order attributes need a collation other than the codepoint collation, which is not supported (DEF-43, #55).";
        }

        return reason;
    }

    // The key is the select attribute, a sequence constructor, or the item itself when there is neither.
    private static bool TryCompileSelect(
        XsltCompileContext context,
        XPathNode element,
        out QueryExpression? select,
        out XsltBodyExecutable? body,
        out int slotEnd
    )
    {
        var hasSelect = XsltElementReader.TryGetAttribute(element, "select", out var text);
        select = null;
        body = null;
        slotEnd = 0;
        if (!XsltVariableInstruction.HasContent(element))
        {
            return FlowCompile.TryCompileExpression(
                context,
                hasSelect ? text : ".",
                QueryExpressionKind.Value,
                out select
            );
        }

        if (hasSelect)
        {
            FlowCompile.Report(
                context,
                SchematronDiagnosticCodes.ElementMisplaced,
                "An xsl:sort element has either a select attribute or content, not both.",
                element,
                "XTSE1015"
            );
            return false;
        }

        return FlowCompile.TryCompileBody(context, element.Node.FirstChild, out body, out slotEnd);
    }
}
