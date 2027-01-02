namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The function item of a named function reference (XPath 3.0, 3.1.6), of <c>fn:function-lookup</c>, and of a static call with a
/// placeholder: a function of the library with a fixed arity. The item keeps the focus that was in force when it was created, so a
/// context-dependent function such as <c>fn:position</c> reads the same focus however late it is called.
/// </summary>
/// <remarks>The result of the signature is the result type that the registration of the function declares for the arity. Limitation: a function without a declaration takes the result from <see cref="BuiltInResultTypes"/>, and <c>item()*</c> when that does not list it either (see <see cref="FunctionSignature"/>).</remarks>
internal class NamedFunction : XdmFunction
{
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";
    private const string MathNamespace = "http://www.w3.org/2005/xpath-functions/math";
    private const string MapNamespace = "http://www.w3.org/2005/xpath-functions/map";
    private const string ArrayNamespace = "http://www.w3.org/2005/xpath-functions/array";
    private const string SchemaNamespace = "http://www.w3.org/2001/XMLSchema";

    private readonly XPathFunction _function;
    private readonly XPathFocus _focus;

    /// <summary>Initializes a new instance of the <see cref="NamedFunction"/> class.</summary>
    /// <param name="function">The function.</param>
    /// <param name="signature">The signature, see <see cref="SignatureOf(XPathFunction, int)"/>.</param>
    /// <param name="focus">The focus the function runs with.</param>
    /// <exception cref="ArgumentNullException"><paramref name="function"/> or <paramref name="signature"/> is <see langword="null"/>.</exception>
    public NamedFunction(XPathFunction function, FunctionSignature signature, in XPathFocus focus)
        : base(function?.Name, signature)
    {
        ArgumentNullException.ThrowIfNull(function);

        _function = function;
        _focus = focus;
    }

    /// <summary>
    /// Gets the host slots that the function reads, as they were when the item was created; nothing unless a module provider is in
    /// force. Only <see cref="CapturingNamedFunction"/> holds them, so that every other function item does not pay for the field.
    /// </summary>
    private protected virtual CapturedSlots Slots => default;

    /// <inheritdoc />
    internal override IReadOnlyList<FunctionAnnotation> Annotations => _function.Annotations;

    /// <summary>Creates the function item, which keeps the host slots of the context when a module provider is in force.</summary>
    /// <param name="function">The function.</param>
    /// <param name="signature">The signature, see <see cref="SignatureOf(XPathFunction, int)"/>.</param>
    /// <param name="context">The evaluation context that creates the item; its focus is the one the function runs with.</param>
    /// <returns>The function item.</returns>
    public static NamedFunction Create(
        XPathFunction function,
        FunctionSignature signature,
        XPathEvaluationContext context
    ) =>
        !CapturedSlots.IsNeeded(context)
            ? new NamedFunction(function, signature, context.Focus)
            : new CapturingNamedFunction(function, signature, context.Focus, CapturedSlots.Of(context));

    /// <summary>Describes the signature of a library function of a given arity from its declared parameter types.</summary>
    /// <param name="function">The function.</param>
    /// <param name="arity">The arity, within the range of the function.</param>
    /// <returns>The signature.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="function"/> is <see langword="null"/>.</exception>
    public static FunctionSignature SignatureOf(XPathFunction function, int arity) =>
        Describe(function, arity, XPathVersion.V31, approximations: true);

    /// <summary>Describes the signature of a library function of a given arity under a language version.</summary>
    /// <param name="function">The function.</param>
    /// <param name="arity">The arity, within the range of the function.</param>
    /// <param name="version">The language version; XPath 4.0 reports the types that Functions and Operators 4.0 declares where <see cref="BuiltInSignatures40"/> lists the function, every other version the declared types of the function.</param>
    /// <returns>The signature. Only a signature under XPath 4.0 records which parameter types are approximations, because only a function test of XPath 4.0 asks for it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="function"/> is <see langword="null"/>.</exception>
    public static FunctionSignature SignatureOf(XPathFunction function, int arity, XPathVersion version) =>
        Describe(function, arity, version, approximations: version == XPathVersion.V40);

    private static FunctionSignature Describe(
        XPathFunction function,
        int arity,
        XPathVersion version,
        bool approximations
    )
    {
        ArgumentNullException.ThrowIfNull(function);

        if (version == XPathVersion.V40 && BuiltInSignatures40.TryGet(function, arity, out var listed))
        {
            return listed!;
        }

        var parameters = new SequenceTypeInfo[arity];
        List<int>? approximate = null;
        for (var i = 0; i < parameters.Length; i++)
        {
            var declared = function.DeclaredParameter(i);
            if (declared is null && approximations)
            {
                (approximate ??= []).Add(i);
            }

            parameters[i] = declared ?? SequenceTypeInfo.FromParameter(function.ParameterTypeAt(i));
        }

        var result = function.DeclaredResult(arity) ?? BuiltInResultTypes.Of(function);
        return approximate is null
            ? new FunctionSignature(parameters, result)
            : new QualifiedFunctionSignature(parameters, result, approximateParameters: approximate);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Both come from a named function reference or a lookup that resolved to the same function with the same arity. They share the focus
    /// as far as the function reads it (<see cref="FocusReadBy(XPathFunction, int)"/>).
    /// </remarks>
    internal override bool IsRecognizablyEquivalent(XdmFunction other, XPathEvaluationContext context, int depth) =>
        other is NamedFunction named
        && ReferenceEquals(_function, named._function)
        && Arity == named.Arity
        && SameFocus(in _focus, in named._focus, FocusReadBy(_function, Arity));

    // What a function reads of the focus that it was created under. Functions and Operators 4.0 (function equivalence) lets two references
    // to a function of the library that is not context-dependent differ in the dynamic context, and a processor may ignore the differences
    // that have no bearing. Only a function of the library is known to read less than all of it: a host or user-defined function may
    // default a parameter to any part of the focus.
    private static FocusParts FocusReadBy(XPathFunction function, int arity)
    {
        // A function that a prolog declares states what its defaults read; its body has no focus. Only XPath 4.0 compares function items.
        if (function.FocusReadAt(arity) is { } declared)
        {
            return declared;
        }

        var name = function.Name;
        var space = name.NamespaceName;
        var isFn = string.Equals(space, FunctionNamespace, StringComparison.Ordinal);
        if (
            !isFn
            && !string.Equals(space, MathNamespace, StringComparison.Ordinal)
            && !string.Equals(space, MapNamespace, StringComparison.Ordinal)
            && !string.Equals(space, ArrayNamespace, StringComparison.Ordinal)
            && !string.Equals(space, SchemaNamespace, StringComparison.Ordinal)
        )
        {
            return FocusParts.All;
        }

        if (arity == 0)
        {
            // The functions without an argument read the context item, or the position or the size, and nothing else of the focus.
            return !isFn ? FocusParts.Item
                : string.Equals(name.LocalName, "position", StringComparison.Ordinal) ? FocusParts.Position
                : string.Equals(name.LocalName, "last", StringComparison.Ordinal) ? FocusParts.Size
                : FocusParts.Item;
        }

        // With every parameter that may default to the context item given a function reads no focus. The exceptions are the functions
        // that default their last parameter although one argument is required, and the lookup, which resolves a name under the focus.
        return
            isFn
            && (
                string.Equals(name.LocalName, "id", StringComparison.Ordinal)
                || string.Equals(name.LocalName, "idref", StringComparison.Ordinal)
                || string.Equals(name.LocalName, "element-with-id", StringComparison.Ordinal)
                || string.Equals(name.LocalName, "lang", StringComparison.Ordinal)
                || string.Equals(name.LocalName, "function-lookup", StringComparison.Ordinal)
            )
            ? FocusParts.All
            : FocusParts.None;
    }

    private static bool SameFocus(in XPathFocus first, in XPathFocus second, FocusParts parts) =>
        ((parts & FocusParts.Position) == 0 || first.Position == second.Position)
        && ((parts & FocusParts.Size) == 0 || first.Size == second.Size)
        && (
            (parts & FocusParts.Item) == 0
            || (first.Item.Equals(second.Item) && Nullable.Equals(first.Value, second.Value))
        );

    /// <summary>Gets the conversion that a direct call applies to an argument.</summary>
    /// <param name="index">The zero-based position of the argument.</param>
    /// <returns>
    /// The parameter type that the call converts to at run time. It is not the declared type of the signature: a callback may declare fewer
    /// parameters than the declared function test, and the function drops the arguments that it does not take.
    /// </returns>
    internal XPathParameterType RuntimeParameter(int index) => _function.ParameterTypeAt(index);

    /// <inheritdoc />
    public override XdmSequence Invoke(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        ArgumentNullException.ThrowIfNull(context);

        var previous = context.Focus;
        context.RestoreFocus(_focus);
        using var slots = Slots.Enter(context);
        try
        {
            return _function.Call(context, arguments);
        }
        finally
        {
            context.RestoreFocus(previous);
        }
    }
}
