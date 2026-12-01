namespace NetEvolve.Schemas.Schematron.Model;

using System;
using System.Collections.Generic;

/// <summary>The <c>diagnostics</c> element.</summary>
public sealed class SchematronDiagnostics : SchematronNode
{
    internal SchematronDiagnostics(
        DocumentLocation location,
        IReadOnlyList<SchematronDiagnostic> items,
        IReadOnlyList<SchematronInclude>? includes = null
    )
        : base(location)
    {
        Items = items;
        Includes = includes ?? Array.Empty<SchematronInclude>();
    }

    // The include elements, placed by their indices; replaced by stage Resolve.
    internal IReadOnlyList<SchematronInclude> Includes { get; }

    /// <summary>Gets the diagnostics.</summary>
    public IReadOnlyList<SchematronDiagnostic> Items { get; }
}
