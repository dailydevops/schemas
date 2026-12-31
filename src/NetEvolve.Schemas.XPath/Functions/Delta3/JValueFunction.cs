namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:jvalue</c> (Functions and Operators 4.0): the value of a JNode; any other item is returned unchanged, and the empty
/// sequence gives the empty sequence. Without an argument the context item is the argument: an absent one is XPDY0002. The value of a
/// JNode that holds JNodes is returned as it is; no level beyond the first is removed.
/// </summary>
internal sealed class JValueFunction : Delta4Function
{
    /// <summary>Initializes a new instance of the <see cref="JValueFunction"/> class.</summary>
    public JValueFunction()
        : base("jvalue", 0, 1, [new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne)]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        XdmItem item;
        if (invocation.Arguments.Length > 0)
        {
            var argument = invocation.Arguments[0];
            if (argument.IsEmpty)
            {
                return XPathEvaluationStatus.Ok;
            }

            item = argument[0];
        }
        else
        {
            var value = invocation.Context.ContextValue ?? throw XPathErrors.Exception(XPathErrorCodes.XPDY0002);
            if (value.IsEmpty)
            {
                return XPathEvaluationStatus.Ok;
            }

            item = value.Count == 1 ? value[0] : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        invocation.Result = item.TryGetJNode(out var jnode) ? jnode.Value : XdmSequence.Create(item);
        return XPathEvaluationStatus.Ok;
    }
}
