namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using NetEvolve.Schemas.Schematron.Seams;

/// <summary>The compiled form of an <c>xsl:mode</c> declaration: it carries the component for the table and does nothing when executed.</summary>
internal sealed class XsltModeDeclaration : XsltExecutable
{
    internal XsltModeDeclaration(XsltModeComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);

        Component = component;
    }

    /// <summary>Gets the mode.</summary>
    internal XsltModeComponent Component { get; }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        return QueryStatus.Ok;
    }
}
