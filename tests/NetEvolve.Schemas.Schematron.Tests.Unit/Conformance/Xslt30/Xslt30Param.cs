namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System.Collections.Generic;

/// <summary>A stylesheet parameter of a case; the <see cref="Select"/> expression is evaluated without a context item.</summary>
/// <param name="Name">The lexical name of the parameter.</param>
/// <param name="Select">The XPath expression of the value.</param>
/// <param name="IsStatic">Whether the parameter is static.</param>
/// <param name="Namespaces">The namespaces in scope of the element, by prefix.</param>
internal sealed record Xslt30Param(
    string Name,
    string? Select,
    bool IsStatic,
    IReadOnlyDictionary<string, string> Namespaces
);
