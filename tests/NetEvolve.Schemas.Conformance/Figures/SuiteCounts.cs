namespace NetEvolve.Schemas.Conformance.Figures;

using System.Runtime.InteropServices;

/// <summary>The counts of one suite label.</summary>
/// <param name="Passed">The passed cases.</param>
/// <param name="Failed">The failed cases, known failures included.</param>
/// <param name="Skipped">The skipped cases.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct SuiteCounts(int Passed, int Failed, int Skipped)
{
    /// <summary>Gets the decided cases, which excludes skipped cases.</summary>
    public int Applicable => Passed + Failed;
}
