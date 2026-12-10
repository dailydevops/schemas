namespace NetEvolve.Schemas.Schematron.Seams;

using NetEvolve.Schemas.Schematron.Xslt.UsedPackages;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// A component of a used package that a module can reach: a function (with its arity), a named template, or a global variable, and the
/// owner that declared it. A module sees its own components and, besides, the components of this kind (DEF-13, SCH-58).
/// </summary>
internal readonly struct XsltVisibleComponent
{
    internal XsltVisibleComponent(XsltComponentKind kind, XPathQName name, int arity, string owner)
    {
        Kind = kind;
        Name = name;
        Arity = arity;
        Owner = owner;
    }

    internal XsltComponentKind Kind { get; }

    internal bool IsFunction => Kind == XsltComponentKind.Function;

    internal XPathQName Name { get; }

    internal int Arity { get; }

    internal string Owner { get; }
}
