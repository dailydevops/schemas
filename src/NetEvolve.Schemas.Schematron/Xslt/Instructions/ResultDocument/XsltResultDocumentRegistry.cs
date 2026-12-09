namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.ResultDocument;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>Adds <c>xsl:result-document</c> to the registry of one <c>fn:transform</c> run; every other build leaves it unsupported (#32).</summary>
internal sealed class XsltResultDocumentRegistry : IXsltInstructionRegistry
{
    private readonly IXsltInstructionRegistry _inner;
    private readonly XsltResultDocumentInstruction _instruction = new();

    internal XsltResultDocumentRegistry(IXsltInstructionRegistry inner)
    {
        ArgumentNullException.ThrowIfNull(inner);

        _inner = inner;
    }

    public XsltElementClass Classify(in XPathQName name, XsltPosition where, out IXsltInstruction instruction)
    {
        if (!IsResultDocument(in name))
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
        if (IsResultDocument(in name))
        {
            instruction = _instruction;
            return true;
        }

        return _inner.TryGet(in name, out instruction);
    }

    public bool TryGetSynthetic(XsltSyntheticElement kind, out IXsltInstruction instruction) =>
        _inner.TryGetSynthetic(kind, out instruction);

    public bool IsAvailable(in XPathQName name) => IsResultDocument(in name) || _inner.IsAvailable(in name);

    private static bool IsResultDocument(in XPathQName name) =>
        string.Equals(name.NamespaceName, XsltInstructionRegistry.Namespace, StringComparison.Ordinal)
        && string.Equals(name.LocalName, "result-document", StringComparison.Ordinal);
}
