namespace NetEvolve.Schemas.Schematron.Xslt;

using System;
using NetEvolve.Schemas.Schematron.Xslt.Functions;

/// <summary>
/// The nested evaluation depth of one run (design #150 EP-16). The callers of stylesheet functions and of templates charge the
/// same counter, so a run that nests both is bounded by one limit and not by the sum of two. Not thread-safe: one counter per run.
/// </summary>
internal sealed class XsltCallDepth
{
    /// <summary>Initializes a new instance of the <see cref="XsltCallDepth"/> class.</summary>
    /// <param name="maxDepth">The limit of nested evaluations, 1 to <see cref="XsltFunctionCaller.MaxDepthCeiling"/>.</param>
    internal XsltCallDepth(int maxDepth = XsltFunctionCaller.DefaultMaxDepth)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDepth, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxDepth, XsltFunctionCaller.MaxDepthCeiling);

        Max = maxDepth;
    }

    /// <summary>Gets the limit of nested evaluations.</summary>
    internal int Max { get; }

    /// <summary>Gets the number of evaluations that are active now.</summary>
    internal int Current { get; private set; }

    /// <summary>Gets a value indicating whether another nested evaluation would exceed the limit.</summary>
    internal bool IsExhausted => Current >= Max;

    /// <summary>Charges one nested evaluation.</summary>
    internal void Enter() => Current++;

    /// <summary>Releases one nested evaluation.</summary>
    internal void Exit() => Current--;
}
