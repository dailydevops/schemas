namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Evaluate;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Scopes;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Schematron.Xslt.Templates;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:evaluate</c> (XSLT 3.0 section 10.4, DEF-10, issue #22): the <c>xpath</c> expression yields the text of a second
/// expression, which is compiled at run time through the XPath binding with a restricted static context (only the
/// <c>xsl:with-param</c> variables and the namespaces of <c>namespace-context</c>) and evaluated with the <c>context-item</c> as
/// the focus. Without <see cref="DynamicEvaluationSettings"/> the instruction only reports that dynamic evaluation is disabled.
/// </summary>
/// <remarks>
/// Limitations: <c>base-uri</c>, <c>schema-aware</c>, and <c>xpath-default-namespace</c> are rejected; <c>xsl:with-param</c> takes
/// only the attribute <see langword="select"/>, and the attributes <c>tunnel</c> and <see langword="as"/> of a parameter are not read; the attribute
/// <see langword="as"/> of the element is limited to the atomic types that the variable declarations check. <c>xsl:fallback</c>
/// children are ignored, because the element is supported.
/// </remarks>
internal sealed class XsltEvaluateInstruction : IXsltInstruction
{
    private static int _nextId;

    private readonly DynamicEvaluationSettings? _settings;

    internal XsltEvaluateInstruction(DynamicEvaluationSettings? settings) => _settings = settings;

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "evaluate");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    internal bool IsEnabled => _settings is not null;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        if (_settings is null)
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.XsltUnsupported,
                "The XSLT element 'xsl:evaluate' is not available: dynamic evaluation is disabled. Enable it with SchematronCompileOptions.AllowDynamicEvaluation.",
                element
            );
            return false;
        }

        var ok = RejectUnsupportedAttributes(context, element);

        // XSLT 4.0 draft: the default of trusted is no, so an evaluated expression reaches no external resource; XSLT 3.0 has no such attribute.
        var trusted = true;
        if (string.Equals(context.Binding?.Name, "xslt4", StringComparison.Ordinal))
        {
            ok &= XsltTemplateNames.TryReadFlag(context, element, "trusted", out trusted);
        }

        QueryExpression? xpath = null;
        if (XsltElementReader.TryGetAttribute(element, "xpath", out var xpathText))
        {
            ok &= FlowCompile.TryCompileExpression(context, xpathText, QueryExpressionKind.Value, out xpath);
        }
        else
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeMissing,
                "The xsl:evaluate element has no xpath attribute.",
                element,
                "XTSE0010"
            );
            ok = false;
        }

        ok &= TryCompileOptional(context, element, "context-item", out var contextItem);
        ok &= TryCompileOptional(context, element, "namespace-context", out var namespaceContext);
        string? declaredType = null;
        if (
            XsltElementReader.TryGetAttribute(element, "as", out var typeText)
            && !ConstantValue.TryGetSupportedType(typeText, context.Scope.Namespaces, out declaredType)
        )
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.Unsupported,
                $"The type '{typeText}' of the xsl:evaluate element is not supported; only xs:string, xs:boolean, xs:double, and xs:integer are checked.",
                element
            );
            ok = false;
        }

        var names = new List<string>(context.Scope.VariableNames);
        var slots = new List<int>();
        var values = new List<QueryExpression>();
        ok &= TryReadParameters(context, element, names, slots, values);
        if (!ok)
        {
            return false;
        }

        var variableNames = new string[names.Count];
        for (var i = 0; i < variableNames.Length; i++)
        {
            variableNames[i] = string.Empty;
        }

        foreach (var slot in slots)
        {
            variableNames[slot] = names[slot];
        }

        executable = new XsltEvaluateExecutable(
            _settings,
            context.Binding
                ?? throw new InvalidOperationException("The compiler of the context gave no query binding."),
            context.Scope,
            xpath!,
            contextItem,
            namespaceContext,
            declaredType,
            trusted,
            slots.ToArray(),
            values.ToArray(),
            variableNames,
            System.Threading.Interlocked.Increment(ref _nextId),
            XsltElementResolver.LocationOf(element, null)
        );
        return true;
    }

    private static bool RejectUnsupportedAttributes(XsltCompileContext context, XPathNode element)
    {
        var ok = true;
        foreach (var name in new[] { "base-uri", "schema-aware", "xpath-default-namespace" })
        {
            if (XsltElementReader.TryGetAttribute(element, name, out _))
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.Unsupported,
                    $"The attribute '{name}' of the xsl:evaluate element is not supported.",
                    element
                );
                ok = false;
            }
        }

        return ok;
    }

    private static bool TryCompileOptional(
        XsltCompileContext context,
        XPathNode element,
        string attribute,
        out QueryExpression? expression
    )
    {
        expression = null;
        return !XsltElementReader.TryGetAttribute(element, attribute, out var text)
            || FlowCompile.TryCompileExpression(context, text, QueryExpressionKind.Value, out expression);
    }

    private static bool TryReadParameters(
        XsltCompileContext context,
        XPathNode element,
        List<string> names,
        List<int> slots,
        List<QueryExpression> values
    )
    {
        var ok = true;
        var outer = context.Scope.VariableNames.Count;
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            var node = new XPathNode(child);
            if (child.Kind == XmlNodeKind.Text && XsltElementReader.IsWhitespace(child.StringValue))
            {
                continue;
            }

            if (child.Kind != XmlNodeKind.Element && child.Kind != XmlNodeKind.Text)
            {
                continue;
            }

            if (child.Kind == XmlNodeKind.Element && XsltElementReader.IsXslt(child, "fallback"))
            {
                continue;
            }

            if (child.Kind != XmlNodeKind.Element || !XsltElementReader.IsXslt(child, "with-param"))
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "The xsl:evaluate element allows only xsl:with-param and xsl:fallback children.",
                    child.Kind == XmlNodeKind.Element ? node : element,
                    "XTSE0010"
                );
                ok = false;
                continue;
            }

            ok &= TryReadParameter(context, node, outer, names, slots, values);
        }

        return ok;
    }

    private static bool TryReadParameter(
        XsltCompileContext context,
        XPathNode param,
        int outer,
        List<string> names,
        List<int> slots,
        List<QueryExpression> values
    )
    {
        context = context.InRoleOf(param);
        if (!XsltElementReader.TryReadVariableName(context.Problems, param, "xsl:with-param", out var name))
        {
            return false;
        }

        var key = XsltSequenceConstructor.VariableKeyOf(param, context.Scope.Namespaces);
        if (names.IndexOf(key, outer) >= 0)
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The xsl:evaluate element has two parameters named '{name}'.",
                param,
                "XTSE0670"
            );
            return false;
        }

        if (
            !XsltElementReader.TryGetAttribute(param, "select", out var select)
            || XsltVariableInstruction.HasContent(param)
        )
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.XsltUnsupported,
                "The XSLT element 'xsl:with-param' of xsl:evaluate needs a select attribute and no content; a sequence constructor is not supported.",
                param
            );
            return false;
        }

        if (!FlowCompile.TryCompileExpression(context, select, QueryExpressionKind.Value, out var value))
        {
            return false;
        }

        slots.Add(names.Count);
        names.Add(key);
        values.Add(value);
        return true;
    }
}
