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
        IsXmlId =
            string.Equals(name.LocalName, "id", System.StringComparison.Ordinal)
            && string.Equals(
                name.NamespaceUri,
                "http://www.w3.org/XML/1998/namespace",
                System.StringComparison.Ordinal
            );
    }

    /// <summary>Gets a value indicating the attribute <c>xml:id</c>, whose value is normalized like an ID (3.7.1.1).</summary>
    public bool IsXmlId { get; }

    /// <summary>Gets the resolved name.</summary>
    public DirectName Name { get; }

    /// <summary>Gets the parts of the value.</summary>
    public IReadOnlyList<DirectContentPart> Parts { get; }
}
