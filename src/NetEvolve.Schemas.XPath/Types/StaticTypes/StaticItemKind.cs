namespace NetEvolve.Schemas.XPath.Types.StaticTypes;

/// <summary>The kind of a <see cref="StaticItemType"/>.</summary>
internal enum StaticItemKind
{
    /// <summary><c>item()</c>.</summary>
    Item = 0,

    /// <summary>An atomic type.</summary>
    Atomic,

    /// <summary><c>node()</c>.</summary>
    AnyNode,

    /// <summary><c>element(name, type)</c>.</summary>
    Element,

    /// <summary><c>attribute(name, type)</c>.</summary>
    Attribute,

    /// <summary><c>text()</c>.</summary>
    Text,

    /// <summary><c>comment()</c>.</summary>
    Comment,

    /// <summary><c>namespace-node()</c>.</summary>
    NamespaceNode,

    /// <summary><c>processing-instruction(target)</c>.</summary>
    ProcessingInstruction,

    /// <summary><c>document-node(element-test)</c>.</summary>
    Document,

    /// <summary><c>function(*)</c> or a typed function test.</summary>
    Function,

    /// <summary><c>map(*)</c> or a typed map test.</summary>
    Map,

    /// <summary><c>array(*)</c> or a typed array test.</summary>
    Array,
}
