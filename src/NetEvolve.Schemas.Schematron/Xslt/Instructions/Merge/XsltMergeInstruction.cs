namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Merge;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.ImportSchema;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:merge</c> (XSLT 3.0 section 15): one or more <c>xsl:merge-source</c> children, each with one or more <c>xsl:merge-key</c>
/// children, then one <c>xsl:merge-action</c>. The instruction is an XSLT 3.0 feature, so any other binding gets the unsupported
/// construct error. The expressions are compiled by the binding of the schema, and every problem is reported through the context; the
/// compile continues after one.
/// </summary>
/// <remarks>
/// Limitations (#1549): <c>use-accumulators</c> and <c>type</c> on <c>xsl:merge-source</c>; <c>validation</c> with <c>strict</c> or
/// <c>lax</c> needs <c>xslt4</c> and exactly one <c>xsl:import-schema</c> without a <c>role</c> (an invalid document of
/// <c>for-each-source</c> is XTTE1510 or XTTE1515; XTTE1512 is not told apart), and <c>validation</c> needs <c>for-each-source</c>; <c>data-type</c> other than text and number, a sequence constructor in place of <see langword="select"/> on <c>xsl:merge-key</c>
/// (#682); a collation other than the codepoint collation (DEF-43, #55); attribute value templates (#681). <c>xsl:fallback</c> inside
/// the instruction is ignored. The corresponding merge keys of all sources must agree in <c>order</c> and <c>data-type</c>.
/// </remarks>
internal sealed class XsltMergeInstruction : IXsltInstruction
{
    private const string CodepointCollation = "http://www.w3.org/2005/xpath-functions/collation/codepoint";
    private static readonly string[] YesNo = ["yes", "no", "true", "false", "1", "0"];
    private static readonly string[] Orders = ["ascending", "descending"];
    private static readonly string[] Validations = ["strict", "lax", "preserve", "strip"];

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "merge");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var binding = context.Binding
            ?? throw new InvalidOperationException(
                "The compiler of the context gave no query binding for an expression."
            );
        if (!QueryBindingNames.IsXslt3OrLater(binding.Name))
        {
            Report(
                context,
                SchematronDiagnosticCodes.XsltUnsupported,
                "The xsl:merge instruction is an XSLT 3.0 feature and needs the xslt3 query binding.",
                context.Element,
                null
            );
            return false;
        }

        var sources = new List<MergeSource>();
        XsltBodyExecutable? action = null;
        var slotEnd = context.Scope.VariableNames.Count;
        var ok = true;
        for (var child = context.Element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            {
                Misplaced(context, context.Element, "The xsl:merge element has no text content.");
                ok = false;
            }
            else if (child.Kind == XmlNodeKind.Element)
            {
                var node = new XPathNode(child);
                if (!XsltUseWhen.TryIsExcluded(context, node, out var excluded))
                {
                    ok = false;
                }
                else if (!excluded)
                {
                    ok &= TryReadChild(context, node, sources, ref action, ref slotEnd);
                }
            }
        }

        ok = ok && CheckStructure(context, sources, action is not null);
        if (!ok)
        {
            return false;
        }

        executable = new XsltMergeExecutable(
            sources.ToArray(),
            action!,
            slotEnd,
            XsltElementResolver.LocationOf(context.Element, null)
        );
        return true;
    }

    private static bool TryReadChild(
        XsltCompileContext context,
        XPathNode child,
        List<MergeSource> sources,
        ref XsltBodyExecutable? action,
        ref int slotEnd
    )
    {
        if (XsltElementReader.IsXslt(child.Node, "merge-source"))
        {
            if (action is not null)
            {
                Misplaced(context, child, "The xsl:merge-source element is not allowed after xsl:merge-action.");
                return false;
            }

            if (!TryReadSource(context, child, out var source))
            {
                return false;
            }

            sources.Add(source);
            return true;
        }

        if (XsltElementReader.IsXslt(child.Node, "merge-action"))
        {
            if (action is not null)
            {
                Misplaced(context, child, "The xsl:merge element has more than one xsl:merge-action.");
                return false;
            }

            var ok = FlowCompile.TryCompileBody(context, child.Node.FirstChild, out var body, out var end);
            action = ok ? body : null;
            slotEnd = Math.Max(slotEnd, end);
            return ok;
        }

        if (XsltElementReader.IsXslt(child.Node, "fallback"))
        {
            return true;
        }

        Misplaced(
            context,
            child,
            "The xsl:merge element has no content other than xsl:merge-source, xsl:merge-action, and xsl:fallback."
        );
        return false;
    }

    // At least one source, an action, and the same number of keys, with the same order and data type, in every source.
    private static bool CheckStructure(XsltCompileContext context, List<MergeSource> sources, bool hasAction)
    {
        if (sources.Count == 0 || !hasAction)
        {
            Misplaced(
                context,
                context.Element,
                sources.Count == 0
                    ? "The xsl:merge element has no xsl:merge-source child."
                    : "The xsl:merge element has no xsl:merge-action child."
            );
            return false;
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var source in sources)
        {
            if (source.Name is not null && !names.Add(source.Name))
            {
                Report(
                    context,
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"Two xsl:merge-source elements of an xsl:merge have the name '{source.Name}'.",
                    context.Element,
                    null
                );
                return false;
            }

            if (!KeysAgree(sources[0].Keys, source.Keys))
            {
                Report(
                    context,
                    SchematronDiagnosticCodes.AttributeInvalid,
                    "The xsl:merge-source elements of an xsl:merge need the same number of xsl:merge-key elements, with the same order and data-type.",
                    context.Element,
                    null
                );
                return false;
            }
        }

        return true;
    }

    private static bool KeysAgree(XsltSortKey[] first, XsltSortKey[] other)
    {
        if (first.Length != other.Length)
        {
            return false;
        }

        for (var i = 0; i < first.Length; i++)
        {
            if (
                first[i].Descending != other[i].Descending
                || first[i].AsText != other[i].AsText
                || first[i].AsNumber != other[i].AsNumber
            )
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryReadSource(XsltCompileContext context, XPathNode element, out MergeSource source)
    {
        context = context.InRoleOf(element);
        source = null!;
        var ok = FlowCompile.TryReadConstant(context, element, "name", "xsl:merge-source", out var name);
        ok &= FlowCompile.TryReadChoice(
            context,
            element,
            "sort-before-merge",
            "xsl:merge-source",
            YesNo,
            out var sortBefore
        );
        ok &= FlowCompile.TryReadChoice(context, element, "streamable", "xsl:merge-source", YesNo, out _);
        ok &= CheckUnsupported(context, element);
        ok &= XsltLoadOptions.TryRead(context, element, "xsl:merge-source", out var loadOptions);
        ok &= TryReadValidation(context, element, ref loadOptions, out var invalidCode);

        QueryExpression? select = null;
        if (XsltElementReader.TryGetAttribute(element, "select", out var selectText))
        {
            ok &= FlowCompile.TryCompileExpression(context, selectText, QueryExpressionKind.Value, out select);
        }
        else
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeMissing,
                "The xsl:merge-source element has no select attribute.",
                element
            );
            ok = false;
        }

        QueryExpression? forEachItem = null;
        if (XsltElementReader.TryGetAttribute(element, "for-each-item", out var itemText))
        {
            ok &= FlowCompile.TryCompileExpression(context, itemText, QueryExpressionKind.Value, out forEachItem);
        }

        QueryExpression? forEachSource = null;
        QueryExpression? loader = null;
        if (XsltElementReader.TryGetAttribute(element, "for-each-source", out var sourceText))
        {
            if (forEachItem is not null)
            {
                Report(
                    context,
                    SchematronDiagnosticCodes.AttributeInvalid,
                    "The xsl:merge-source element has either for-each-item or for-each-source, not both (XTSE3195).",
                    element,
                    null
                );
                ok = false;
            }
            else
            {
                // Every URI is the context item of document(.), which resolves it against the schema base URI and loads it through the resolver.
                ok &= FlowCompile.TryCompileExpression(
                    context,
                    sourceText,
                    QueryExpressionKind.Value,
                    out forEachSource
                );
                ok &= FlowCompile.TryCompileExpression(
                    context,
                    loadOptions is null ? "document(.)" : $"document(., {loadOptions})",
                    QueryExpressionKind.Value,
                    out loader
                );
            }
        }

        ok &= TryReadKeys(context, element, out var keys);
        if (!ok)
        {
            return false;
        }

        source = new MergeSource(
            name?.Trim(),
            forEachItem,
            forEachSource,
            loader,
            invalidCode,
            select!,
            sortBefore is "yes" or "true" or "1",
            keys.ToArray()
        );
        return true;
    }

    // validation: strict and lax add the xsd-validation option to the load of for-each-source, like xsl:source-document (#3145); preserve
    // and strip have no effect on a freshly loaded document. The attribute applies to the documents of for-each-source only.
    private static bool TryReadValidation(
        XsltCompileContext context,
        XPathNode element,
        ref string? loadOptions,
        out string? invalidCode
    )
    {
        invalidCode = null;
        if (!XsltElementReader.TryGetAttribute(element, "validation", out _))
        {
            return true;
        }

        if (XsltElementReader.TryGetAttribute(element, "type", out _))
        {
            Report(
                context,
                SchematronDiagnosticCodes.AttributeInvalid,
                "The xsl:merge-source element has both a validation and a type attribute (XTSE1505).",
                element,
                "XTSE1505"
            );
            return false;
        }

        if (
            !FlowCompile.TryReadChoice(
                context,
                element,
                "validation",
                "xsl:merge-source",
                Validations,
                out var validation
            )
        )
        {
            return false;
        }

        var binding = context.Binding
            ?? throw new InvalidOperationException(
                "The compiler of the context gave no query binding for an expression."
            );
        var strict = validation is "strict" or "lax";
        if (strict && (!QueryBindingNames.IsXslt4(binding.Name) || XsltSchemaImports.ValidatorOf(element) is null))
        {
            Report(
                context,
                SchematronDiagnosticCodes.XsltUnsupported,
                $"validation=\"{validation}\" of xsl:merge-source needs the xslt4 query binding and exactly one xsl:import-schema without a role whose importer can validate.",
                element,
                null
            );
            return false;
        }

        // The spec: without for-each-source the validation and type attributes must both be absent.
        if (!XsltElementReader.TryGetAttribute(element, "for-each-source", out _))
        {
            Report(
                context,
                SchematronDiagnosticCodes.AttributeInvalid,
                "The xsl:merge-source element has a validation attribute without a for-each-source attribute.",
                element,
                null
            );
            return false;
        }

        if (strict)
        {
            invalidCode = validation is "strict" ? "XTTE1510" : "XTTE1515";
            var entry = $"'xsd-validation': '{validation}'";
            loadOptions = loadOptions is null
                ? $"map{{{entry}}}"
                : $"{loadOptions.Substring(0, loadOptions.Length - 1)}, {entry}}}";
        }

        return true;
    }

    private static bool CheckUnsupported(XsltCompileContext context, XPathNode element)
    {
        string? reason = null;
        if (XsltElementReader.TryGetAttribute(element, "use-accumulators", out _))
        {
            reason = "The use-accumulators attribute of xsl:merge-source is not supported (#1549).";
        }
        else if (
            XsltElementReader.TryGetAttribute(element, "type", out _)
            && !XsltElementReader.TryGetAttribute(element, "validation", out _)
        )
        {
            reason = "The attribute type of xsl:merge-source is not supported (DEF-11, #23).";
        }

        if (reason is null)
        {
            return true;
        }

        Report(context, SchematronDiagnosticCodes.XsltUnsupported, reason, element, null);
        return false;
    }

    private static bool TryReadKeys(XsltCompileContext context, XPathNode source, out List<XsltSortKey> keys)
    {
        keys = [];
        var ok = true;
        for (var child = source.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            {
                Misplaced(context, source, "The xsl:merge-source element has no text content.");
                ok = false;
            }
            else if (child.Kind == XmlNodeKind.Element && !XsltElementReader.IsXslt(child, "fallback"))
            {
                var node = new XPathNode(child);
                if (!XsltElementReader.IsXslt(child, "merge-key"))
                {
                    Misplaced(context, node, "The xsl:merge-source element has no content other than xsl:merge-key.");
                    ok = false;
                }
                else if (TryReadKey(context, node, out var key))
                {
                    keys.Add(key);
                }
                else
                {
                    ok = false;
                }
            }
        }

        if (ok && keys.Count == 0)
        {
            Misplaced(context, source, "The xsl:merge-source element has no xsl:merge-key child.");
            ok = false;
        }

        return ok;
    }

    private static bool TryReadKey(XsltCompileContext context, XPathNode element, out XsltSortKey key)
    {
        context = context.InRoleOf(element);
        key = null!;
        var ok = FlowCompile.TryReadChoice(context, element, "order", "xsl:merge-key", Orders, out var order);
        ok &= FlowCompile.TryReadConstant(context, element, "data-type", "xsl:merge-key", out var dataType);
        ok &= FlowCompile.TryReadConstant(context, element, "collation", "xsl:merge-key", out var collation);
        ok &= FlowCompile.TryReadConstant(context, element, "lang", "xsl:merge-key", out var lang);
        ok &= FlowCompile.TryReadConstant(context, element, "case-order", "xsl:merge-key", out var caseOrder);
        ok &= CheckKeySupported(context, element, dataType, collation, lang, caseOrder);

        var hasSelect = XsltElementReader.TryGetAttribute(element, "select", out var text);
        QueryExpression? select = null;
        if (XsltVariableInstruction.HasContent(element))
        {
            Report(
                context,
                hasSelect ? SchematronDiagnosticCodes.ElementMisplaced : SchematronDiagnosticCodes.XsltUnsupported,
                hasSelect
                    ? "An xsl:merge-key element has either a select attribute or content, not both."
                    : "The XSLT element 'xsl:merge-key' with a sequence constructor is not supported; use the select attribute (#682).",
                element,
                null
            );
            ok = false;
        }
        else if (!hasSelect)
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeMissing,
                "The xsl:merge-key element has no select attribute.",
                element
            );
            ok = false;
        }
        else
        {
            ok &= FlowCompile.TryCompileExpression(context, text, QueryExpressionKind.Value, out select);
        }

        if (!ok)
        {
            return false;
        }

        key = new XsltSortKey(
            select!,
            null,
            0,
            string.Equals(order, "descending", StringComparison.Ordinal),
            string.Equals(dataType, "text", StringComparison.Ordinal),
            string.Equals(dataType, "number", StringComparison.Ordinal),
            XsltElementResolver.LocationOf(element, null),
            composite: QueryBindingNames.IsXslt4(context.Binding?.Name)
        );
        return true;
    }

    private static bool CheckKeySupported(
        XsltCompileContext context,
        XPathNode element,
        string? dataType,
        string? collation,
        string? lang,
        string? caseOrder
    )
    {
        string? reason = null;
        if (dataType is not null && dataType is not ("text" or "number"))
        {
            reason = $"The data-type '{dataType}' is not supported; text and number are (#682).";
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

        if (reason is null)
        {
            return true;
        }

        Report(context, SchematronDiagnosticCodes.XsltUnsupported, reason, element, null);
        return false;
    }

    private static void Report(
        XsltCompileContext context,
        DiagnosticCode code,
        string message,
        XPathNode element,
        string? constraint
    ) => XsltProblems.Report(context.Problems, code, message, element, constraint);

    private static void Misplaced(XsltCompileContext context, XPathNode element, string message) =>
        Report(context, SchematronDiagnosticCodes.ElementMisplaced, message, element, FlowCompile.MisplacedConstraint);
}
