namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:call-template</c> (XSLT 2.0 section 10.1, #15): a required <see langword="name"/> and <c>xsl:with-param</c> children. The
/// call is checked against the named templates of the stylesheet when it compiles: an unknown name is <c>XTSE0650</c>, a duplicate
/// <c>xsl:with-param</c> is <c>XTSE0670</c>, a non-tunnel one that the template does not declare is <c>XTSE0680</c>, and a required
/// non-tunnel parameter that no <c>xsl:with-param</c> supplies is <c>XTSE0690</c>. The values of the parameters are evaluated in the
/// scope and the focus of the caller.
/// </summary>
/// <remarks>
/// Limitation: <see langword="use-when"/> on an <c>xsl:with-param</c> is not honored.
/// </remarks>
internal sealed class XsltCallTemplateInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "call-template");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        var ok = TryReadName(context, out var written, out var name);
        var names = new List<string>(context.Scope.VariableNames);
        var arguments = new List<XsltCallArgument>();
        ok &= ReadArguments(context, names, arguments);
        IReadOnlyList<XsltTemplateParameterInfo> declared = [];
        var owner = string.Empty;
        if (ok && name.NamespaceName == XsltInstructionRegistry.Namespace && name.LocalName == "original")
        {
            ok = TryResolveOriginal(context, out name);
            written = "xsl:original";
            if (ok)
            {
                ok = context.Templates is { } own && own.TryGet(in name, out _, out owner);
                owner = XsltPackageViews.OriginalOf(owner);
                ok = ok && context.Templates!.TryGetOriginal(in name, out declared);
            }
        }
        else if (ok)
        {
            var known = context.Templates is { } templates && templates.TryGet(in name, out declared, out owner);
            if (!known)
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The template '{written}' that xsl:call-template names is not declared.",
                    element,
                    "XTSE0650"
                );
                ok = false;
            }
        }

        if (ok)
        {
            ok = CheckAgainstSignature(context, written, arguments, declared);
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltCallTemplateExecutable(
            name,
            written,
            arguments.ToArray(),
            names.Count,
            XsltElementResolver.LocationOf(element, null),
            owner
        );
        return true;
    }

    // xsl:original as the name of a call is the template that the enclosing override replaces (XSLT 3.0 section 3.5.3.4, #2344).
    private static bool TryResolveOriginal(XsltCompileContext context, out XPathQName name)
    {
        name = default;
        var node = context.Element.Node.Parent;
        while (!node.IsEmpty && !XsltElementReader.IsXslt(node, "template"))
        {
            node = node.Parent;
        }

        var template = node.IsEmpty ? default : new XPathNode(node);
        if (
            node.IsEmpty
            || !XsltElementReader.IsXslt(node.Parent, "override")
            || !XsltElementReader.TryGetAttribute(template, "name", out var written)
            || !XsltTemplateNames.TryExpand(template, written, context.Scope.Namespaces, out name, out _, out _)
        )
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                "The name xsl:original of xsl:call-template is only valid in a named xsl:template inside xsl:override.",
                context.Element,
                "XTSE0650"
            );
            return false;
        }

        return true;
    }

    private static bool TryReadName(XsltCompileContext context, out string written, out XPathQName name)
    {
        name = default;
        var element = context.Element;
        if (!XsltElementReader.TryGetAttribute(element, "name", out written))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeMissing,
                "The xsl:call-template element has no name attribute.",
                element
            );
            return false;
        }

        if (
            XsltTemplateNames.TryExpand(element, written, context.Scope.Namespaces, out name, out var rule, out var why)
        )
        {
            return true;
        }

        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.AttributeInvalid,
            $"The name '{written}' of the template to call {why}.",
            element,
            rule
        );
        return false;
    }

    // The content is xsl:with-param elements; the value of each is a scratch slot of the scope of the call.
    private static bool ReadArguments(XsltCompileContext context, List<string> names, List<XsltCallArgument> arguments)
    {
        var ok = true;
        for (var child = context.Element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element && XsltElementReader.IsXslt(child, "with-param"))
            {
                ok &= TryReadArgument(context, new XPathNode(child), names, arguments);
            }
            else if (child.Kind == XmlNodeKind.Element)
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "The only children that xsl:call-template allows are xsl:with-param elements.",
                    new XPathNode(child),
                    "XTSE0010"
                );
                ok = false;
            }
            else if (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "The xsl:call-template element has character data as a child.",
                    context.Element,
                    "XTSE0010"
                );
                ok = false;
            }
        }

        return ok;
    }

    internal static bool TryReadArgument(
        XsltCompileContext context,
        XPathNode element,
        List<string> names,
        List<XsltCallArgument> arguments
    )
    {
        var ok = XsltElementReader.TryReadVariableName(context.Problems, element, "xsl:with-param", out var written);
        ok &= XsltTemplateNames.TryReadFlag(context, element, "tunnel", out var tunnel);
        ok &= XsltValueCompiler.TryReadType(context, element, written, out var type);
        var key = XsltSequenceConstructor.VariableKeyOf(element, context.Scope.Namespaces);
        if (ok)
        {
            foreach (var earlier in arguments)
            {
                if (earlier.Tunnel == tunnel && string.Equals(earlier.Key, key, StringComparison.Ordinal))
                {
                    XsltProblems.Report(
                        context.Problems,
                        SchematronDiagnosticCodes.LetDuplicate,
                        $"The call supplies the parameter '{written}' more than once.",
                        element,
                        "XTSE0670"
                    );
                    ok = false;
                    break;
                }
            }
        }

        if (!ok)
        {
            names.Add(string.Empty);
            return false;
        }

        if (!XsltValueCompiler.TryCompile(context, element, written, names, type, out var value))
        {
            return false;
        }

        arguments.Add(new XsltCallArgument(key, written, tunnel, value));
        return true;
    }

    internal static bool CheckAgainstSignature(
        XsltCompileContext context,
        string written,
        List<XsltCallArgument> arguments,
        IReadOnlyList<XsltTemplateParameterInfo> declared
    )
    {
        var ok = true;
        foreach (var argument in arguments)
        {
            if (argument.Tunnel || Declares(declared, argument.Key))
            {
                continue;
            }

            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The call passes the parameter '{argument.Name}', which the template '{written}' does not declare.",
                context.Element,
                "XTSE0680"
            );
            ok = false;
        }

        foreach (var parameter in declared)
        {
            if (!parameter.Required || parameter.Tunnel || Supplies(arguments, parameter.Key))
            {
                continue;
            }

            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeMissing,
                $"The call of the template '{written}' does not supply the required parameter '{parameter.Name}'.",
                context.Element,
                "XTSE0690"
            );
            ok = false;
        }

        return ok;
    }

    private static bool Declares(IReadOnlyList<XsltTemplateParameterInfo> declared, string key)
    {
        foreach (var parameter in declared)
        {
            if (!parameter.Tunnel && string.Equals(parameter.Key, key, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Supplies(List<XsltCallArgument> arguments, string key)
    {
        foreach (var argument in arguments)
        {
            if (!argument.Tunnel && string.Equals(argument.Key, key, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
