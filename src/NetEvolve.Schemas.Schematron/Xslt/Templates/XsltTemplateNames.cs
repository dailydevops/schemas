namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// Reads what the declaration and the call of a named template share: the expanded name of a template (XSLT 2.0 section 10.1: a QName
/// whose unprefixed form is in no namespace), the <c>yes</c> or <c>no</c> flags, and the <c>xsl:param</c> head of a declaration.
/// </summary>
internal static class XsltTemplateNames
{
    /// <summary>Expands a template name; the in-scope namespaces of the element come first, then the prefixes that the schema declares.</summary>
    /// <param name="element">The element that holds the name.</param>
    /// <param name="written">The name as written.</param>
    /// <param name="namespaces">The namespaces of the schema.</param>
    /// <param name="name">The expanded name when the result is <see langword="true"/>.</param>
    /// <param name="constraint">The error code of the rule when the result is <see langword="false"/>.</param>
    /// <param name="reason">The reason when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when the name is a QName whose prefix is bound.</returns>
    internal static bool TryExpand(
        XPathNode element,
        string written,
        IReadOnlyList<SchematronNamespace> namespaces,
        out XPathQName name,
        out string? constraint,
        out string? reason
    )
    {
        name = default;
        constraint = null;
        reason = null;
        if (!XsltElementReader.TryParseQName(written, out var prefix, out var local))
        {
            constraint = "XTSE0020";
            reason = "is not a QName";
        }
        else if (prefix is null)
        {
            name = new XPathQName(string.Empty, local);
        }
        else if (TryResolve(element, prefix, namespaces, out var uri))
        {
            name = new XPathQName(uri, local);
        }
        else
        {
            constraint = "XTSE0280";
            reason = $"uses the prefix '{prefix}', which is not bound to a namespace";
        }

        return reason is null;
    }

    private static bool TryResolve(
        XPathNode element,
        string prefix,
        IReadOnlyList<SchematronNamespace> namespaces,
        out string namespaceName
    )
    {
        if (XsltElementReader.TryResolvePrefix(element, prefix, out namespaceName))
        {
            return true;
        }

        for (var i = namespaces.Count - 1; i >= 0; i--)
        {
            if (string.Equals(namespaces[i].Prefix, prefix, StringComparison.Ordinal))
            {
                namespaceName = namespaces[i].NamespaceName;
                return true;
            }
        }

        return false;
    }

    /// <summary>Reads a <c>yes</c> or <c>no</c> attribute (the spellings true, false, 1, and 0 are XSLT 3.0).</summary>
    /// <param name="element">The element.</param>
    /// <param name="attribute">The attribute name.</param>
    /// <param name="value">The value; <see langword="false"/> when the attribute is absent or invalid.</param>
    /// <returns><see langword="false"/> when the attribute is present and neither yes nor no; the caller reports it.</returns>
    internal static bool TryReadFlag(XPathNode element, string attribute, out bool value)
    {
        value = false;
        if (!XsltElementReader.TryGetAttribute(element, attribute, out var text))
        {
            return true;
        }

        switch (text.Trim())
        {
            case "yes":
            case "true":
            case "1":
                value = true;
                return true;
            case "no":
            case "false":
            case "0":
                return true;
            default:
                return false;
        }
    }

    /// <summary>Reads a flag and reports an invalid value as <c>XTSE0020</c>.</summary>
    /// <param name="context">The compile context that receives the problem.</param>
    /// <param name="element">The element.</param>
    /// <param name="attribute">The attribute name.</param>
    /// <param name="value">The value.</param>
    /// <returns><see langword="false"/> when a problem was reported.</returns>
    internal static bool TryReadFlag(XsltCompileContext context, XPathNode element, string attribute, out bool value)
    {
        if (TryReadFlag(element, attribute, out value))
        {
            return true;
        }

        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.AttributeInvalid,
            $"The value of the {attribute} attribute is neither yes nor no.",
            element,
            "XTSE0020"
        );
        return false;
    }

    /// <summary>Reads the <c>xsl:param</c> children at the start of a declaration without compiling them.</summary>
    /// <param name="element">The <c>xsl:template</c> element.</param>
    /// <param name="namespaces">The namespaces of the schema.</param>
    /// <returns>The parameters in order.</returns>
    internal static List<XsltTemplateParameterInfo> ReadParameters(
        XPathNode element,
        IReadOnlyList<SchematronNamespace> namespaces
    )
    {
        var parameters = new List<XsltTemplateParameterInfo>();
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element && XsltElementReader.IsXslt(child, "param"))
            {
                var param = new XPathNode(child);
                _ = TryReadFlag(param, "required", out var required);
                _ = TryReadFlag(param, "tunnel", out var tunnel);
                parameters.Add(
                    new XsltTemplateParameterInfo(
                        XsltSequenceConstructor.VariableKeyOf(param, namespaces),
                        XsltElementReader.NameOrEmpty(param),
                        required,
                        tunnel,
                        ValueKindOf(param)
                    )
                );
            }
            else if (
                (child.Kind == XmlNodeKind.Element && !XsltElementReader.IsXslt(child, "context-item"))
                || (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            )
            {
                break;
            }
        }

        return parameters;
    }

    // The type text decides how an extension instruction reads the attribute (XSLT 4.0, "Invoking Named Templates using Extension
    // Instructions"): an atomic type is a lexical QName without an occurrence indicator. Limitation: a union type written in
    // parentheses is read as an expression.
    private static XsltParameterValueKind ValueKindOf(XPathNode param)
    {
        if (!XsltElementReader.TryGetAttribute(param, "as", out var text))
        {
            return XsltParameterValueKind.Expression;
        }

        text = text.Trim();
        if (
            text.Length == 0
            || !XsltElementReader.TryParseQName(text, out var prefix, out var local)
            || !XsltElementReader.TryResolvePrefix(param, prefix ?? string.Empty, out var uri)
            || !string.Equals(uri, "http://www.w3.org/2001/XMLSchema", StringComparison.Ordinal)
        )
        {
            return XsltParameterValueKind.Expression;
        }

        return string.Equals(local, "boolean", StringComparison.Ordinal)
            ? XsltParameterValueKind.Boolean
            : XsltParameterValueKind.Atomic;
    }
}
