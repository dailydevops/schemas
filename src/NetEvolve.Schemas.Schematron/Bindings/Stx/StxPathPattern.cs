namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

using System.Collections.Generic;

/// <summary>A path pattern. <c>/</c> alone is absolute without steps, and a leading <c>//</c> is absolute with a first step after a descendant separator.</summary>
internal sealed class StxPathPattern
{
    internal StxPathPattern(bool isAbsolute, IReadOnlyList<StxPatternStep> steps)
    {
        IsAbsolute = isAbsolute;
        Steps = steps;
    }

    /// <summary>Gets a value indicating whether the pattern starts with <c>/</c> or <c>//</c>.</summary>
    internal bool IsAbsolute { get; }

    /// <summary>Gets the steps, in document order.</summary>
    internal IReadOnlyList<StxPatternStep> Steps { get; }
}
