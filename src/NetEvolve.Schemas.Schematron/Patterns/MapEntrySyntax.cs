namespace NetEvolve.Schemas.Schematron.Patterns;

/// <summary>An entry of a map pattern: a constant key, and optionally a sequence pattern for the value.</summary>
internal sealed class MapEntrySyntax
{
    internal PatternSegment Key { get; set; }

    internal SequencePatternSyntax? Value { get; set; }
}
