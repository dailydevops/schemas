namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.ContextItem;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:template</c> with a <see langword="name"/> (XSLT 2.0 section 10.1, #15): a top-level declaration with <c>xsl:param</c>
/// children and a sequence constructor, called by <c>xsl:call-template</c>. The compile scope is the function scope, so a body reads
/// the schema-level names, its own parameters, and its own locals, and nothing of a phase, pattern, or rule. Every problem is
/// reported through the context and the compile continues after one.
/// </summary>
/// <remarks>
/// Limitations: a template with a <see langword="match"/> attribute (the matching template, #13) is the unsupported construct error;
/// the <see langword="as"/> attribute of the template is not supported either, and neither is <see langword="visibility"/> (packages, #25).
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
        if (
            !XsltTemplateNames.TryExpand(
                element,
                written,
                context.Scope.Namespaces,
                out var name,
                out var rule,
                out var why
            )
        )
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

        if (XsltElementReader.TryGetAttribute(element, "as", out _))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.XsltUnsupported,
                $"The as attribute of the template '{written}' is not supported.",
                element
            );
            ok = false;
        }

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
            contextItem
        );
        executable = new XsltTemplateDeclaration(component);
        return true;
    }

    // XTSE0500: a template has a name, a match, or both; mode and priority belong to a match. A match is the matching template.
    private static bool TryCheckForm(XsltCompileContext context, out string written)
    {
        var element = context.Element;
        var hasName = XsltElementReader.TryGetAttribute(element, "name", out written);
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

        if (hasMatch)
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.XsltUnsupported,
                "The XSLT element 'xsl:template' with a match attribute is not supported; only the named template is.",
                element
            );
            return false;
        }

        if (
            XsltElementReader.TryGetAttribute(element, "mode", out _)
            || XsltElementReader.TryGetAttribute(element, "priority", out _)
        )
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
