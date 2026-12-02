namespace NetEvolve.Schemas.Schematron.Xslt.Serialization;

using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// The compiled form of an <c>xsl:output</c> or <c>xsl:character-map</c> declaration. The declarations are parsed and checked, then
/// ignored (maintainer decision of 2026-12-01, #33): nothing applies them to the SVRL output, and executing one does nothing.
/// </summary>
internal sealed class XsltSerializationDeclaration : XsltExecutable
{
    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        return QueryStatus.Ok;
    }
}
