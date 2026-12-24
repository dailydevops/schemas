namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>The compiled form of an <c>xsl:mode</c> declaration: it carries the component for the table and does nothing when executed.</summary>
internal sealed class XsltModeDeclaration : XsltExecutable
{
    internal XsltModeDeclaration(XsltModeComponent component, IReadOnlyList<XsltTemplateDeclaration>? templates = null)
    {
        ArgumentNullException.ThrowIfNull(component);

        Component = component;
        Templates = templates ?? [];
    }

    /// <summary>Gets the template rules that the mode encloses (XSLT 4.0 draft), none for an ordinary declaration.</summary>
    internal IReadOnlyList<XsltTemplateDeclaration> Templates { get; }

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
