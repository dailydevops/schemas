namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Collections.Generic;
using System.Globalization;
using NetEvolve.Schemas.Schematron.Patterns;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.ContextItem;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:template</c> with a <see langword="name"/> (XSLT 2.0 section 10.1, #15), a <see langword="match"/> pattern (section 6, #13), or
/// both: a top-level declaration with <c>xsl:param</c> children and a sequence constructor, called by <c>xsl:call-template</c> or
/// chosen for a node by <c>xsl:apply-templates</c>. The pattern is compiled by the shared pattern matcher in the same scope. The compile scope is the function scope, so a body reads
/// the schema-level names, its own parameters, and its own locals, and nothing of a phase, pattern, or rule. Every problem is
/// reported through the context and the compile continues after one.
/// </summary>
/// <remarks>
/// The <see langword="as"/> attribute is the type of the result: the body runs into an item sink, the value is converted to the type,
/// and the items go to the caller (XTTE0505 when it does not match). Limitations: a caller that builds only text gets a problem for
/// a template with an <see langword="as"/> attribute, and <see langword="visibility"/> is not supported (packages, #25).
/// </remarks>
internal sealed class XsltTemplateInstruction : IXsltInstruction
{
    private const string ParamLocalName = "param";
    private const string ContextItemLocalName = "context-item";

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "template");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Declaration;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        if (!TryCheckForm(context, out var written))
        {
            return false;
        }

        var ok = true;
        XPathQName? name = null;
        if (written is not null)
        {
            if (
                XsltTemplateNames.TryExpand(
                    element,
                    written,
                    context.Scope.Namespaces,
                    out var expanded,
                    out var rule,
                    out var why
                )
            )
            {
                name = expanded;
            }
            else
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The name '{written}' of the template {why}.",
                    element,
                    rule
                );
                ok = false;
            }
        }

        ok &= TryCompileMatch(context, out var match, out var matchText);
        ok &= TryReadPriority(context, matchText is not null, out var priority);
        ok &= XsltModes.TryReadTemplateModes(context, out var modes);
        written ??= matchText ?? string.Empty;

        ok &= TryReadResultType(context, written, out var resultType);

        var names = new List<string>(context.Scope.VariableNames);
        var slotBase = names.Count;
        var parameters = new List<XsltTemplateParameter>();
        var bodyStart = ReadHead(context, names, parameters, out var contextItem, out var headOk);
        ok &= headOk;
        ok &= XsltSequenceConstructor.TryCompile(context, bodyStart, names, out var body);
        if (!ok)
        {
            return false;
        }

        var component = new XsltTemplateComponent(
            name,
            written,
            parameters,
            body,
            slotBase,
            names.Count - slotBase,
            SchemaSlots(body, parameters, slotBase),
            XsltElementResolver.LocationOf(element, null),
            contextItem,
            match,
            priority,
            modes,
            resultType
        );
        executable = new XsltTemplateDeclaration(component);
        return true;
    }

    private static bool TryReadResultType(XsltCompileContext context, string written, out XsltSequenceType? result)
    {
        result = null;
        var element = context.Element;
        if (!XsltElementReader.TryGetAttribute(element, "as", out var typeText))
        {
            return true;
        }

        if (
            XsltSequenceType.TryParse(
                typeText,
                XsltElementReader.StaticContext(element, context.Binding),
                out result,
                out var diagnostic
            )
        )
        {
            return true;
        }

        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.ExpressionInvalid,
            $"The type '{typeText}' of the template '{written}' is not valid: {diagnostic.Message}",
            element,
            diagnostic.Code
        );
        return false;
    }

    // XTSE0500: a template has a name, a match, or both; mode and priority belong to a match. A match is the matching template.
    private static bool TryCheckForm(XsltCompileContext context, out string? written)
    {
        var element = context.Element;
        var hasName = XsltElementReader.TryGetAttribute(element, "name", out written);
        written = hasName ? written : null;
        var hasMatch = XsltElementReader.TryGetAttribute(element, "match", out _);
        if (!hasName && !hasMatch)
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeMissing,
                "The xsl:template element has neither a name nor a match attribute.",
                element,
                "XTSE0500"
            );
            return false;
        }

        var hasMode = XsltElementReader.TryGetAttribute(element, "mode", out _);
        if (!hasMatch && (hasMode || XsltElementReader.TryGetAttribute(element, "priority", out _)))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                "The mode and priority attributes of xsl:template need a match attribute.",
                element,
                "XTSE0500"
            );
            return false;
        }

        return true;
    }

    // The match pattern, compiled by the shared pattern matcher in the scope of the template as the patterns of xsl:key are.
    private static bool TryCompileMatch(XsltCompileContext context, out CompiledPattern? match, out string? text)
    {
        match = null;
        if (!XsltElementReader.TryGetAttribute(context.Element, "match", out text))
        {
            text = null;
            return true;
        }

        var binding = context.Binding
            ?? throw new InvalidOperationException(
                "The compiler of the context gave no query binding for an expression."
            );
        if (
            new PatternMatcher(binding).TryCompile(
                text,
                PatternUse.TemplateMatch,
                context.Scope,
                out var compiled,
                out var found
            )
        )
        {
            match = compiled;
            return true;
        }

        context.Problems.Add(in found);
        return false;
    }

    // XTSE0530: the priority is an xs:decimal, so a sign and a decimal point but no exponent.
    private static bool TryReadPriority(XsltCompileContext context, bool hasMatch, out decimal? priority)
    {
        priority = null;
        if (!hasMatch || !XsltElementReader.TryGetAttribute(context.Element, "priority", out var text))
        {
            return true;
        }

        if (
            decimal.TryParse(
                text,
                NumberStyles.AllowLeadingSign
                    | NumberStyles.AllowDecimalPoint
                    | NumberStyles.AllowLeadingWhite
                    | NumberStyles.AllowTrailingWhite,
                CultureInfo.InvariantCulture,
                out var value
            )
        )
        {
            priority = value;
            return true;
        }

        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.AttributeInvalid,
            $"The priority '{text}' of the template is not a decimal number.",
            context.Element,
            "XTSE0530"
        );
        return false;
    }

    // The schema-level slots that the body and the defaults read; the slots of the template itself are bound by the call.
    private static int[] SchemaSlots(XsltBodyExecutable body, List<XsltTemplateParameter> parameters, int slotBase)
    {
        var slots = new List<int>();
        Collect(body.ReferencedSlots, slotBase, slots);
        foreach (var parameter in parameters)
        {
            if (parameter.Default is { } value)
            {
                Collect(value.ReferencedSlots, slotBase, slots);
            }
        }

        slots.Sort();
        return slots.ToArray();
    }

    private static void Collect(ReadOnlySpan<int> referenced, int slotBase, List<int> slots)
    {
        foreach (var slot in referenced)
        {
            if (slot < slotBase && !slots.Contains(slot))
            {
                slots.Add(slot);
            }
        }
    }

    // Reads the xsl:param children at the start of the content and returns the first node of the body.
    private static XmlNode ReadHead(
        XsltCompileContext context,
        List<string> names,
        List<XsltTemplateParameter> parameters,
        out XsltTemplateContextItem? contextItem,
        out bool ok
    )
    {
        ok = true;
        contextItem = null;
        var child = context.Element.Node.FirstChild;
        for (; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element && XsltElementReader.IsXslt(child, ContextItemLocalName))
            {
                // XSLT 3.0 section 10.3.1: xsl:context-item comes first, before the xsl:param children, and only once.
                var item = new XPathNode(child);
                if (parameters.Count > 0 || contextItem is not null)
                {
                    XsltProblems.Report(
                        context.Problems,
                        SchematronDiagnosticCodes.ElementMisplaced,
                        "The xsl:context-item element must be the first child of xsl:template and may occur once (XTSE0010).",
                        item,
                        "XTSE0010"
                    );
                    ok = false;
                }
                else
                {
                    ok &= XsltGlobalContextItemInstruction.TryRead(
                        context,
                        item,
                        "xsl:context-item",
                        out var use,
                        out var type
                    );
                    contextItem = new XsltTemplateContextItem(use, type, XsltElementResolver.LocationOf(item, null));
                }
            }
            else if (child.Kind == XmlNodeKind.Element && XsltElementReader.IsXslt(child, ParamLocalName))
            {
                ok &= TryReadParameter(context, new XPathNode(child), names, parameters);
            }
            else if (
                child.Kind == XmlNodeKind.Element
                || (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            )
            {
                break;
            }
        }

        return child;
    }

    private static bool TryReadParameter(
        XsltCompileContext context,
        XPathNode element,
        List<string> names,
        List<XsltTemplateParameter> parameters
    )
    {
        var slot = names.Count;
        var ok = XsltElementReader.TryReadVariableName(context.Problems, element, "xsl:param", out var written);
        ok &= XsltTemplateNames.TryReadFlag(context, element, "required", out var required);
        ok &= XsltTemplateNames.TryReadFlag(context, element, "tunnel", out var tunnel);
        var key = XsltSequenceConstructor.VariableKeyOf(element, context.Scope.Namespaces);
        ok &= XsltValueCompiler.TryReadType(context, element, written, out var type);
        if (ok && IsDuplicate(parameters, key))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.LetDuplicate,
                $"The template has two parameters named '{written}'.",
                element,
                "XTSE0580"
            );
            ok = false;
        }

        XsltBoundValue? value = null;
        if (ok && required)
        {
            ok = !HasDefault(context, element, written);
            names.Add(string.Empty);
        }
        else if (ok)
        {
            ok = XsltValueCompiler.TryCompile(context, element, written, names, type, out value);
        }
        else
        {
            names.Add(string.Empty);
        }

        // A failed parameter still takes its slot and its name, so a later reference is not reported again as undefined.
        names[slot] = key;
        if (ok)
        {
            parameters.Add(
                new XsltTemplateParameter(
                    written,
                    key,
                    slot,
                    type,
                    required,
                    tunnel,
                    value,
                    XsltElementResolver.LocationOf(element, null)
                )
            );
        }

        return ok;
    }

    private static bool IsDuplicate(List<XsltTemplateParameter> parameters, string key)
    {
        foreach (var earlier in parameters)
        {
            if (string.Equals(earlier.Key, key, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    // A required parameter has no default: a select attribute or content is the static error XTSE0010.
    private static bool HasDefault(XsltCompileContext context, XPathNode element, string written)
    {
        if (
            !XsltElementReader.TryGetAttribute(element, "select", out _) && !XsltVariableInstruction.HasContent(element)
        )
        {
            return false;
        }

        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.AttributeInvalid,
            $"The required parameter '{written}' has a default value, which a required parameter does not have.",
            element,
            "XTSE0010"
        );
        return true;
    }
}
