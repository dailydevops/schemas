namespace NetEvolve.Schemas.XPath.Abstractions;

using System.Collections.Generic;
using NetEvolve.Schemas.Resources;

/// <summary>The options of <c>fn:xsd-validator</c> as the XPath package read and checked them.</summary>
internal sealed class XPathXsdValidatorOptions
{
    /// <summary>Gets the option <c>use-imported-schema</c>.</summary>
    internal bool UseImportedSchema { get; set; } = true;

    /// <summary>Gets the option <c>schema</c>, serialized.</summary>
    internal IReadOnlyList<XPathXsdSchemaDocument> Schemas { get; set; } = [];

    /// <summary>Gets the option <c>schema-location</c>: absolute references, resolved against the static base URI.</summary>
    internal IReadOnlyList<string> SchemaLocations { get; set; } = [];

    /// <summary>Gets the option <c>target-namespace</c>; the empty string is the no-namespace schema.</summary>
    internal IReadOnlyList<string> TargetNamespaces { get; set; } = [];

    /// <summary>Gets a value indicating whether <c>use-xsi-schema-location</c> is set.</summary>
    internal bool UseXsiSchemaLocation { get; set; }

    /// <summary>Gets the resolver of the schema location hints of an instance; it refuses every request without <c>trust-external</c>.</summary>
    internal IResourceResolver? HintResolver { get; set; }

    /// <summary>Gets a value indicating whether XSD 1.1 is requested (the option <c>xsd-version</c> is 1.1).</summary>
    internal bool RequiresXsd11 { get; set; }

    /// <summary>Gets the validation mode.</summary>
    internal XPathXsdMode Mode { get; set; }

    /// <summary>Gets the namespace of the governing type, <see langword="null"/> when there is none.</summary>
    internal string? TypeNamespace { get; set; }

    /// <summary>Gets the local name of the governing type, <see langword="null"/> when there is none.</summary>
    internal string? TypeLocalName { get; set; }

    /// <summary>Gets a value indicating whether the typed node is returned.</summary>
    internal bool ReturnTypedNode { get; set; } = true;

    /// <summary>Gets a value indicating whether the error details are returned.</summary>
    internal bool ReturnErrorDetails { get; set; }
}
