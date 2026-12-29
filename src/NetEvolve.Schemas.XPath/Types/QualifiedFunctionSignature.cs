namespace NetEvolve.Schemas.XPath.Types;

using System.Collections.Generic;

/// <summary>
/// A signature with the XPath 4.0 invariance information. It is a subclass, so that every other signature, one of which each partial
/// function application allocates, does not pay for the fields.
/// </summary>
internal sealed class QualifiedFunctionSignature : FunctionSignature
{
    private readonly bool[]? _approximate;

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

    /// <inheritdoc />
    public override bool InvariantParameters { get; }

    /// <inheritdoc />
    private protected override bool IsApproximate(int index) => _approximate is not null && _approximate[index];
}
