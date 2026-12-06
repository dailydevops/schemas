#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

/// <summary>The variety of the namespace constraint of a wildcard.</summary>
public enum XsdNamespaceConstraintVariety
{
    /// <summary>Any namespace.</summary>
    Any = 0,

    /// <summary>Only the listed namespaces.</summary>
    Enumeration = 1,

    /// <summary>Every namespace except the listed ones.</summary>
    Not = 2,
}
