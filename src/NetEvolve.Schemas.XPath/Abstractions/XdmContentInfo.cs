namespace NetEvolve.Schemas.XPath.Abstractions;

/// <summary>
/// The facts of the type of a node that the schema-determined layout of <c>fn:element-to-map</c> needs (Functions and Operators 4.0,
/// "Schema-based conversion"); the rules themselves are applied by the function.
/// </summary>
internal sealed class XdmContentInfo
{
    /// <summary>Gets the kind of content.</summary>
    internal XdmContentKind Kind { get; set; }

    /// <summary>Gets a value indicating whether the complex type has attribute uses or an attribute wildcard.</summary>
    internal bool HasAttributes { get; set; }

    /// <summary>Gets a value indicating whether the simple type, or the simple content type of a complex type, admits only zero-length values.</summary>
    internal bool ZeroLength { get; set; }

    /// <summary>Gets a value indicating whether the simple type, or the simple content type of a complex type, has the variety <c>list</c>.</summary>
    internal bool IsList { get; set; }

    /// <summary>Gets the atomic type that the simple type, or the simple content type of a complex type, selects.</summary>
    internal XdmContentType Type { get; set; }

    /// <summary>Gets a value indicating whether the content model of an element-only type has neither a wildcard nor open content.</summary>
    internal bool NoWildcards { get; set; }

    /// <summary>Gets the number of distinct element names in the content model of an element-only type.</summary>
    internal int ChildNames { get; set; }

    /// <summary>Gets a value indicating whether an element in the content model of an element-only type may occur more than once.</summary>
    internal bool ChildRepeats { get; set; }

    /// <summary>Gets the expanded name (<c>Q{uri}local</c>, or the local name alone) of the only element in the content model, or <see langword="null"/> when there are several or none.</summary>
    internal string? OnlyChild { get; set; }
}
