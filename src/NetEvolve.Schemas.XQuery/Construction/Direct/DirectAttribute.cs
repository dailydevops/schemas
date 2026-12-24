namespace NetEvolve.Schemas.XQuery.Construction.Direct;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>An attribute of a direct element constructor: a name and the parts of its value.</summary>
internal sealed class DirectAttribute
{
    /// <summary>Initializes a new instance of the <see cref="DirectAttribute"/> class.</summary>
    /// <param name="name">The name as written.</param>
    /// <param name="parts">The parts of the value.</param>
    public DirectAttribute(QualifiedName name, IReadOnlyList<DirectPart> parts)
    {
        Name = name;
        Parts = parts;
    }

    /// <summary>Gets the name as written.</summary>
    public QualifiedName Name { get; }

    /// <summary>Gets the parts of the value.</summary>
    public IReadOnlyList<DirectPart> Parts { get; }

    /// <summary>Gets a value indicating a namespace declaration attribute: <c>xmlns</c> or <c>xmlns:prefix</c>.</summary>
    public bool IsNamespaceDeclaration =>
        Name.Prefix is null
            ? string.Equals(Name.LocalName, "xmlns", System.StringComparison.Ordinal)
            : string.Equals(Name.Prefix, "xmlns", System.StringComparison.Ordinal);
}
