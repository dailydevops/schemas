namespace NetEvolve.Schemas.Schematron.Xslt.Transform;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>The origin of the declarations of a stylesheet that runs without a Schematron schema: no parameters, no lets, and only the prefixes that the stylesheet declares itself.</summary>
internal sealed class XsltStylesheetOrigin : XsltOrigin
{
    internal XsltStylesheetOrigin(string? systemId)
    {
        Location = new DocumentLocation(systemId, 1, 1);
    }

    /// <inheritdoc />
    internal override DocumentLocation Location { get; }

    /// <inheritdoc />
    internal override SchematronEdition Edition => SchematronEdition.Iso2025;

    /// <inheritdoc />
    internal override IReadOnlyList<SchematronNamespace> Namespaces => [];

    /// <inheritdoc />
    internal override IReadOnlyList<SchematronParameter> Parameters => [];

    /// <inheritdoc />
    internal override IReadOnlyList<SchematronLet> Lets => [];
}
