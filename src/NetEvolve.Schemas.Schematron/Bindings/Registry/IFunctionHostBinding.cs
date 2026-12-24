namespace NetEvolve.Schemas.Schematron.Bindings.Registry;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Types;

/// <summary>
/// A binding that can add the signature-only host functions of one schema (the stylesheet functions, design #150 EP-13) to the
/// static context of every expression it compiles. The registry holds one shared instance per name, so the functions of a schema
/// make a derived binding and never change the shared one.
/// </summary>
internal interface IFunctionHostBinding : IQueryBinding
{
    /// <summary>Creates a binding that compiles with the functions in addition to its own.</summary>
    /// <param name="functions">The host functions of the schema.</param>
    /// <returns>The derived binding with the same name and flags.</returns>
    IQueryBinding WithFunctions(IReadOnlyList<XPathHostFunction> functions);

    /// <summary>Creates a binding whose static contexts carry the schema types of the imported schemas (<c>xsl:import-schema</c>, #23).</summary>
    /// <param name="provider">The provider of the imported simple types.</param>
    /// <returns>The derived binding with the same name, flags, and functions.</returns>
    IQueryBinding WithSchemaProvider(IXPathSchemaProvider provider);

    /// <summary>
    /// Creates a binding whose static contexts carry the schema types of the imported schemas of a schema role
    /// (<c>xsl:import-schema</c> with a <c>role</c>, XSLT 4.0): an expression whose effective <c>schema-role</c> is the role sees the
    /// provider of that role and nothing else.
    /// </summary>
    /// <param name="providers">The provider of each role.</param>
    /// <returns>The derived binding with the same name, flags, functions, and schema types.</returns>
    IQueryBinding WithSchemaRoles(IReadOnlyDictionary<string, IXPathSchemaProvider> providers);

    /// <summary>Creates a binding whose static contexts carry the named item types of the stylesheet (<c>xsl:item-type</c>, #2887).</summary>
    /// <param name="types">The named item types.</param>
    /// <returns>The derived binding with the same name, flags, functions, and schema types.</returns>
    IQueryBinding WithNamedItemTypes(IXPathNamedItemTypes types);
}
