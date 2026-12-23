namespace NetEvolve.Schemas.Testing.Complexity;

using System;

/// <summary>The one wall-clock limit of the tests that guard against a degraded algorithm.</summary>
/// <remarks>A loaded CI runner can be more than ten times slower than a developer machine, so the limit is far above the
/// runtime of the correct algorithm (a few seconds at most). The input of a test, not the limit, makes the degraded
/// algorithm exceed it: size the input so that the degraded runtime is at least twice the limit.</remarks>
public static class ComplexityBound
{
    /// <summary>Gets the limit.</summary>
    public static TimeSpan Limit { get; } = TimeSpan.FromSeconds(30);
}
