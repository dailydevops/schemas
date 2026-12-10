namespace NetEvolve.Schemas.Schematron.Xslt;

using System;
using System.Runtime.CompilerServices;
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

    /// <summary>Gets or sets the package whose component runs now, empty for the stylesheet: a key, an attribute set, and a decimal format are private to their package (#2344).</summary>
    internal string Owner { get; set; } = string.Empty;

    /// <summary>Gets the number of evaluations that are active now.</summary>
    internal int Current { get; private set; }

    /// <summary>
    /// Gets a value indicating whether another nested evaluation would exceed the limit, or the execution stack has too little room left
    /// for it: the instructions between two calls need stack too, and their nesting is not charged to the counter.
    /// </summary>
    internal bool IsExhausted => Current >= Max || !HasStack();

    /// <summary>Charges one nested evaluation.</summary>
    internal void Enter() => Current++;

    /// <summary>Releases one nested evaluation.</summary>
    internal void Exit() => Current--;

    // RuntimeHelpers.TryEnsureSufficientExecutionStack is not part of netstandard2.0.
    private static bool HasStack()
    {
        try
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return true;
        }
        catch (InsufficientExecutionStackException)
        {
            return false;
        }
    }
}
