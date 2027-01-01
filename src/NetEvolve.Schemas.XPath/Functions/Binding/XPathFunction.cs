namespace NetEvolve.Schemas.XPath.Functions.Binding;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A function with a declared signature: the one descriptor of built-in, host, and user-defined functions. A function states its
/// expanded name, arity range, availability flags, and one parameter type per declared parameter; <see cref="Call"/> is the single
/// call path that converts the arguments by the function conversion rules (XPath 2.0, 3.1.5) before <c>Invoke</c> runs.
/// </summary>
/// <remarks>
/// Implementations are stateless or thread-safe. For a variadic function the last declared parameter type applies to every further
/// argument. Limitation: <c>Invoke</c> alone does not convert; every caller goes through <see cref="Call"/>. A function of the
/// public contract (<see cref="XPathHostFunction"/>) declares no parameter types and is wrapped by <see cref="HostFunctionAdapter"/>.
/// </remarks>
internal abstract class XPathFunction : XPathHostFunction
{
    private static readonly XPathParameterType AnyItems = new(XPathItemType.Item, Occurrence.ZeroOrMore);

    private readonly XPathParameterType[] _parameters;

    // The declared result types by arity range; empty for a function without a declaration. Copy on write, so a bound copy may share it.
    private DeclaredResult[] _results = [];

    // The static types of single parameters (index and type) that the static typing pass reads in place of the conversion type, for a
    // parameter that the conversion type cannot express (a function type). Copy on write, like the results.
    private (int Index, SequenceTypeInfo Type)[] _staticParameters = [];

    /// <summary>Gets the annotations of the function (XQuery 4.0); none unless a declaration in a prolog annotates it.</summary>
    internal virtual IReadOnlyList<FunctionAnnotation> Annotations => FunctionAnnotation.None;

    /// <summary>
    /// Gets the part of the focus that a call with <paramref name="arity"/> arguments reads, for a function that knows it exactly (XPath 4.0:
    /// a function that a prolog declares reads the focus through the defaults of the parameters that the call leaves out).
    /// </summary>
    /// <param name="arity">The number of arguments of the call.</param>
    /// <returns>The parts of the focus that are read, or <see langword="null"/> when the function does not know and may read all of it.</returns>
    internal virtual FocusParts? FocusReadAt(int arity) => null;

    /// <summary>Gets a value indicating whether a call may leave an argument unevaluated (<see cref="DefersPendingArgument"/>); only the functions that a prolog declares may.</summary>
    internal virtual bool MayDeferPendingArguments => false;

    /// <summary>
    /// Asks whether the argument at <paramref name="index"/>, a reference to a variable whose value is still being computed, may stay unevaluated because the
    /// function never reads the parameter. The call then passes the empty sequence in its place.
    /// </summary>
    /// <param name="index">The position of the argument among the arguments of the call.</param>
    /// <returns><see langword="true"/> when the parameter is never read and has no declared type.</returns>
    internal virtual bool DefersPendingArgument(int index) => false;

    /// <summary>Initializes a new instance of the <see cref="XPathFunction"/> class.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="minArity">The minimum number of arguments.</param>
    /// <param name="maxArity">The maximum number of arguments; <see cref="int.MaxValue"/> for a variadic function.</param>
    /// <param name="parameters">The declared parameter types: one per argument, or one per argument up to the last one that repeats; empty for <c>item()*</c> everywhere. The list is copied.</param>
    /// <exception cref="ArgumentNullException"><paramref name="parameters"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The arity range is invalid, or the number of parameter types lies outside it.</exception>
    protected XPathFunction(XPathQName name, int minArity, int maxArity, IReadOnlyList<XPathParameterType> parameters)
        : base(name, minArity, maxArity)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.Count > 0)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(parameters.Count, minArity);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(parameters.Count, maxArity);
        }

        _parameters = new XPathParameterType[parameters.Count];
        for (var i = 0; i < _parameters.Length; i++)
        {
            _parameters[i] = parameters[i];
        }
    }

    /// <summary>
    /// Gets the parameters of the full signature of a function that a call may name by keyword arguments (XPath 4.0), in order, or
    /// <see langword="null"/> for a function that knows no parameter names. The names are internal, so the public contract does not change.
    /// </summary>
    internal virtual IReadOnlyList<KeywordParameter>? KeywordParameters => null;

    /// <summary>Gets a value indicating whether a call that names the parameters of the function by keywords may also hold placeholders, which makes it a partial application (XQuery 4.0).</summary>
    internal virtual bool KeywordPlaceholders => false;

    /// <summary>Creates the function that a keyword call binds: <paramref name="arity"/> parameters, of which the ones in <paramref name="skipped"/> take their default values.</summary>
    /// <param name="arity">The number of parameters the call reaches, the position of the last named one included.</param>
    /// <param name="skipped">The bit set of the optional parameters, below <paramref name="arity"/>, that the call leaves out.</param>
    /// <returns>The function, which takes one argument for each parameter that is not skipped.</returns>
    internal virtual XPathFunction BindKeywordCall(int arity, ulong skipped) =>
        throw new NotSupportedException("The function knows no parameter names.");

    /// <summary>Gets a value indicating whether the function is the constructor of a labeled record type of the host, which a call may give keyword arguments (XPath 4.0).</summary>
    internal bool IsRecordConstructor { get; private protected set; }

    /// <summary>Gets the collations that a call of this function can name; a function that the registry bound to a static context holds its collations.</summary>
    internal CollationScope Collations { get; private protected set; } = CollationScope.Default;

    /// <summary>Creates a copy of this function that resolves collation arguments in a scope.</summary>
    /// <param name="scope">The scope.</param>
    /// <returns>The bound copy; this function is unchanged.</returns>
    internal XPathFunction WithCollations(CollationScope scope)
    {
        var bound = (XPathFunction)MemberwiseClone();
        bound.Collations = scope;
        return bound;
    }

    /// <summary>Gets the result type that the registration declares for a call with a given number of arguments.</summary>
    /// <param name="arity">The number of arguments.</param>
    /// <returns>The declared result type; <see langword="null"/> when the function declares none for this arity, which stands for the pessimistic default <c>item()*</c>.</returns>
    internal SequenceTypeInfo? DeclaredResult(int arity)
    {
        for (var i = _results.Length - 1; i >= 0; i--)
        {
            if (arity >= _results[i].MinArity && arity <= _results[i].MaxArity)
            {
                return _results[i].Type;
            }
        }

        return null;
    }

    /// <summary>Takes over the declared result and parameter types of <paramref name="source"/>, for a copy of it that holds a static base URI.</summary>
    /// <param name="source">The function the copy stands for.</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    internal void CopyDeclarationsFrom(XPathFunction source)
    {
        ArgumentNullException.ThrowIfNull(source);

        _results = source._results;
        _staticParameters = source._staticParameters;
    }

    /// <summary>Declares the result type for an arity range; a later declaration wins for an arity that an earlier one covers.</summary>
    /// <param name="minArity">The smallest number of arguments the declaration covers.</param>
    /// <param name="maxArity">The largest number of arguments the declaration covers.</param>
    /// <param name="type">The result type.</param>
    /// <exception cref="ArgumentNullException"><paramref name="type"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The range is empty.</exception>
    internal void DeclareResult(int minArity, int maxArity, SequenceTypeInfo type)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentOutOfRangeException.ThrowIfLessThan(minArity, 0);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxArity, minArity);

        var declared = new DeclaredResult[_results.Length + 1];
        for (var i = 0; i < _results.Length; i++)
        {
            declared[i] = _results[i];
        }

        declared[declared.Length - 1] = new DeclaredResult(minArity, maxArity, type);
        _results = declared;
    }

    /// <summary>Gets the static type that the typing pass expects for an argument, when it is declared.</summary>
    /// <param name="index">The zero-based position of the argument.</param>
    /// <returns>The declared static type; <see langword="null"/> when the conversion type stands for it.</returns>
    internal SequenceTypeInfo? DeclaredParameter(int index)
    {
        foreach (var (position, type) in _staticParameters)
        {
            if (position == index)
            {
                return type;
            }
        }

        return null;
    }

    /// <summary>Declares the static type of one parameter for the typing pass; the conversion at run time stays as it is.</summary>
    /// <param name="index">The zero-based position of the argument.</param>
    /// <param name="type">The parameter type.</param>
    /// <exception cref="ArgumentNullException"><paramref name="type"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative.</exception>
    internal void DeclareParameter(int index, SequenceTypeInfo type)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentOutOfRangeException.ThrowIfLessThan(index, 0);

        var declared = new (int Index, SequenceTypeInfo Type)[_staticParameters.Length + 1];
        for (var i = 0; i < _staticParameters.Length; i++)
        {
            declared[i] = _staticParameters[i];
        }

        declared[declared.Length - 1] = (index, type);
        _staticParameters = declared;
    }

    /// <summary>Gets the type expected for an argument.</summary>
    /// <param name="index">The zero-based position of the argument.</param>
    /// <returns>The declared type; the last declared type for a position beyond the declared parameters.</returns>
    public XPathParameterType ParameterTypeAt(int index)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(index, 0);

        return _parameters.Length == 0 ? AnyItems : _parameters[Math.Min(index, _parameters.Length - 1)];
    }

    /// <summary>Converts the arguments to the declared parameter types and invokes the function.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="arguments">The arguments as evaluated, one sequence each.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The number of arguments lies outside the arity range.</exception>
    /// <exception cref="XPathException">An argument does not match its type (XPTY0004) or cannot be cast (FORG0001), or the function reports an error.</exception>
    public XdmSequence Call(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfLessThan(arguments.Length, MinArity);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(arguments.Length, MaxArity);

        var count = arguments.Length;
        if (count == 0)
        {
            return Run(context, default);
        }

        // Cached, so that a call allocates nothing in steady state; cleared, because a cached array must not keep sequences alive.
        var converted = SmallArrayCache<XdmSequence>.Rent(count);
        try
        {
            for (var i = 0; i < count; i++)
            {
                converted[i] = FunctionConversion.Convert(
                    arguments[i],
                    ParameterTypeAt(i),
                    context.Annotations,
                    context.Limits,
                    context
                );
            }

            return Run(context, new ReadOnlySpan<XdmSequence>(converted, 0, count));
        }
        finally
        {
            SmallArrayCache<XdmSequence>.Return(converted, count);
        }
    }

    /// <summary>Converts the arguments in place and invokes the function; the caller owns the array, so a call rents no second one.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="arguments">The arguments as evaluated; every slot is replaced by its converted value.</param>
    /// <returns>The result.</returns>
    /// <exception cref="XPathException">An argument does not match its type (XPTY0004) or cannot be cast (FORG0001), or the function reports an error.</exception>
    internal XdmSequence CallOwned(XPathEvaluationContext context, Span<XdmSequence> arguments)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfLessThan(arguments.Length, MinArity);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(arguments.Length, MaxArity);

        for (var i = 0; i < arguments.Length; i++)
        {
            arguments[i] = FunctionConversion.Convert(
                arguments[i],
                ParameterTypeAt(i),
                context.Annotations,
                context.Limits,
                context
            );
        }

        return Run(context, arguments);
    }

    private XdmSequence Run(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> converted)
    {
        var call = new XPathFunctionCall(context, converted) { Collations = Collations };
        if (Invoke(ref call) == XPathEvaluationStatus.Ok)
        {
            return call.Result;
        }

        // A host function may report the error without a diagnostic: the exception then still carries an identifiable code.
        throw new XPathException(
            call.Diagnostic.QName == default ? XPathDiagnostic.Create(XPathErrorCodes.FOER0000) : call.Diagnostic
        );
    }
}
