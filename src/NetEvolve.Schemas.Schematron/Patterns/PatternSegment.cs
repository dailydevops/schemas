namespace NetEvolve.Schemas.Schematron.Patterns;

/// <summary>A piece of the pattern text with its offset in the whole text.</summary>
internal readonly struct PatternSegment(string text, int offset)
{
    /// <summary>Gets the text, without the delimiters of the piece.</summary>
    internal string Text { get; } = text;

    /// <summary>Gets the zero-based offset of the first character in the whole pattern text.</summary>
    internal int Offset { get; } = offset;
}
