namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// The compiled form of an <c>xsl:template</c> declaration: it carries the component for the table that the module compiler builds,
/// and it does nothing when executed, because a declaration produces no output.
/// </summary>
internal sealed class XsltTemplateDeclaration : XsltExecutable
{
    internal XsltTemplateDeclaration(XsltTemplateComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);

        Component = component;
    }

    /// <summary>Gets the template.</summary>
    internal XsltTemplateComponent Component { get; }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        return QueryStatus.Ok;
    }
}
