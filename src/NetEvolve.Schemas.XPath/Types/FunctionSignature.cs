namespace NetEvolve.Schemas.XPath.Types;

using System;
using System.Collections.Generic;

/// <summary>
/// The signature of a function item: the types of its parameters and of its result (XPath 3.0, 2.5.5.2). Immutable.
/// </summary>
/// <remarks>
/// The signature of a built-in function of the string, numeric, boolean, sequence, node, QName, and date/time families reports the
/// result type that its registration declares, after the signatures of the Functions and Operators 3.1, so a function test with a
/// covariant result type matches it. Limitation: a built-in function of another family, or one whose result the type system cannot
/// state (<c>fn:error</c> returns <c>none</c>), declares no result type and its signature gives the pessimistic default <c>item()*</c>;
/// a function test that names a narrower result type does not match such a function. Under XPath 4.0 the same holds for a parameter type of a built-in
/// function that the registration does not declare: it is approximated and stays contravariant, so a function test that names the exact type still matches.
/// </remarks>
internal sealed class FunctionSignature
{
    private readonly SequenceTypeInfo[] _parameters;
    private readonly bool[]? _approximate;

    /// <summary>Initializes a new instance of the <see cref="FunctionSignature"/> class.</summary>
    /// <param name="parameters">The parameter types.</param>
    /// <param name="result">The result type.</param>
    /// <exception cref="ArgumentNullException"><paramref name="parameters"/> or <paramref name="result"/> is <see langword="null"/>.</exception>
    /// <param name="resultMatcher">The matcher of the result type of a function test; it decides the values of a map or an array.</param>
    /// <param name="invariantParameters">
    /// <see langword="true"/> when this signature is a function test bound under XPath 4.0: a function item matches it only if its parameter
    /// types equal the parameter types of the test.
    /// </param>
    /// <param name="approximateParameters">
    /// The zero-based positions of the parameters whose type is only an approximation, as the registration of a built-in function declares
    /// no precise type for them; these keep the contravariant rule under XPath 4.0. <see langword="null"/> when every type is exact.
    /// </param>
    public FunctionSignature(
        IReadOnlyList<SequenceTypeInfo> parameters,
        SequenceTypeInfo result,
        SequenceTypeMatcher? resultMatcher = null,
        bool invariantParameters = false,
        IReadOnlyCollection<int>? approximateParameters = null
    )
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(result);

        _parameters = new SequenceTypeInfo[parameters.Count];
        for (var i = 0; i < _parameters.Length; i++)
        {
            ArgumentNullException.ThrowIfNull(parameters[i]);

            _parameters[i] = parameters[i];
        }

        Result = result;
        ResultMatcher = resultMatcher;
        InvariantParameters = invariantParameters;
        if (approximateParameters is { Count: > 0 })
        {
            _approximate = new bool[_parameters.Length];
            foreach (var position in approximateParameters)
            {
                _approximate[position] = true;
            }
        }
    }

    /// <summary>
    /// Gets a value that tells whether a function item matches this signature, as a function test, only when its parameter types are
    /// subtypes of the parameter types here and the other way round (XPath 4.0); otherwise the parameter types are contravariant.
    /// </summary>
    public bool InvariantParameters { get; }

    /// <summary>Gets the matcher of the result type of a function test; <see langword="null"/> for a signature that is not bound from a test.</summary>
    public SequenceTypeMatcher? ResultMatcher { get; }

    /// <summary>Gets the number of parameters.</summary>
    public int Arity => _parameters.Length;

    /// <summary>Gets the result type.</summary>
    public SequenceTypeInfo Result { get; }

    /// <summary>Gets the type of a parameter.</summary>
    /// <param name="index">The zero-based position.</param>
    /// <returns>The type.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is outside the parameters.</exception>
    public SequenceTypeInfo Parameter(int index)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(index, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _parameters.Length);

        return _parameters[index];
    }

    /// <summary>Creates the signature that keeps the parameters at the given positions.</summary>
    /// <param name="kept">The zero-based positions, in order.</param>
    /// <returns>The signature of a partial application: the kept parameters and the same result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="kept"/> is <see langword="null"/>.</exception>
    public FunctionSignature Keep(IReadOnlyList<int> kept)
    {
        ArgumentNullException.ThrowIfNull(kept);

        var parameters = new SequenceTypeInfo[kept.Count];
        for (var i = 0; i < parameters.Length; i++)
        {
            parameters[i] = Parameter(kept[i]);
        }

        return new FunctionSignature(parameters, Result);
    }

    /// <summary>
    /// Determines whether a function with this signature is an instance of a function test: the arity is the same, each parameter type
    /// of the test is a subtype of the parameter type here (and, when the test is bound under XPath 4.0, the other way round too), and the
    /// result type here is a subtype of the result type of the test.
    /// </summary>
    /// <param name="test">The signature of the function test.</param>
    /// <returns><see langword="true"/> when the function matches the test.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="test"/> is <see langword="null"/>.</exception>
    public bool IsSubtypeOf(FunctionSignature test)
    {
        ArgumentNullException.ThrowIfNull(test);

        if (_parameters.Length != test._parameters.Length)
        {
            return false;
        }

        for (var i = 0; i < _parameters.Length; i++)
        {
            if (
                !test._parameters[i].IsSubtypeOf(_parameters[i])
                || (
                    test.InvariantParameters
                    && !(_approximate?[i] ?? false)
                    && !_parameters[i].IsSubtypeOf(test._parameters[i])
                )
            )
            {
                return false;
            }
        }

        return Result.IsSubtypeOf(test.Result);
    }
}
