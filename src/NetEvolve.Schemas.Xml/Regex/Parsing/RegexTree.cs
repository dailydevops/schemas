namespace NetEvolve.Schemas.Xml.Regex.Parsing;

using System;
using NetEvolve.Schemas.Xml.Regex.Contracts;
using NetEvolve.Schemas.Xml.Regex.Matching;
using NetEvolve.Schemas.Xml.Regex.XPathDialect;

/// <summary>The syntax tree of a parsed pattern: the nodes, the index of the root, and the sets the <see cref="RegexNodeKind.Set"/> nodes refer to.</summary>
public sealed class RegexTree
{
    private readonly RegexNode[] _nodes;
    private readonly int _nodeCount;
    private readonly RegexCharacterSet[] _sets;

    internal RegexTree(
        RegexNode[] nodes,
        int nodeCount,
        int root,
        RegexCharacterSet[] sets,
        RegexDialect dialect,
        RegexOptions flags,
        string?[]? groupNames = null
    )
    {
        _nodes = nodes;
        _nodeCount = nodeCount;
        Root = root;
        _sets = sets;
        Dialect = dialect;
        Options = flags;
        GroupNames = groupNames;
    }

    /// <summary>Gets the dialect the pattern was parsed in.</summary>
    public RegexDialect Dialect { get; }

    /// <summary>Gets the flags the pattern was parsed with; the matcher needs them to compile the tree.</summary>
    public RegexOptions Options { get; }

    // The names of the named capturing groups of the XPath 4.0 syntax (#3503), indexed by group number with entry 0 unused and null for an
    // unnamed group; null when no group has a name. Not public API.
    internal string?[]? GroupNames { get; }

    /// <summary>Gets the index of the root node.</summary>
    public int Root { get; }

    /// <summary>Gets the nodes; children and siblings are indexes into this span.</summary>
    public ReadOnlySpan<RegexNode> Nodes => new(_nodes, 0, _nodeCount);

    // The backing array, longer than the node count when the tree has spare capacity; the compiler reads it without a copy.
    internal RegexNode[] NodeArray => _nodes;

    /// <summary>Gets the number of sets.</summary>
    public int SetCount => _sets.Length;

    /// <summary>Returns a set.</summary>
    /// <param name="index">The <see cref="RegexNode.Value"/> of a set node.</param>
    /// <returns>The set.</returns>
    public RegexCharacterSet GetSet(int index)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(index, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, _sets.Length - 1);
        return _sets[index];
    }
}
