namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Evaluate;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// Adds <c>xsl:evaluate</c> to the registry of one build (issue #22). The shared catalog does not know the element, because it is
/// compiled only on request: with the switch of <see cref="SchematronCompileOptions.AllowDynamicEvaluation"/> off the instruction is
/// the "dynamic evaluation is disabled" error, with it on the instruction compiles the element.
/// </summary>
internal sealed class XsltEvaluateRegistry : IXsltInstructionRegistry
{
    private readonly IXsltInstructionRegistry _inner;
    private readonly XsltEvaluateInstruction _instruction;

    internal XsltEvaluateRegistry(
        IXsltInstructionRegistry inner,
        SchematronCompileOptions options,
        DynamicEvaluationSettings? settings = null
    )
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(options);

        _inner = inner;
        _instruction = new XsltEvaluateInstruction(
            options.AllowDynamicEvaluation ? settings ?? new DynamicEvaluationSettings(options) : null
        );
    }

    public XsltElementClass Classify(in XPathQName name, XsltPosition where, out IXsltInstruction instruction)
    {
        if (!IsEvaluate(in name))
        {
            return _inner.Classify(in name, where, out instruction);
        }

        instruction = _instruction;
        return (_instruction.Position & where) != XsltPosition.None
            ? XsltElementClass.Registered
            : XsltElementClass.Misplaced;
    }

    public bool TryGet(in XPathQName name, out IXsltInstruction instruction)
    {
        if (IsEvaluate(in name))
        {
            instruction = _instruction;
            return true;
        }

        return _inner.TryGet(in name, out instruction);
    }

    public bool TryGetSynthetic(XsltSyntheticElement kind, out IXsltInstruction instruction) =>
        _inner.TryGetSynthetic(kind, out instruction);

    public bool IsAvailable(in XPathQName name) =>
        IsEvaluate(in name) ? _instruction.IsEnabled : _inner.IsAvailable(in name);

    private static bool IsEvaluate(in XPathQName name) =>
        string.Equals(name.NamespaceName, XsltInstructionRegistry.Namespace, StringComparison.Ordinal)
        && string.Equals(name.LocalName, "evaluate", StringComparison.Ordinal);
}
