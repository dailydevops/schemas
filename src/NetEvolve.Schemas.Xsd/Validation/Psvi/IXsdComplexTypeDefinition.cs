#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

using System.Collections.Generic;

/// <summary>A complex type definition.</summary>
public interface IXsdComplexTypeDefinition : IXsdTypeDefinition
{
    /// <summary>Gets a value indicating whether the type is abstract.</summary>
    bool IsAbstract { get; }

    /// <summary>Gets the methods of derivation that the block property prevents from substituting.</summary>
    XsdDerivationKinds Block { get; }

    /// <summary>Gets the method by which the type derives from its base type.</summary>
    XsdDerivationKinds DerivationMethod { get; }

    /// <summary>Gets the content type variety.</summary>
    XsdContentKind ContentKind { get; }

    /// <summary>Gets the content model, <see langword="null"/> for empty and simple content.</summary>
    IXsdParticle? ContentParticle { get; }

    /// <summary>Gets the simple type of simple content, otherwise <see langword="null"/>.</summary>
    IXsdSimpleTypeDefinition? SimpleContentType { get; }

    /// <summary>Gets the attribute uses.</summary>
    IReadOnlyList<IXsdAttributeUse> AttributeUses { get; }

    /// <summary>Gets the attribute wildcard, <see langword="null"/> when there is none.</summary>
    IXsdWildcard? AttributeWildcard { get; }

    /// <summary>Gets the XSD 1.1 assertions, empty in XSD 1.0.</summary>
    IReadOnlyList<IXsdAssertion> Assertions { get; }
}
