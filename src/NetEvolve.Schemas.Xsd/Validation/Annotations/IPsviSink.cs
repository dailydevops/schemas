namespace NetEvolve.Schemas.Xsd.Validation.Annotations;

using NetEvolve.Schemas.Xsd.Contracts;

/// <summary>
/// The part of an annotation sink that keeps the declarations of the annotated nodes for the full post-schema-validation infoset (#90). The
/// <see cref="AnnotationListener"/> feeds it only when the validator runs at the full level, so a run at the basic level never calls it.
/// </summary>
internal interface IPsviSink
{
    /// <summary>Receives the declaration of an element at its start tag.</summary>
    /// <param name="ordinal">The ordinal of the element start event.</param>
    /// <param name="declaration">The element declaration, <see langword="null"/> when the element has none.</param>
    void ElementDeclaration(int ordinal, IXsdComponent? declaration);

    /// <summary>Receives the declaration of the attribute whose record the sink received last.</summary>
    /// <param name="declaration">The attribute declaration, <see langword="null"/> when the attribute has none.</param>
    void AttributeDeclaration(IXsdComponent? declaration);

    /// <summary>Receives the validation context and the schema error codes of an element at its end tag.</summary>
    /// <param name="ordinal">The ordinal of the element start event.</param>
    /// <param name="contextOrdinal">The ordinal of the element at which the assessment that covers the element began.</param>
    /// <param name="errorCodes">The ids of the rules that the element itself violated, <see langword="null"/> for none.</param>
    void ElementDetails(int ordinal, int contextOrdinal, string[]? errorCodes);

    /// <summary>Receives the validation context and the schema error codes of the attribute whose record the sink received last.</summary>
    /// <param name="contextOrdinal">The ordinal of the element at which the assessment that covers the attribute began.</param>
    /// <param name="errorCodes">The ids of the rules that the attribute violated, <see langword="null"/> for none.</param>
    void AttributeDetails(int contextOrdinal, string[]? errorCodes);
}
