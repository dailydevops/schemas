namespace NetEvolve.Schemas.XQuery.Prolog.Functions;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Prolog.DecimalFormat;

/// <summary>
/// A function that a query declares (XQuery 1.0, section 4.15): the name, one parameter type per argument, and the result type. The call path of the
/// XPath package applies the function conversion rules to the arguments (XQuery 1.0, section 3.1.5) before <see cref="Invoke"/> runs; the result is
/// converted by the same rules. The call nests, so it is counted against the recursion depth and the frame bound of the evaluation context.
/// </summary>
internal sealed class UserFunction : XPathFunction
{
    private readonly XPathQName[] _parameterNames;
    private readonly XPathParameterType[] _parameterTypes;
    private readonly XPathParameterType? _result;
    private readonly UserFunctionBody _body;
    private readonly int _tableArity;
    private readonly ulong _skipped;
    private KeywordParameter[]? _keywordParameters;
    private IReadOnlyList<FunctionAnnotation> _annotations = FunctionAnnotation.None;

    /// <summary>Initializes a new instance of the <see cref="UserFunction"/> class.</summary>
    /// <param name="declaration">The declaration.</param>
    /// <param name="name">The expanded name.</param>
    /// <param name="parameterNames">The expanded names of all declared parameters.</param>
    /// <param name="parameterTypes">The types of all declared parameters, one per parameter.</param>
    /// <param name="result">The result type, <see langword="null"/> for <c>item()*</c>.</param>
    /// <param name="variablesBefore">The number of global variables declared in front of the function, which the body sees.</param>
    /// <param name="arity">
    /// The number of arguments of this function, from the number of required parameters up to the number of all parameters; a parameter beyond
    /// it takes its default value (XQuery 4.0 draft, "Function Declaration"). The declaration registers one function for each accepted arity.
    /// </param>
    /// <param name="body">The holder of the compiled body, which the functions of one declaration share.</param>
    public UserFunction(
        FunctionDeclaration declaration,
        XPathQName name,
        XPathQName[] parameterNames,
        XPathParameterType[] parameterTypes,
        XPathParameterType? result,
        int variablesBefore,
        int arity,
        UserFunctionBody body
    )
        : base(name, arity, arity, Prefix(parameterTypes, arity, 0))
    {
        Declaration = declaration;
        VariablesBefore = variablesBefore;
        _parameterNames = parameterNames;
        _parameterTypes = parameterTypes;
        _result = result;
        _body = body;
        _tableArity = arity;
    }

    // A keyword call: it takes the arguments of the parameters below the arity that it reaches and that it does not skip.
    private UserFunction(UserFunction origin, int arity, ulong skipped)
        : base(
            origin.Name,
            arity - Count(skipped),
            arity - Count(skipped),
            Prefix(origin._parameterTypes, arity, skipped)
        )
    {
        Declaration = origin.Declaration;
        VariablesBefore = origin.VariablesBefore;
        _parameterNames = origin._parameterNames;
        _parameterTypes = origin._parameterTypes;
        _result = origin._result;
        _body = origin._body;
        _tableArity = arity;
        _skipped = skipped;
        _keywordParameters = origin._keywordParameters;
        _annotations = origin._annotations;
    }

    // The types of the parameters that the call supplies, in order: the base class converts its arguments by position.
    private static XPathParameterType[] Prefix(XPathParameterType[] types, int arity, ulong skipped)
    {
        var supplied = new XPathParameterType[arity - Count(skipped)];
        var next = 0;
        for (var i = 0; i < arity; i++)
        {
            if ((skipped & (1UL << i)) == 0)
            {
                supplied[next++] = types[i];
            }
        }

        return supplied;
    }

    private static int Count(ulong bits)
    {
        var count = 0;
        for (; bits != 0; bits &= bits - 1)
        {
            count++;
        }

        return count;
    }

    /// <inheritdoc/>
    internal override IReadOnlyList<KeywordParameter>? KeywordParameters => _keywordParameters ??= Describe();

    /// <inheritdoc/>
    internal override bool KeywordPlaceholders => true;

    /// <inheritdoc/>
    /// <remarks>
    /// The body has no focus, so a call reads the focus only through the defaults of the parameters that it leaves out. A default that is a
    /// literal reads none of it and <c>.</c> reads the context item; any other default is taken to read all of it.
    /// </remarks>
    internal override FocusParts? FocusReadAt(int arity)
    {
        var parts = FocusParts.None;
        for (var i = 0; i < _parameterNames.Length; i++)
        {
            if (i < _tableArity && (_skipped & (1UL << i)) == 0)
            {
                continue;
            }

            parts |= Declaration.Parameters[i].Default switch
            {
                StringLiteral or IntegerLiteral or DecimalLiteral or DoubleLiteral => FocusParts.None,
                ContextItemExpression => FocusParts.Item,
                _ => FocusParts.All,
            };
        }

        return parts;
    }

    /// <inheritdoc/>
    internal override bool MayDeferPendingArguments => true;

    /// <inheritdoc/>
    internal override bool DefersPendingArgument(int index)
    {
        // The arguments of a keyword call are the parameters below the arity that the call does not skip, in order.
        var parameter = -1;
        for (var seen = -1; seen < index; )
        {
            parameter++;
            if ((_skipped & (1UL << parameter)) == 0)
            {
                seen++;
            }
        }

        // The references of the body are known once it is compiled, which happens after the calls that refer to it; a body that is not compiled yet reads everything.
        // A function that calls itself stays as it is: with the argument left out the recursion would never end, where the value needs itself (XQDY0054).
        return _body.Expression is not null
            && Declaration.Parameters[parameter].Type is null
            && !_body.References.Contains(_parameterNames[parameter])
            && !CallsItself();
    }

    private bool CallsItself()
    {
        foreach (var reference in _body.References)
        {
            if (reference is UserFunction function && ReferenceEquals(function._body, _body))
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc/>
    internal override XPathFunction BindKeywordCall(int arity, ulong skipped) => new UserFunction(this, arity, skipped);

    private KeywordParameter[] Describe()
    {
        var parameters = new KeywordParameter[_parameterNames.Length];
        for (var i = 0; i < parameters.Length; i++)
        {
            parameters[i] = new KeywordParameter(_parameterNames[i], Declaration.Parameters[i].IsRequired);
        }

        return parameters;
    }

    /// <summary>Gets the declaration.</summary>
    public FunctionDeclaration Declaration { get; }

    /// <summary>Gets a value indicating whether the function is <c>%private</c>: a module that imports its module does not see it (XQuery 3.0, section 4.15).</summary>
    public bool IsPrivate { get; internal set; }

    /// <summary>Gets the annotations of the declaration (XQuery 4.0), which a function item of the function keeps.</summary>
    internal IReadOnlyList<FunctionAnnotation> DeclaredAnnotations
    {
        get => _annotations;
        set => _annotations = value;
    }

    /// <inheritdoc />
    internal override IReadOnlyList<FunctionAnnotation> Annotations => _annotations;

    /// <summary>Gets the expanded names of the parameters.</summary>
    public XPathQName[] ParameterNames => _parameterNames;

    /// <summary>Gets the number of global variables declared in front of the function; the body sees those and no other.</summary>
    public int VariablesBefore { get; }

    /// <summary>Gets the holder of the compiled body.</summary>
    public UserFunctionBody Body => _body;

    /// <inheritdoc/>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        invocation.Result = Run(invocation.Context, invocation.Arguments);
        return XPathEvaluationStatus.Ok;
    }

    /// <summary>
    /// Whether a call of <paramref name="callee"/> in tail position of this function may run after the body has returned: it is a user function, and no
    /// conversion to the result type of this function is left to do after it.
    /// </summary>
    /// <param name="callee">The called function.</param>
    /// <returns><see langword="true"/> when the call may be deferred.</returns>
    public bool CanDefer(XPathFunction callee) =>
        callee is UserFunction function && (_result is null || IsSameType(_result, function._result));

    // Two kind tests have matchers of their own, so they never count as the same type; such a call is just not deferred.
    private static bool IsSameType(XPathParameterType? first, XPathParameterType? second) =>
        first is { } a
        && second is { } b
        && a.ItemType == b.ItemType
        && a.Occurrence == b.Occurrence
        && a.AtomicTypeId.Equals(b.AtomicTypeId)
        && ReferenceEquals(a.Matcher, b.Matcher)
        && ReferenceEquals(a.UserCast, b.UserCast);

    private XdmSequence Run(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        var callDepth = context.CallDepth;
        var frameDepth = context.FrameDepth;
        var focus = context.Focus;
        var function = this;
        try
        {
            // The trampoline: a call in tail position comes back as a pending call and runs here, after the frames of its caller are gone. It still
            // counts toward the call depth, so endless recursion ends as before; only the frame cost of the finished caller is released.
            while (true)
            {
                // The first body takes the default values with the focus of the call; a body that a tail call started has none, as the body that called it.
                var value = function.EvaluateBody(context, arguments, frameDepth);
                if (context.TailCall is not { } next)
                {
                    return function._result is { } result
                        ? FunctionConversion.Convert(value, result, context.Annotations, context.Limits, context)
                        : value;
                }

                context.TailCall = null;
                function = (UserFunction)next.Function;
                arguments = next.Arguments;
            }
        }
        finally
        {
            context.TailCall = null;
            context.RestoreFocus(focus);
            context.CallDepth = callDepth;
            context.FrameDepth = frameDepth;
        }
    }

    private XdmSequence EvaluateBody(
        XPathEvaluationContext context,
        ReadOnlySpan<XdmSequence> arguments,
        long frameDepth
    )
    {
        var expression = _body.Expression
            ?? throw XPathErrors.Exception(
                XPathErrorCodes.XPST0017,
                Declaration.NameSpan.Offset,
                Declaration.NameSpan.Length
            );
        var location = Declaration.Location;
        var span = new SourceSpan(location.Offset, location.Length);

        // A call nests the evaluation of its body, and the body can call again, so the depth of the calls and the levels they take are bounded like the
        // calls of a function item, and a depth that the stack cannot carry is the same breach.
        var depth = ++context.CallDepth;
        context.FrameDepth = frameDepth + 1L + expression.Compiled.Depth;
        context.Limits.ThrowIfTooDeep(depth, span);
        context.Limits.ThrowIfTooManyFrames(context.FrameDepth, span);

        // The body runs with the decimal formats of its own module, not with those of the module that called it.
        using var formats = DecimalFormatScope.Enter(context, _body.Formats);
        var variables = context.Variables;
        var count = _parameterNames.Length;
        if (_tableArity != count || _skipped != 0)
        {
            arguments = WithDefaults(context, arguments, frameDepth, span);
            context.FrameDepth = frameDepth + 1L + expression.Compiled.Depth;
        }

        var previous = count == 0 ? [] : new XdmSequence[count];
        var shadowed = count == 0 ? [] : new bool[count];
        var bound = 0;
        try
        {
            // The body sees its parameters and the global variables, never the variables of the caller; the previous value of a name is put back on exit.
            for (; bound < count; bound++)
            {
                shadowed[bound] = variables.TryGet(_parameterNames[bound], out previous[bound]);
                variables.Set(_parameterNames[bound], arguments[bound]);
            }

            // The body has no focus (XQuery 1.0, section 4.15).
            context.RestoreFocus(default);
            return expression.Evaluate(context);
        }
        catch (XPathException exception)
            when (_body.Positions is { } positions && XPathException.Stamp(exception, positions, _body.BodyOffset))
        {
            // The filter never holds: it only records where the error left the body.
            throw;
        }
        finally
        {
            for (var i = bound - 1; i >= 0; i--)
            {
                if (shadowed[i])
                {
                    variables.Set(_parameterNames[i], previous[i]);
                }
                else
                {
                    variables.Remove(_parameterNames[i]);
                }
            }
        }
    }

    // A parameter that the call leaves out takes the value of its default expression, evaluated per call with the focus of the call and in the static
    // context of the declaration, so the earlier parameters are not in scope (XQuery 4.0 draft, "Function Declaration"). The value is converted to the type
    // of the parameter like an argument. A default counts toward the frame bound and runs under the limits of the context like any nested evaluation.
    private XdmSequence[] WithDefaults(
        XPathEvaluationContext context,
        ReadOnlySpan<XdmSequence> arguments,
        long frameDepth,
        SourceSpan span
    )
    {
        var defaults = _body.Defaults;
        var values = new XdmSequence[_parameterNames.Length];
        var next = 0;
        for (var i = 0; i < values.Length; i++)
        {
            if (i < _tableArity && (_skipped & (1UL << i)) == 0)
            {
                values[i] = arguments[next++];
                continue;
            }

            // A required parameter is never left out: the static call binding rejects such a call.
            var expression = defaults?[i]
                ?? throw XPathErrors.Exception(XPathErrorCodes.XPST0017, span.Offset, span.Length);
            context.FrameDepth = frameDepth + 1L + expression.Compiled.Depth;
            context.Limits.ThrowIfTooManyFrames(context.FrameDepth, span);
            values[i] = FunctionConversion.Convert(
                expression.Evaluate(context),
                _parameterTypes[i],
                context.Annotations,
                context.Limits,
                context
            );
        }

        return values;
    }
}
