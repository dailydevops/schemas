namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:jkey</c> (Functions and Operators 4.0): the key of a JNode, which is the key of the entry in a map and the one-based
/// position in an array or a sequence; the empty sequence for a root and for the empty sequence. Without an argument the context item is
/// the argument: an absent one is XPDY0002, and one that is not a JNode is XPTY0004, as is an argument that is not a JNode.
/// </summary>
/// <remarks>Limitation: the parameter type <c>jnode()?</c> is checked in the body until the <c>jnode()</c> item type exists (slice 2 of #3011).</remarks>
internal sealed class JKeyFunction : Delta4Function
{
    /// <summary>Initializes a new instance of the <see cref="JKeyFunction"/> class.</summary>
    public JKeyFunction()
        : base("jkey", 0, 1, [new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne)]) { }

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

        if (!item.TryGetJNode(out var jnode))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (jnode.Key is { } key)
        {
            invocation.Result = XdmSequence.Create(key);
        }

        return XPathEvaluationStatus.Ok;
    }
}
