namespace NetEvolve.Schemas.XQuery.Prolog.Functions;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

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

    private XdmSequence Run(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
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
        var cost = 1L + expression.Compiled.Depth;
        context.FrameDepth += cost;
        var variables = context.Variables;
        var count = _parameterNames.Length;
        var previous = count == 0 ? [] : new XdmSequence[count];
        var shadowed = count == 0 ? [] : new bool[count];
        var focus = context.Focus;
        var bound = 0;
        try
        {
            context.Limits.ThrowIfTooDeep(depth, span);
            context.Limits.ThrowIfTooManyFrames(context.FrameDepth, span);

            // The body sees its parameters and the global variables, never the variables of the caller; the previous value of a name is put back on exit.
            for (; bound < count; bound++)
            {
                shadowed[bound] = variables.TryGet(_parameterNames[bound], out previous[bound]);
                variables.Set(_parameterNames[bound], arguments[bound]);
            }

            // The body has no focus (XQuery 1.0, section 4.15).
            context.RestoreFocus(default);
            var value = expression.Evaluate(context);
            return _result is { } result
                ? FunctionConversion.Convert(value, result, context.Annotations, context.Limits, context)
                : value;
        }
        finally
        {
            context.RestoreFocus(focus);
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

            context.CallDepth--;
            context.FrameDepth -= cost;
        }
    }
}
