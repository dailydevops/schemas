namespace NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>The kind of node that a computed node constructor creates (production ComputedConstructor, XPath 4.0).</summary>
internal enum ComputedNodeKind
{
    /// <summary><c>document { E }</c>.</summary>
    Document,

    /// <summary><c>element N { E }</c>.</summary>
    Element,

    /// <summary><c>attribute N { E }</c>.</summary>
    Attribute,

    /// <summary><c>namespace N { E }</c>.</summary>
    Namespace,

    /// <summary><c>text { E }</c>.</summary>
    Text,

    /// <summary><c>comment { E }</c>.</summary>
    Comment,

    /// <summary><c>processing-instruction N { E }</c>.</summary>
    ProcessingInstruction,
}
