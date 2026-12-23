namespace NetEvolve.Schemas.Schematron.Seams;

using System;

/// <summary>The decisions that read the name of a query binding, in one place for every layer.</summary>
internal static class QueryBindingNames
{
    /// <summary>Tells whether a binding name selects the XSLT 3.0 instruction set and behavior.</summary>
    /// <param name="name">The binding name, or <see langword="null"/>.</param>
    /// <param name="ignoreCase"><see langword="true"/> for a name spelled by a schema, <see langword="false"/> for the canonical name of a registered binding.</param>
    /// <returns><see langword="true"/> for <c>xslt3</c>.</returns>
    internal static bool IsXslt3OrLater(string? name, bool ignoreCase = false) =>
        string.Equals(name, "xslt3", ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
