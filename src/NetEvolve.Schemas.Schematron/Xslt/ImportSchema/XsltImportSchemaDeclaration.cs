namespace NetEvolve.Schemas.Schematron.Xslt.ImportSchema;

using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// The compiled form of an <c>xsl:import-schema</c> declaration. It does nothing when executed: the build imports the schema once,
/// before any expression compiles (<see cref="XsltSchemaImports"/>).
/// </summary>
internal sealed class XsltImportSchemaDeclaration : XsltExecutable
{
    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        return QueryStatus.Ok;
    }
}
