namespace NetEvolve.Schemas.Schematron.Seams;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The named templates of the stylesheet, by expanded name, as far as a call needs them to compile: it is read from the declarations
/// before any body is compiled, so <c>xsl:call-template</c> may precede the template it names (XSLT 2.0 section 10.1).
/// </summary>
internal interface IXsltTemplateSignatures
{
    /// <summary>Finds the template that wins the import precedence for a name.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="parameters">The parameters of the template when the result is <see langword="true"/>.</param>
    /// <param name="owner">The owner that declared the template when the result is <see langword="true"/>: empty for the principal module, the system identifier of the package otherwise (DEF-13).</param>
    /// <returns><see langword="true"/> when a named template with that name is declared.</returns>
    bool TryGet(in XPathQName name, out IReadOnlyList<XsltTemplateParameterInfo> parameters, out string owner);

    /// <summary>Finds the overridden original of a template that an <c>xsl:override</c> replaces (#2344).</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="parameters">The parameters of the original when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the original is known.</returns>
    bool TryGetOriginal(in XPathQName name, out IReadOnlyList<XsltTemplateParameterInfo> parameters);
}
