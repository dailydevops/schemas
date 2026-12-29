namespace NetEvolve.Schemas.XQuery.Prolog.Functions;

using System;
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
    private readonly XPathParameterType? _result;
    private readonly UserFunctionBody _body;

    /// <summary>Initializes a new instance of the <see cref="UserFunction"/> class.</summary>
    /// <param name="declaration">The declaration.</param>
    /// <param name="name">The expanded name.</param>
    /// <param name="parameterNames">The expanded names of the parameters.</param>
    /// <param name="parameterTypes">The parameter types, one per parameter.</param>
    /// <param name="result">The result type, <see langword="null"/> for <c>item()*</c>.</param>
    /// <param name="variablesBefore">The number of global variables declared in front of the function, which the body sees.</param>
    public UserFunction(
        FunctionDeclaration declaration,
        XPathQName name,
        XPathQName[] parameterNames,
        XPathParameterType[] parameterTypes,
        XPathParameterType? result,
        int variablesBefore
    )
        : base(name, parameterNames.Length, parameterNames.Length, parameterTypes)
    {
        Declaration = declaration;
        VariablesBefore = variablesBefore;
        _parameterNames = parameterNames;
        _result = result;
        _body = new UserFunctionBody();
    }

    /// <summary>Gets the declaration.</summary>
    public FunctionDeclaration Declaration { get; }

    /// <summary>Gets a value indicating whether the function is <c>%private</c>: a module that imports its module does not see it (XQuery 3.0, section 4.15).</summary>
    public bool IsPrivate { get; internal set; }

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
}
