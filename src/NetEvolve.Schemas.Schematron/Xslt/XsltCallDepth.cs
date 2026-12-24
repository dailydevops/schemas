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

    /// <summary>The most frames that <c>err:stack-trace</c> lists.</summary>
    internal const int MaxTraceFrames = 16;

    /// <summary>Gets the number of recorded entries so far; a caller compares it before and after a call to see whether the call was entered.</summary>
    internal long Entries { get; private set; }

    private DocumentLocation[] _locations = new DocumentLocation[8];
    private DocumentLocation[]? _pending;

    /// <summary>Charges one nested evaluation and records where the component that it runs is declared.</summary>
    /// <param name="location">The location of the function or template.</param>
    internal void Enter(DocumentLocation location = default)
    {
        Entries++;
        if (Current >= _locations.Length)
        {
            Array.Resize(ref _locations, _locations.Length * 2);
        }

        _locations[Current] = location;
        Current++;
    }

    /// <summary>Releases one nested evaluation.</summary>
    internal void Exit() => Current--;

    /// <summary>
    /// Keeps the stack of the call that just failed, before it is released, unless an earlier call of the same error kept it already:
    /// the innermost call reports first, so the kept stack is the one at the failing point. Call it after <see cref="Exit"/>; the
    /// entries are still in place then.
    /// </summary>
    internal void NoteFailure()
    {
        if (_pending is not null)
        {
            return;
        }

        var length = Current + 1;
        var kept = new DocumentLocation[length];
        Array.Copy(_locations, kept, length);
        _pending = kept;
    }

    /// <summary>Forgets a kept stack; a new <c>xsl:try</c> starts with none.</summary>
    internal void ClearFailure() => _pending = null;

    /// <summary>Takes the stack of the error that a catch handles, innermost first and at most <see cref="MaxTraceFrames"/> frames.</summary>
    /// <returns>The frames: the kept stack of the failing point, or the stack that is active now.</returns>
    internal DocumentLocation[] TakeTrace()
    {
        var source = _pending ?? _locations;
        var length = _pending?.Length ?? Current;
        _pending = null;
        var count = Math.Min(length, MaxTraceFrames);
        var frames = new DocumentLocation[count];
        for (var i = 0; i < count; i++)
        {
            frames[i] = source[length - 1 - i];
        }

        return frames;
    }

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
