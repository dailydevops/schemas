namespace NetEvolve.Schemas.Schematron.Seams;

using System;

/// <summary>The decisions that read the name of a query binding, in one place for every layer.</summary>
internal static class QueryBindingNames
{
    /// <summary>Tells whether a binding name selects the XSLT 3.0 instruction set and behavior, which <c>xslt4</c> includes.</summary>
    /// <param name="name">The binding name, or <see langword="null"/>.</param>
    /// <param name="ignoreCase"><see langword="true"/> for a name spelled by a schema, <see langword="false"/> for the canonical name of a registered binding.</param>
    /// <returns><see langword="true"/> for <c>xslt3</c> and <c>xslt4</c>.</returns>
    internal static bool IsXslt3OrLater(string? name, bool ignoreCase = false)
    {
        var comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        return string.Equals(name, "xslt3", comparison) || string.Equals(name, "xslt4", comparison);
    }

    /// <summary>Tells whether a binding name selects the XSLT 4.0 draft behavior.</summary>
    /// <param name="name">The binding name, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> for <c>xslt4</c>.</returns>
    internal static bool IsXslt4(string? name) => string.Equals(name, "xslt4", StringComparison.Ordinal);
}
