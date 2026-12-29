namespace NetEvolve.Schemas.XQuery.Construction.Direct;

using System.Collections.Generic;

/// <summary>A lowered attribute of a direct element constructor.</summary>
internal sealed class DirectAttributeNode
{
    /// <summary>Initializes a new instance of the <see cref="DirectAttributeNode"/> class.</summary>
    /// <param name="name">The resolved name.</param>
    /// <param name="parts">The parts of the value.</param>
    public DirectAttributeNode(DirectName name, IReadOnlyList<DirectContentPart> parts)
    {
        Name = name;
        Parts = parts;
    }

    /// <summary>Gets the resolved name.</summary>
    public DirectName Name { get; }

    /// <summary>Gets the parts of the value.</summary>
    public IReadOnlyList<DirectContentPart> Parts { get; }
}
