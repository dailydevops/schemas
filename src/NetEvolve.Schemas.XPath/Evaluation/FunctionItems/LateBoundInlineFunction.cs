namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>An inline function that reads some of its captured variables when it is called.</summary>
internal sealed class LateBoundInlineFunction(
    FunctionItemNode node,
    XPathQName[] closureNames,
    XdmSequence[] closureValues,
    LateBoundVariables late
) : InlineFunction(node, closureNames, closureValues)
{
    private protected override LateBoundVariables Late => late;
}
