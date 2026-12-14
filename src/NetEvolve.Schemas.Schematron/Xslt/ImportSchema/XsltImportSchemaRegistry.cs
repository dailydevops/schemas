namespace NetEvolve.Schemas.Schematron.Xslt.ImportSchema;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>Adds <c>xsl:import-schema</c> to the registry of a build whose host registered a schema importer (#23); the shared catalog does not know the element.</summary>
internal sealed class XsltImportSchemaRegistry(IXsltInstructionRegistry inner) : IXsltInstructionRegistry
{
    private readonly XsltImportSchemaInstruction _instruction = new();

    public XsltElementClass Classify(in XPathQName name, XsltPosition where, out IXsltInstruction instruction)
    {
        if (!IsImportSchema(in name))
        {
            return inner.Classify(in name, where, out instruction);
        }

        instruction = _instruction;
        return (_instruction.Position & where) != XsltPosition.None
            ? XsltElementClass.Registered
            : XsltElementClass.Misplaced;
    }

    public bool TryGet(in XPathQName name, out IXsltInstruction instruction)
    {
        if (IsImportSchema(in name))
        {
            instruction = _instruction;
            return true;
        }

        return inner.TryGet(in name, out instruction);
    }

    public bool TryGetSynthetic(XsltSyntheticElement kind, out IXsltInstruction instruction) =>
        inner.TryGetSynthetic(kind, out instruction);

    public bool IsAvailable(in XPathQName name) => IsImportSchema(in name) || inner.IsAvailable(in name);

    private static bool IsImportSchema(in XPathQName name) =>
        string.Equals(name.NamespaceName, XsltInstructionRegistry.Namespace, StringComparison.Ordinal)
        && string.Equals(name.LocalName, "import-schema", StringComparison.Ordinal);
}
