namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The executable form of a dynamic function call (XPath 3.0, 3.2.2): the function expression is evaluated, then the arguments. Under
/// XPath 4.0 the function expression can be a sequence of function items or the empty sequence.
/// </summary>
internal sealed class DynamicCallNode : ExecutableNode
{
    private readonly ExecutableNode _function;
    private readonly ExecutableNode[] _arguments;
    private readonly SourceSpan _location;
    private readonly bool _acceptsSequence;

    /// <summary>Initializes a new instance of the <see cref="DynamicCallNode"/> class.</summary>
    /// <param name="function">The function expression.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="location">The location of the call.</param>
    /// <param name="acceptsSequence">
    /// <see langword="true"/> under XPath 4.0, where the function expression can be a sequence of function items, which are all called, or
    /// the empty sequence, which gives the empty sequence.
    /// </param>
    public DynamicCallNode(
        ExecutableNode function,
        ExecutableNode[] arguments,
        SourceSpan location,
        bool acceptsSequence = false
    )
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentNullException.ThrowIfNull(arguments);

        _function = function;
        _arguments = arguments;
        _location = location;
        _acceptsSequence = acceptsSequence;
    }

    /// <inheritdoc />
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (_acceptsSequence)
        {
            return EvaluateSequence(context);
        }

        var function = FunctionInvoker.Require(_function.Evaluate(context), _location);
        var arguments = new XdmSequence[_arguments.Length];
        for (var i = 0; i < arguments.Length; i++)
        {
            arguments[i] = _arguments[i].Evaluate(context);
        }

        return FunctionInvoker.Call(function, context, arguments, _location);
    }

    // XPath 4.0: each function item of the target is called with the same arguments and the results are concatenated; an empty target
    // calls nothing, so its arguments are not evaluated.
    private XdmSequence EvaluateSequence(XPathEvaluationContext context)
    {
        var functions = FunctionInvoker.RequireAll(_function.Evaluate(context), _location);
        if (functions.Count == 0)
        {
            return XdmSequence.Empty;
        }

        var arguments = new XdmSequence[_arguments.Length];
        for (var i = 0; i < arguments.Length; i++)
        {
            arguments[i] = _arguments[i].Evaluate(context);
        }

        if (functions.Count == 1)
        {
            return FunctionInvoker.Call(functions[0], context, arguments, _location);
        }

        var results = new XdmItemList(context.Limits.MaxSequenceSize, _location);
        try
        {
            for (var i = 0; i < functions.Count; i++)
            {
                var result = FunctionInvoker.Call(functions[i], context, arguments, _location);
                results.AddRange(in result);
            }

            return results.ToSequence();
        }
        finally
        {
            results.Dispose();
        }
    }
}
