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

    /// <summary>Initializes a new instance of the <see cref="PartialApplicationNode"/> class.</summary>
    /// <param name="function">The function expression; for a static call, the named reference of the function.</param>
    /// <param name="arguments">The arguments; <see langword="null"/> stands for a placeholder.</param>
    /// <param name="location">The location of the call.</param>
    /// <param name="retainName"><see langword="true"/> when the item keeps the name of the function it binds (XPath 4.0).</param>
    public PartialApplicationNode(
        ExecutableNode function,
        ExecutableNode?[] arguments,
        SourceSpan location,
        bool retainName = false
    )
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentNullException.ThrowIfNull(arguments);

        _function = function;
        _arguments = arguments;
        _location = location;
        _retainName = retainName;

        var open = new System.Collections.Generic.List<int>();
        for (var i = 0; i < arguments.Length; i++)
        {
            if (arguments[i] is null)
            {
                open.Add(i);
            }
        }

        _open = open.ToArray();
    }

    /// <inheritdoc />
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var target = FunctionInvoker.Require(_function.Evaluate(context), _location);
        if (target.Arity != _arguments.Length)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, _location.Offset, _location.Length);
        }

        var fixedArguments = new XdmSequence[_arguments.Length];
        for (var i = 0; i < fixedArguments.Length; i++)
        {
            if (_arguments[i] is { } argument)
            {
                // The conversion happens once here, so a wrong argument is an error of the application, not of its calls.
                var value = argument.Evaluate(context);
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
        return XdmSequence.Create(
            XdmItem.FromFunction(new PartialFunction(signature, target, fixedArguments, _open, _retainName))
        );
    }

    private static bool TakesFewerParameters(in XdmSequence value, XPathParameterType expected) =>
        expected.Matcher?.FunctionTestArity is { } arity
        && value.Count == 1
        && value[0].TryGetFunction(out var function)
        && function!.Arity < arity;
}
