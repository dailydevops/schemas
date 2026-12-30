namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Types;

/// <summary>A named function reference that runs with the host slots it was created with.</summary>
internal sealed class CapturingNamedFunction(
    XPathFunction function,
    FunctionSignature signature,
    XPathFocus focus,
    CapturedSlots slots
) : NamedFunction(function, signature, focus)
{
    private protected override CapturedSlots Slots => slots;
}
