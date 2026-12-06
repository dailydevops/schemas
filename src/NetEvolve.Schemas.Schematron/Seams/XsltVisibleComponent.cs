namespace NetEvolve.Schemas.Schematron.Seams;

using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// A component of a used package that a module can reach: a function (with its arity) or a named template, and the owner that
/// declared it. A module sees its own components and, besides, the components of this kind (DEF-13, SCH-58).
/// </summary>
internal readonly struct XsltVisibleComponent
{
    internal XsltVisibleComponent(bool isFunction, XPathQName name, int arity, string owner)
    {
        IsFunction = isFunction;
        Name = name;
        Arity = arity;
        Owner = owner;
    }

    internal bool IsFunction { get; }

    internal XPathQName Name { get; }

    internal int Arity { get; }

    internal string Owner { get; }
}
