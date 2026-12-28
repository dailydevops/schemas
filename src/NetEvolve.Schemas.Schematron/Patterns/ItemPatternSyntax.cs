namespace NetEvolve.Schemas.Schematron.Patterns;

using System.Collections.Generic;

/// <summary>The syntax of one item pattern with its predicates.</summary>
internal sealed class ItemPatternSyntax
{
    internal ItemPatternKind Kind { get; set; }

    /// <summary>Gets the offset of the first character of the pattern.</summary>
    internal int Offset { get; set; }

    /// <summary>Gets the offset after the pattern and its predicates.</summary>
    internal int End { get; set; }

    internal List<PatternSegment> Predicates { get; } = [];

    /// <summary>Gets the type names of an atomic pattern.</summary>
    internal List<PatternSegment> Types { get; } = [];

    /// <summary>Gets the entries of a map pattern.</summary>
    internal List<MapEntrySyntax> Entries { get; } = [];

    /// <summary>Gets or sets the constant selector of a jnode pattern; <see langword="null"/> for the selector <c>*</c>.</summary>
    internal PatternSegment? Selector { get; set; }

    /// <summary>Gets or sets a value indicating whether a map pattern ends with the wildcard <c>*</c>, or a jnode pattern has the selector <c>*</c>.</summary>
    internal bool Wildcard { get; set; }

    /// <summary>Gets or sets the member pattern of an array pattern, or the value pattern of a jnode pattern.</summary>
    internal SequencePatternSyntax? Member { get; set; }

    /// <summary>Gets or sets the name of a record pattern.</summary>
    internal string? Name { get; set; }
}
