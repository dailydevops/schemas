namespace NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>The kind of a JNode, which its value determines (Data Model 4.0, "JNodes").</summary>
public enum XPathJNodeKind
{
    /// <summary>A leaf JNode: the value is the empty sequence, or one item that is neither a map nor an array. It has no children.</summary>
    Leaf = 0,

    /// <summary>An array JNode: the value is one array; each member is a child, keyed by its one-based position.</summary>
    Array = 1,

    /// <summary>A map JNode: the value is one map; each entry is a child, keyed by the key of the entry.</summary>
    Map = 2,

    /// <summary>A sequence JNode: the value has two or more items; each item is a child, keyed by its one-based position.</summary>
    Sequence = 3,
}
