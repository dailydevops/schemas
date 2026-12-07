namespace NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Functions;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Xslt.Registry;

/// <summary>
/// The EXSLT Functions module (<c>http://exslt.org/functions</c>) of the <c>exslt</c> binding (#68): <c>func:function</c> is an alias of
/// <c>xsl:function</c>, and <c>func:result</c> inside it is an alias of <c>xsl:sequence</c>, so the stylesheet function compiler
/// handles both. The alias is applied to the declarations of the schema before they are linked.
/// </summary>
/// <remarks>
/// Limitations: <c>func:result</c> takes its value from the <see langword="select"/> attribute only (a result tree fragment in the content has no
/// counterpart in the XPath 2.0 data model). <c>func:script</c> needs host code and is not supported; like every other element of the
/// namespace it is ignored. A <c>func:result</c> outside a <c>func:function</c> is ignored. The <c>exslt</c> binding is the only
/// binding that applies the alias.
/// </remarks>
internal static class ExsltFunctions
{
    /// <summary>The namespace of the module.</summary>
    internal const string Namespace = "http://exslt.org/functions";

    /// <summary>Determines whether a top-level element is a <c>func:function</c>.</summary>
    /// <param name="element">The element.</param>
    /// <returns><see langword="true"/> for that element.</returns>
    internal static bool IsFunction(SchematronForeignElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        return string.Equals(element.NamespaceUri, Namespace, StringComparison.Ordinal)
            && string.Equals(element.LocalName, "function", StringComparison.Ordinal);
    }

    /// <summary>Rewrites a <c>func:function</c> into the <c>xsl:function</c> it is an alias of.</summary>
    /// <param name="element">The <c>func:function</c> element.</param>
    /// <returns>The <c>xsl:function</c> element; the result elements inside it are <c>xsl:sequence</c>.</returns>
    internal static SchematronForeignElement ToXslt(SchematronForeignElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        return Rewrite(element, "function");
    }

    private static SchematronForeignElement Rewrite(SchematronForeignElement element, string local)
    {
        var children = new List<SchematronNode>(element.Children.Count);
        foreach (var child in element.Children)
        {
            children.Add(
                child is SchematronForeignElement inner
                    ? Rewrite(
                        inner,
                        string.Equals(inner.NamespaceUri, Namespace, StringComparison.Ordinal)
                        && string.Equals(inner.LocalName, "result", StringComparison.Ordinal)
                            ? "sequence"
                            : inner.LocalName
                    )
                    : child
            );
        }

        var alias = string.Equals(element.NamespaceUri, Namespace, StringComparison.Ordinal);
        var declarations = new List<KeyValuePair<string, string>>(element.NamespaceDeclarations.Count);
        foreach (var declaration in element.NamespaceDeclarations)
        {
            // The prefix of an alias is bound to the XSLT namespace now.
            if (
                !alias
                || !string.Equals(declaration.Key, element.Prefix, StringComparison.Ordinal)
                || !string.Equals(declaration.Value, Namespace, StringComparison.Ordinal)
            )
            {
                declarations.Add(declaration);
            }
        }

        return new SchematronForeignElement(
            element.Location,
            alias ? XsltInstructionRegistry.Namespace : element.NamespaceUri,
            alias ? local : element.LocalName,
            element.Attributes,
            children,
            declarations,
            element.Prefix,
            element.AttributePrefixes
        );
    }
}
