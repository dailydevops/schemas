namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

using System.Collections.Generic;

/// <summary>An STX pattern, the union of one or more path patterns. Immutable.</summary>
internal sealed class StxPattern
{
    internal StxPattern(
        IReadOnlyList<StxPathPattern> alternatives,
        IReadOnlyDictionary<string, string>? namespaces = null
    )
    {
        Alternatives = alternatives;
        Namespaces = namespaces;
    }

    /// <summary>Gets the namespace name per prefix used in the name tests, or <see langword="null"/> to compare prefixes lexically. A prefix missing here is compared lexically.</summary>
    internal IReadOnlyDictionary<string, string>? Namespaces { get; }

    /// <summary>Gets the path patterns separated by <c>|</c>.</summary>
    internal IReadOnlyList<StxPathPattern> Alternatives { get; }
}
