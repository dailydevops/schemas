namespace NetEvolve.Schemas.XPath.Api;

using System;
using NetEvolve.Schemas.Xml.Regex.Operations;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Regex;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The executable form of a call of <c>fn:matches</c>, <c>fn:replace</c>, or <c>fn:tokenize</c> whose pattern and flags are literals:
/// the pattern is compiled when the expression is lowered, so an evaluation neither parses the flags nor looks the pattern up.
/// </summary>
internal sealed class BoundRegexCallNode : ExecutableNode
{
    private readonly BoundRegexFunction _function;
    private readonly ExecutableNode[] _arguments;
    private readonly RegexOperations _operations;

    /// <summary>Initializes a new instance of the <see cref="BoundRegexCallNode"/> class.</summary>
    /// <param name="function">The function.</param>
    /// <param name="arguments">The argument expressions; the node takes ownership of the array.</param>
    /// <param name="operations">The operations of the literal pattern and flags.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public BoundRegexCallNode(BoundRegexFunction function, ExecutableNode[] arguments, RegexOperations operations)
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(operations);

        _function = function;
        _arguments = arguments;
        _operations = operations;
    }

    /// <inheritdoc />
    /// <exception cref="Errors.XPathException">An argument does not match its type (XPTY0004) or cannot be cast (FORG0001), or the function reports an error.</exception>
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        context.Charge(1);
        var count = _arguments.Length;
#if NET8_0_OR_GREATER
        // The functions take at most four arguments, which the buffer holds; it lives in this frame, so it needs no cleanup.
        var buffer = default(XdmArgumentBuffer);
        var values = ((Span<XdmSequence>)buffer).Slice(0, count);
        for (var i = 0; i < count; i++)
        {
            values[i] = _arguments[i].Evaluate(context);
        }

        return _function.CallBound(context, values, _operations);
#else
        var values = SmallArrayCache<XdmSequence>.Rent(count);
        try
        {
            for (var i = 0; i < count; i++)
            {
                values[i] = _arguments[i].Evaluate(context);
            }

            return _function.CallBound(context, values.AsSpan(0, count), _operations);
        }
        finally
        {
            SmallArrayCache<XdmSequence>.Return(values, count);
        }
#endif
    }
}
