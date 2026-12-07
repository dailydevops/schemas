#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation infoset (#90)

namespace NetEvolve.Schemas.Xsd;

/// <summary>The extent of the post-schema-validation infoset (PSVI) that the validator records per element and attribute.</summary>
public enum XsdPsviLevel
{
    /// <summary>The four properties of the annotation sink: validity, type name, nilled state, and typed value. The default; the validator stores nothing more.</summary>
    Basic = 0,

    /// <summary>Additionally the declaration, the member type definition, the schema default, the schema error codes, the validation context, and the schema information of <see cref="XsdAnnotation"/>.</summary>
    Full = 1,
}
