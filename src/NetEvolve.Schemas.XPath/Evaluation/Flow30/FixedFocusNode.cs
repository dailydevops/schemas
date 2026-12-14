namespace NetEvolve.Schemas.XPath.Evaluation.Flow30;

using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The executable form of the body of a focus function (XPath 4.0, 4.5.6.1): the right side is evaluated once, with the whole value of the
/// left side as the context value, the position one, and the size one.
/// </summary>
internal sealed class FixedFocusNode : ExecutableNode
{
    private readonly ExecutableNode _value;
    private readonly ExecutableNode _body;

    /// <summary>Initializes a new instance of the <see cref="FixedFocusNode"/> class.</summary>
    /// <param name="value">The expression whose value is the context value of the body.</param>
    /// <param name="body">The expression evaluated once.</param>
    /// <exception cref="System.ArgumentNullException">An expression is <see langword="null"/>.</exception>
    public FixedFocusNode(ExecutableNode value, ExecutableNode body)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(body);

        _value = value;
        _body = body;
    }

    /// <inheritdoc />
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var value = _value.Evaluate(context);
        var outer = context.EnterFixedFocus(value);
        try
        {
            return _body.Evaluate(context);
        }
        finally
        {
            context.RestoreFocus(outer);
        }
    }
}
