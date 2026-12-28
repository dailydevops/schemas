namespace NetEvolve.Schemas.Schematron.Pipeline;

using NetEvolve.Schemas.Schematron.Xslt.Serialization;
using NetEvolve.Schemas.Schematron.Xslt.Transform;
using NetEvolve.Schemas.XPath.Functions.Delta3;

/// <summary>What a compiled schema needs to write result documents.</summary>
internal sealed class ResultDocumentSettings(
    ISchematronResultDocumentWriter writer,
    SchematronResultDocumentLimits limits,
    XsltOutputDefinitions definitions,
    SerializationProfile profile
)
{
    internal ISchematronResultDocumentWriter Writer { get; } = writer;

    internal SchematronResultDocumentLimits Limits { get; } = limits;

    internal XsltOutputDefinitions Definitions { get; } = definitions;

    internal SerializationProfile Profile { get; } = profile;
}
