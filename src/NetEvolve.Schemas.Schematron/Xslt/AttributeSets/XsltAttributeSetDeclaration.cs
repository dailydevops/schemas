namespace NetEvolve.Schemas.Schematron.Xslt.AttributeSets;

using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// The compiled form of an <c>xsl:attribute-set</c> declaration. It does nothing when executed, because a declaration produces no
/// output: the instructions that name the set expand it from the <see cref="XsltAttributeSetTable"/>, and the module compiler only
/// accepts the declaration.
/// </summary>
internal sealed class XsltAttributeSetDeclaration : XsltExecutable
{
    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        return QueryStatus.Ok;
    }
}
