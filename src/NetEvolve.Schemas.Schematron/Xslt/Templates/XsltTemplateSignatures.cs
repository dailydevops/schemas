namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.UsedPackages;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The signatures of the named templates of the linked modules, read before any body compiles. A name declared more than once keeps
/// the signature of the highest import precedence; two at one precedence are the error <c>XTSE0660</c> of the table, which the compile
/// of the declarations reports.
/// </summary>
internal sealed class XsltTemplateSignatures : IXsltTemplateSignatures
{
    /// <summary>The signatures of a stylesheet that declares no named template.</summary>
    internal static readonly XsltTemplateSignatures Empty = new([], []);

    private readonly Dictionary<
        XPathQName,
        (IReadOnlyList<XsltTemplateParameterInfo> Parameters, string Owner)
    > _byName;

    private readonly Dictionary<XPathQName, IReadOnlyList<XsltTemplateParameterInfo>> _originals;

    private XsltTemplateSignatures(
        Dictionary<XPathQName, (IReadOnlyList<XsltTemplateParameterInfo> Parameters, string Owner)> byName,
        Dictionary<XPathQName, IReadOnlyList<XsltTemplateParameterInfo>> originals
    )
    {
        _byName = byName;
        _originals = originals;
    }

    /// <summary>Reads the signatures of the named templates that a module of an owner can call.</summary>
    /// <param name="modules">The linked modules.</param>
    /// <param name="namespaces">The namespaces of the schema.</param>
    /// <param name="viewer">
    /// The owner whose view this is (DEF-13): the empty string for the principal module and its includes and imports, the system
    /// identifier of the package for a package. The view holds the templates the owner declares and those it accepted from packages.
    /// </param>
    /// <returns>The signatures.</returns>
    internal static XsltTemplateSignatures Create(
        XsltModuleSet modules,
        IReadOnlyList<SchematronNamespace> namespaces,
        string viewer = XsltPackageViews.Principal
    )
    {
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(namespaces);
        ArgumentNullException.ThrowIfNull(viewer);

        var declared =
            new Dictionary<
                (string Owner, XPathQName Name),
                (IReadOnlyList<XsltTemplateParameterInfo> Parameters, int Precedence)
            >();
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

            var key = (declaration.Owner, name);
            if (!declared.TryGetValue(key, out var known) || declaration.Precedence > known.Precedence)
            {
                declared[key] = (XsltTemplateNames.ReadParameters(element, namespaces), declaration.Precedence);
            }
        }

        var byName = new Dictionary<XPathQName, (IReadOnlyList<XsltTemplateParameterInfo> Parameters, string Owner)>();
        foreach (var pair in declared)
        {
            if (string.Equals(pair.Key.Owner, viewer, StringComparison.Ordinal) && !XsltPackageViews.IsOriginal(viewer))
            {
                byName[pair.Key.Name] = (pair.Value.Parameters, viewer);
            }
        }

        var originals = new Dictionary<XPathQName, IReadOnlyList<XsltTemplateParameterInfo>>();
        var originalOwner = XsltPackageViews.OriginalOf(viewer);
        foreach (var pair in declared)
        {
            if (string.Equals(pair.Key.Owner, originalOwner, StringComparison.Ordinal))
            {
                originals[pair.Key.Name] = pair.Value.Parameters;
            }
        }

        if (modules.Packages is { } packages)
        {
            foreach (var component in packages.ViewOf(viewer))
            {
                if (
                    component.Kind == XsltComponentKind.Template
                    && !byName.ContainsKey(component.Name)
                    && declared.TryGetValue((component.Owner, component.Name), out var accepted)
                )
                {
                    byName[component.Name] = (accepted.Parameters, component.Owner);
                }
            }
        }

        return byName.Count == 0 ? Empty : new XsltTemplateSignatures(byName, originals);
    }

    /// <inheritdoc />
    public bool TryGetOriginal(in XPathQName name, out IReadOnlyList<XsltTemplateParameterInfo> parameters)
    {
        if (_originals.TryGetValue(name, out var found))
        {
            parameters = found;
            return true;
        }

        parameters = [];
        return false;
    }

    /// <inheritdoc />
    public bool TryGet(in XPathQName name, out IReadOnlyList<XsltTemplateParameterInfo> parameters, out string owner)
    {
        if (_byName.TryGetValue(name, out var found))
        {
            parameters = found.Parameters;
            owner = found.Owner;
            return true;
        }

        parameters = [];
        owner = string.Empty;
        return false;
    }
}
