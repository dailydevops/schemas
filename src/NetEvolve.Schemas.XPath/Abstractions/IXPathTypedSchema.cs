namespace NetEvolve.Schemas.XPath.Abstractions;

/// <summary>
/// An <see cref="IXPathAssembledSchema"/> that also gives the schema types it validates with, so that an expression can bind sequence types to the very
/// types that a validation annotates its nodes with. The handles of a type belong to the provider instance, so a type that is bound with one provider
/// never matches a node that another provider annotated.
/// </summary>
/// <remarks>Internal until a second implementation is requested. The implementation is thread-safe.</remarks>
internal interface IXPathTypedSchema : IXPathAssembledSchema
{
    /// <summary>Gets the types of the schema, the provider that the annotations of every validation of this schema and of its <see cref="ForOptions"/> variants use.</summary>
    IXPathSchemaProvider TypeProvider { get; }

    /// <summary>Gets a variant of this schema for the mode and the type of other options, over the same compiled components and so with the same types.</summary>
    /// <param name="options">The options; the schemas and the locations of the options are ignored, the mode, the type, and the output settings are used.</param>
    /// <returns>The variant, <see langword="null"/> when the type of a type mode is not defined by the schema.</returns>
    IXPathAssembledSchema? ForOptions(XPathXsdValidatorOptions options);
}
