namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The signatures of the named templates of the linked modules, read before any body compiles. A name declared more than once keeps
/// the signature of the highest import precedence; two at one precedence are the error <c>XTSE0660</c> of the table, which the compile
/// of the declarations reports.
/// </summary>
internal sealed class XsltTemplateSignatures : IXsltTemplateSignatures
{
    /// <summary>The signatures of a stylesheet that declares no named template.</summary>
    internal static readonly XsltTemplateSignatures Empty = new([]);

    private readonly Dictionary<XPathQName, IReadOnlyList<XsltTemplateParameterInfo>> _byName;

    private XsltTemplateSignatures(Dictionary<XPathQName, IReadOnlyList<XsltTemplateParameterInfo>> byName) =>
        _byName = byName;

    /// <summary>Reads the signatures of the named templates among the declarations.</summary>
    /// <param name="modules">The linked modules.</param>
    /// <param name="namespaces">The namespaces of the schema.</param>
    /// <returns>The signatures.</returns>
    internal static XsltTemplateSignatures Create(XsltModuleSet modules, IReadOnlyList<SchematronNamespace> namespaces)
    {
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(namespaces);

        var byName = new Dictionary<XPathQName, IReadOnlyList<XsltTemplateParameterInfo>>();
        var precedence = new Dictionary<XPathQName, int>();
        foreach (var declaration in modules.Declarations)
        {
            var element = declaration.Element;
            if (
                !XsltElementReader.IsXslt(element.Node, "template")
                || !XsltElementReader.TryGetAttribute(element, "name", out var written)
                || !XsltTemplateNames.TryExpand(element, written, namespaces, out var name, out _, out _)
            )
            {
                continue;
            }

            if (!precedence.TryGetValue(name, out var known) || declaration.Precedence > known)
            {
                precedence[name] = declaration.Precedence;
                byName[name] = XsltTemplateNames.ReadParameters(element, namespaces);
            }
        }

        return byName.Count == 0 ? Empty : new XsltTemplateSignatures(byName);
    }

    /// <inheritdoc />
    public bool TryGet(in XPathQName name, out IReadOnlyList<XsltTemplateParameterInfo> parameters) =>
        _byName.TryGetValue(name, out parameters!);
}
