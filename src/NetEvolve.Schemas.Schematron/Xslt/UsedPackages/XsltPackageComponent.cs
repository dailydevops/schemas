namespace NetEvolve.Schemas.Schematron.Xslt.UsedPackages;

using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// A function or a named template that a package can reach, declared by it or accepted from a package it uses: what the package
/// exports of it, and the visibility an <c>xsl:expose</c> may give it at most.
/// </summary>
internal sealed class XsltPackageComponent
{
    internal XsltPackageComponent(
        bool isFunction,
        XPathQName name,
        int arity,
        string owner,
        XsltVisibility exported,
        XsltVisibility ceiling
    )
    {
        IsFunction = isFunction;
        Name = name;
        Arity = arity;
        Owner = owner;
        Exported = exported;
        Ceiling = ceiling;
    }

    internal bool IsFunction { get; }

    internal XPathQName Name { get; }

    internal int Arity { get; }

    /// <summary>Gets the owner that declared the component, which the tables and the bindings use to find it.</summary>
    internal string Owner { get; }

    /// <summary>Gets or sets what the package exports: <see cref="XsltVisibility.Private"/> means that a using package does not see it.</summary>
    internal XsltVisibility Exported { get; set; }

    /// <summary>Gets the highest visibility that <c>xsl:expose</c> may give: an accepted component keeps the visibility it was accepted with.</summary>
    internal XsltVisibility Ceiling { get; }

    internal string Key => KeyOf(IsFunction, Name, Arity);

    internal static string KeyOf(bool isFunction, XPathQName name, int arity) =>
        $"{(isFunction ? 'f' : 't')}|{name.NamespaceName}|{name.LocalName}|{(isFunction ? arity : 0)}";
}
