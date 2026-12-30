namespace NetEvolve.Schemas.XPath.Functions.Processor;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:message($input as item()*, $label as xs:string? := ()) as empty-sequence()</c> (Functions and Operators 4.0): the value and
/// the label go to the trace slot of the host (<see cref="Abstractions.XPathHostSlots"/>), as those of <c>fn:trace</c> do, and nowhere
/// when it is unset. Nothing is serialized here, so logging raises no error of its own. An absent label is the empty string.
/// </summary>
internal sealed class MessageFunction : XPathFunction
{
    private static readonly XPathParameterType[] Parameters =
    [
        new(XPathItemType.Item, Occurrence.ZeroOrMore),
        new(XPathItemType.String, Occurrence.ZeroOrOne),
    ];

    public MessageFunction(int arity)
        : base(
            new XPathQName(XPathStaticContext.Default.DefaultFunctionNamespace, "message"),
            arity,
            arity,
            Parameters.AsSpan(0, arity).ToArray()
        ) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var label = string.Empty;
        if (invocation.Arguments.Length == 2 && !invocation.Arguments[1].IsEmpty)
        {
            _ = invocation.Arguments[1][0].TryGetString(out label);
        }

        invocation.Context.Host.Trace?.Invoke(label!, invocation.Arguments[0]);
        invocation.Result = XdmSequence.Empty;
        return XPathEvaluationStatus.Ok;
    }
}
