namespace NetEvolve.Schemas.XPath.Types;

using System;
using System.Collections.Generic;

/// <summary>
/// A signature with the XPath 4.0 invariance information. It is a subclass, so that every other signature, one of which each partial
/// function application allocates, does not pay for the fields.
/// </summary>
internal sealed class QualifiedFunctionSignature : FunctionSignature
{
    private readonly bool[]? _approximate;

    // The positions of a partial application in the signature that the flags belong to; null when the flags are this signature's own.
    private readonly IReadOnlyList<int>? _kept;

    /// <summary>Initializes a new instance of the <see cref="QualifiedFunctionSignature"/> class.</summary>
    /// <param name="parameters">The parameter types.</param>
    /// <param name="result">The result type.</param>
    /// <param name="resultMatcher">The matcher of the result type of a function test.</param>
    /// <param name="invariantParameters">Whether a function test requires the same parameter types (XPath 4.0).</param>
    /// <param name="approximateParameters">The positions whose type only approximates the declared one.</param>
    public QualifiedFunctionSignature(
        IReadOnlyList<SequenceTypeInfo> parameters,
        SequenceTypeInfo result,
        SequenceTypeMatcher? resultMatcher = null,
        bool invariantParameters = false,
        IReadOnlyCollection<int>? approximateParameters = null
    )
        : base(parameters, result, resultMatcher)
    {
        InvariantParameters = invariantParameters;
        if (approximateParameters is { Count: > 0 })
        {
            _approximate = new bool[parameters.Count];
            foreach (var position in approximateParameters)
            {
                _approximate[position] = true;
            }
        }
    }

    private QualifiedFunctionSignature(
        IReadOnlyList<SequenceTypeInfo> parameters,
        SequenceTypeInfo result,
        bool[] approximate,
        IReadOnlyList<int> kept
    )
        : base(parameters, result)
    {
        _approximate = approximate;
        _kept = kept;
    }

    /// <inheritdoc />
    public override bool InvariantParameters { get; }

    /// <inheritdoc />
    /// <remarks>A parameter whose type only approximates the declared one stays approximate in the partial application, so XPath 4.0 invariance does not apply to it either. The partial application shares the flags of this signature, so it allocates no array for them.</remarks>
    public override FunctionSignature Keep(IReadOnlyList<int> kept)
    {
        ArgumentNullException.ThrowIfNull(kept);

        if (_approximate is null)
        {
            return base.Keep(kept);
        }

        var parameters = new SequenceTypeInfo[kept.Count];
        for (var i = 0; i < parameters.Length; i++)
        {
            parameters[i] = Parameter(kept[i]);
        }

        return new QualifiedFunctionSignature(parameters, Result, _approximate, kept);
    }

    /// <inheritdoc />
    private protected override bool IsApproximate(int index) =>
        _approximate is not null && _approximate[_kept is null ? index : _kept[index]];
}
