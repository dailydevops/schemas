namespace NetEvolve.Schemas.Schematron.Patterns;

/// <summary>A <c>SequencePattern</c> of a map entry or an array: <c>empty-sequence()</c>, or a pattern with an occurrence indicator.</summary>
internal sealed class SequencePatternSyntax
{
    /// <summary>Gets or sets a value indicating whether the pattern is <c>empty-sequence()</c>.</summary>
    internal bool IsEmpty { get; set; }

    /// <summary>
    /// Gets the text of the pattern. For a node pattern the occurrence indicator may still be part of it, because <c>*</c> and <c>a*</c>
    /// are ambiguous before the pattern is parsed; for an item pattern it is already split off.
    /// </summary>
    internal PatternSegment Pattern { get; set; }

    /// <summary>Gets the occurrence indicator <c>?</c>, <c>*</c>, or <c>+</c> of an item pattern; zero for none.</summary>
    internal char Occurrence { get; set; }

    /// <summary>Gets a value indicating whether the occurrence indicator is already split off, which holds for an item pattern.</summary>
    internal bool IsSplit { get; set; }
}
