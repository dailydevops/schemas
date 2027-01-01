namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The executable form of a partial function application (XPath 3.0, 3.1.8), static or dynamic: a function item whose fixed arguments were
/// evaluated once, here, and whose arity is the number of placeholders.
/// </summary>
internal sealed class PartialApplicationNode : ExecutableNode
{
    private readonly ExecutableNode _function;
    private readonly ExecutableNode?[] _arguments;
    private readonly int[] _open;
    private readonly SourceSpan _location;
    private readonly bool _retainName;
    private readonly bool _sequenceTargets;

    /// <summary>Initializes a new instance of the <see cref="PartialApplicationNode"/> class.</summary>
    /// <param name="function">The function expression; for a static call, the named reference of the function.</param>
    /// <param name="arguments">The arguments; <see langword="null"/> stands for a placeholder.</param>
    /// <param name="location">The location of the call.</param>
    /// <param name="retainName"><see langword="true"/> when the item keeps the name of the function it binds (XPath 4.0).</param>
    /// <param name="sequenceTargets"><see langword="true"/> when the function expression can be a sequence of function items, each of which is applied (XPath 4.0).</param>
    /// <param name="openOrder">
    /// The positions of the placeholders in the order of the parameters of the item, <see langword="null"/> for the order of the arguments; a call with
    /// keyword arguments (XPath 4.0) can name the parameters in another order than the signature.
    /// </param>
    public PartialApplicationNode(
        ExecutableNode function,
        ExecutableNode?[] arguments,
        SourceSpan location,
        bool retainName = false,
        bool sequenceTargets = false,
        int[]? openOrder = null
    )
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentNullException.ThrowIfNull(arguments);

        _function = function;
        _arguments = arguments;
        _location = location;
        _retainName = retainName;
        _sequenceTargets = sequenceTargets;

        var open = new System.Collections.Generic.List<int>();
        for (var i = 0; i < arguments.Length; i++)
        {
            if (arguments[i] is null)
            {
                open.Add(i);
            }
        }

        _open = openOrder ?? open.ToArray();
    }

    /// <inheritdoc />
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var value = _function.Evaluate(context);
        if (_sequenceTargets)
        {
            // XPath 4.0: each function item of the target is applied partially with the same arguments; an empty target applies nothing, so its arguments are not evaluated.
            var targets = FunctionInvoker.RequireAll(value, _location);
            if (targets.Count == 0)
            {
                return XdmSequence.Empty;
            }

            var arguments = EvaluateArguments(context);
            var items = new XdmItem[targets.Count];
            for (var i = 0; i < items.Length; i++)
            {
                items[i] = Apply(targets[i], arguments, context);
            }

            return XdmSequence.FromOwnedArray(items);
        }

        var target = FunctionInvoker.Require(value, _location);
        CheckArity(target);
        return XdmSequence.Create(Apply(target, null, context));
    }

    private XdmSequence[] EvaluateArguments(XPathEvaluationContext context)
    {
        var values = new XdmSequence[_arguments.Length];
        for (var i = 0; i < values.Length; i++)
        {
            if (_arguments[i] is { } argument)
            {
                values[i] = argument.Evaluate(context);
            }
        }

        return values;
    }

    private void CheckArity(XdmFunction target)
    {
        if (target.Arity != _arguments.Length)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, _location.Offset, _location.Length);
        }
    }

    // The values are those that a sequence of targets shares; a single target evaluates each argument as it converts it.
    private XdmItem Apply(XdmFunction target, XdmSequence[]? values, XPathEvaluationContext context)
    {
        CheckArity(target);
        var fixedArguments = new XdmSequence[_arguments.Length];
        for (var i = 0; i < fixedArguments.Length; i++)
        {
            if (_arguments[i] is { } argument)
            {
                // The conversion happens once here, so a wrong argument is an error of the application, not of its calls.
                var value = values is null ? argument.Evaluate(context) : values[i];
                var conversion = target.Signature.Parameter(i).Conversion;
                // A library function takes a callback with fewer parameters than the declared function test, as a direct call does (#2992).
                if (target is NamedFunction named && TakesFewerParameters(value, conversion))
                {
                    conversion = named.RuntimeParameter(i);
                }

                fixedArguments[i] = FunctionConversion.Convert(
                    value,
                    conversion,
                    context.Annotations,
                    context: context
                );
            }
        }

        var signature = target.Signature.Keep(_open);
        return XdmItem.FromFunction(new PartialFunction(signature, target, fixedArguments, _open, _retainName));
    }

    private static bool TakesFewerParameters(in XdmSequence value, XPathParameterType expected) =>
        expected.Matcher?.FunctionTestArity is { } arity
        && value.Count == 1
        && value[0].TryGetFunction(out var function)
        && function!.Arity < arity;
}
