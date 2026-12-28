namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Scopes;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:iterate</c> (XSLT 3.0 section 8.1): a required <see langword="select"/>, the <c>xsl:param</c> elements that declare the
/// iteration parameters with their initial values, an optional <c>xsl:on-completion</c>, and a sequence constructor that runs once per
/// item with the item as the context item. The parameters are visible in the body and in the completion, not in each other's
/// initial value, which is evaluated with the focus of the instruction.
/// </summary>
/// <remarks>
/// Limitations: an <c>xsl:param</c> takes its value from <see langword="select"/> only (the empty string without it), its
/// <see langword="as"/> type is limited to the types the scopes of the package check, and <see langword="required"/> and <see langword="tunnel"/> are not
/// supported.
/// </remarks>
internal sealed class XsltIterateInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "iterate");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        QueryExpression? select = null;
        bool ok;
        if (XsltElementReader.TryGetAttribute(element, "select", out var text))
        {
            ok = FlowCompile.TryCompileExpression(context, text, QueryExpressionKind.Value, out select);
        }
        else
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeMissing,
                "The xsl:iterate element has no select attribute.",
                element
            );
            ok = false;
        }

        var names = new List<string>(context.Scope.VariableNames);
        var slots = new List<int>();
        var inits = new List<QueryExpression>();
        var child = element.Node.FirstChild;
        XPathNode? completion = null;
        for (; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            {
                break;
            }

            if (child.Kind != XmlNodeKind.Element)
            {
                continue;
            }

            if (completion is null && XsltElementReader.IsXslt(child, "param"))
            {
                ok &= TryReadParameter(context, new XPathNode(child), names, slots, inits);
            }
            else if (completion is null && XsltElementReader.IsXslt(child, "on-completion"))
            {
                completion = new XPathNode(child);
            }
            else
            {
                break;
            }
        }

        var parameterNames = new List<string>(names);
        ok &= XsltSequenceConstructor.TryCompile(context, child, names, out var body);
        QueryExpression? completionSelect = null;
        XsltBodyExecutable? completionBody = null;
        var slotEnd = names.Count;
        if (completion is { } on)
        {
            ok &= TryReadCompletion(context, on, parameterNames, out completionSelect, out completionBody);
            slotEnd = Math.Max(slotEnd, parameterNames.Count);
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltIterateExecutable(
            select!,
            slots.ToArray(),
            inits.ToArray(),
            body,
            completionSelect,
            completionBody,
            slotEnd,
            XsltElementResolver.LocationOf(element, null)
        );
        return true;
    }

    private static bool TryReadParameter(
        XsltCompileContext context,
        XPathNode element,
        List<string> names,
        List<int> slots,
        List<QueryExpression> inits
    )
    {
        context = context.InRoleOf(element);
        var outer = context.Scope;
        var ok = XsltElementReader.TryReadVariableName(context.Problems, element, "xsl:param", out var name);
        var key = XsltSequenceConstructor.VariableKeyOf(element, outer.Namespaces);

        // The slot of a failed parameter is kept, so the slots of the later ones stay where the compile expects them.
        var slot = names.Count;
        if (ok && names.IndexOf(key, outer.VariableNames.Count) >= 0)
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The xsl:iterate element has two parameters named '{name}'.",
                element,
                "XTSE0580"
            );
            ok = false;
        }

        names.Add(key);
        string? declared = null;
        if (
            XsltElementReader.TryGetAttribute(element, "as", out var typeText)
            && !ConstantValue.TryGetSupportedType(typeText, outer.Namespaces, out declared)
        )
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.Unsupported,
                $"The type '{typeText}' of the parameter '{name}' is not supported; only xs:string, xs:boolean, xs:double, and xs:integer are checked.",
                element
            );
            ok = false;
        }

        var hasSelect = XsltElementReader.TryGetAttribute(element, "select", out var select);
        if (!hasSelect && XsltVariableInstruction.HasContent(element))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.XsltUnsupported,
                "The XSLT element 'xsl:param' with a sequence constructor is not supported; use the select attribute.",
                element
            );
            ok = false;
        }

        if (!ok)
        {
            return false;
        }

        var binding = context.Binding
            ?? throw new InvalidOperationException(
                "The compiler of the context gave no query binding for an expression."
            );
        var valueScope = new QueryStaticScope(
            outer.Namespaces,
            outer.VariableNames,
            outer.BaseUri,
            outer.Edition,
            declared,
            defaultCollation: outer.DefaultCollation,
            schemaRole: outer.SchemaRole
        );
        if (
            !binding.TryCompile(
                (hasSelect ? select : "''"),
                QueryExpressionKind.Value,
                valueScope,
                out var value,
                out var found
            )
        )
        {
            context.Problems.Add(in found);
            return false;
        }

        slots.Add(slot);
        inits.Add(value);
        return true;
    }

    // The completion sees the parameters and no focus; its select or its sequence constructor is the result.
    private static bool TryReadCompletion(
        XsltCompileContext context,
        XPathNode element,
        List<string> names,
        out QueryExpression? select,
        out XsltBodyExecutable? body
    )
    {
        context = context.InRoleOf(element);
        select = null;
        body = null;
        var outer = context.Scope;
        if (!XsltElementReader.TryGetAttribute(element, "select", out var text))
        {
            return XsltSequenceConstructor.TryCompile(context, element.Node.FirstChild, names, out body);
        }

        if (XsltVariableInstruction.HasContent(element))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.ElementMisplaced,
                "An xsl:on-completion element has either a select attribute or content, not both.",
                element,
                "XTSE3185"
            );
            return false;
        }

        var binding = context.Binding
            ?? throw new InvalidOperationException(
                "The compiler of the context gave no query binding for an expression."
            );
        var scope = new QueryStaticScope(
            outer.Namespaces,
            names.ToArray(),
            outer.BaseUri,
            outer.Edition,
            defaultCollation: outer.DefaultCollation,
            schemaRole: outer.SchemaRole
        );
        if (binding.TryCompile(text, QueryExpressionKind.Value, scope, out select, out var found))
        {
            return true;
        }

        context.Problems.Add(in found);
        return false;
    }
}
