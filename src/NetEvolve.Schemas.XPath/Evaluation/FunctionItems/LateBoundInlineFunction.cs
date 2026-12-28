namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>An inline function that reads some of its captured variables, or the host slots it was created with, when it is called.</summary>
internal sealed class LateBoundInlineFunction(
    FunctionItemNode node,
    XPathQName[] closureNames,
    XdmSequence[] closureValues,
    LateBoundVariables? late,
    CapturedSlots slots
) : InlineFunction(node, closureNames, closureValues)
{
    private protected override LateBoundVariables? Late => late;

    private protected override CapturedSlots Slots => slots;
}
