namespace NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>The first argument of a <c>jnode(...)</c> item type (XPath 4.0, production JNodeType).</summary>
internal enum JNodeKeySelector
{
    /// <summary>No argument: <c>jnode()</c>.</summary>
    None = 0,

    /// <summary><c>*</c>: any key, or none.</summary>
    Any = 1,

    /// <summary><c>()</c> (JRootSelector): the node has no key, that is, it is a root.</summary>
    Root = 2,

    /// <summary>A constant, or an NCName that stands for the string of the same characters: the key equals it under <c>fn:atomic-equal</c>.</summary>
    Constant = 3,
}
