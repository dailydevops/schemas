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
}
