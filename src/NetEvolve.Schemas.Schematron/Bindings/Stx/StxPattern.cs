namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

using System.Collections.Generic;

/// <summary>An STX pattern, the union of one or more path patterns. Immutable.</summary>
internal sealed class StxPattern
{
    internal StxPattern(IReadOnlyList<StxPathPattern> alternatives) => Alternatives = alternatives;

    /// <summary>Gets the path patterns separated by <c>|</c>.</summary>
    internal IReadOnlyList<StxPathPattern> Alternatives { get; }
}
