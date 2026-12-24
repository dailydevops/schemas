namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The entry of <see cref="XsltSyntheticElement.NamedTemplateCall"/> (XSLT 4.0, "Invoking Named Templates using Extension
/// Instructions", #2910): an element in a designated extension namespace, with no host registered instruction, whose expanded name is
/// the name of a named template calls that template. Its attributes outside the XSLT namespace are the parameters; the value of each
/// is read by the declared type of the parameter (an attribute value template for an atomic type, an XPath expression otherwise).
/// The call then behaves like <c>xsl:call-template</c>, including its checks.
/// </summary>
/// <remarks>
/// Limitation: a parameter whose type is a union written in parentheses is read as an XPath expression. When no template has the
/// name, the element is an extension instruction that is not supported: its <c>xsl:fallback</c> children run, or it is NES3204.
/// </remarks>
internal sealed class XsltNamedTemplateCallInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "named-template-call");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        var names = element.Tree!.Names;
        var name = new XPathQName(
            element.Node.Name.NamespaceUri.IsEmpty ? string.Empty : names.GetString(element.Node.Name.NamespaceUri),
            names.GetString(element.Node.Name.Local)
        );
        var written = names.GetString(element.Node.Name.Local);
        if (context.Templates is not { } templates || !templates.TryGet(in name, out var declared, out var owner))
        {
            return CompileUnknown(context, written, out executable, out problem);
        }

        var slots = new List<string>(context.Scope.VariableNames);
        var arguments = new List<XsltCallArgument>();
        var ok = true;
        for (var attribute = element.Node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            var attributeNamespace = attribute.Name.NamespaceUri.IsEmpty
                ? string.Empty
                : names.GetString(attribute.Name.NamespaceUri);
            if (string.Equals(attributeNamespace, XsltInstructionRegistry.Namespace, StringComparison.Ordinal))
            {
                continue;
            }

            var local = names.GetString(attribute.Name.Local);
            var key = VariableKey.Of(attributeNamespace, local);
            ok &= TryReadArgument(context, element, attribute.StringValue, local, key, declared, slots, arguments);
        }

        if (!ok || !XsltCallTemplateInstruction.CheckAgainstSignature(context, written, arguments, declared))
        {
            return false;
        }

        executable = new XsltCallTemplateExecutable(
            name,
            written,
            arguments.ToArray(),
            slots.Count,
            XsltElementResolver.LocationOf(element, null),
            owner
        );
        return true;
    }

    private static bool CompileUnknown(
        XsltCompileContext context,
        string written,
        out XsltExecutable executable,
        out SchematronProblem problem
    )
    {
        for (var child = context.Element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (XsltElementReader.IsXslt(child, "fallback"))
            {
                return new XsltFallbackInstruction().TryCompile(context, out executable, out problem);
            }
        }

        executable = null!;
        problem = default;
        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.XsltUnsupported,
            $"The extension instruction '{written}' is not supported and has no xsl:fallback.",
            context.Element
        );
        return false;
    }

    private static bool TryReadArgument(
        XsltCompileContext context,
        XPathNode element,
        string text,
        string written,
        string key,
        IReadOnlyList<XsltTemplateParameterInfo> declared,
        List<string> slots,
        List<XsltCallArgument> arguments
    )
    {
        var kind = XsltParameterValueKind.Expression;
        foreach (var parameter in declared)
        {
            if (!parameter.Tunnel && string.Equals(parameter.Key, key, StringComparison.Ordinal))
            {
                kind = parameter.ValueKind;
                break;
            }
        }

        var select = text;
        if (kind != XsltParameterValueKind.Expression)
        {
            if (!AttributeValueTemplate.TryToXPath(context, element, written, text, out var avt))
            {
                slots.Add(string.Empty);
                return false;
            }

            select =
                kind == XsltParameterValueKind.Boolean
                    ? $"for $s in normalize-space({avt}) return if ($s = ('yes', '1')) then true() else if ($s = ('no', '0')) then false() else xs:boolean($s)"
                    : $"xs:untypedAtomic({avt})";
        }

        if (!XsltValueCompiler.TryCompile(context, element, written, slots, null, out var value, select))
        {
            return false;
        }

        arguments.Add(new XsltCallArgument(key, written, false, value));
        return true;
    }
}
