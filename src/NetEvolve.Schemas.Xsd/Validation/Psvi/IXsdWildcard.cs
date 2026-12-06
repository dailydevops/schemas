#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the post-schema-validation component model (#90)

namespace NetEvolve.Schemas.Xsd;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;

/// <summary>A wildcard.</summary>
public interface IXsdWildcard : IXsdSchemaComponent
{
    /// <summary>Gets how matched items are assessed.</summary>
    XsdWildcardProcessing ProcessContents { get; }

    /// <summary>Gets the variety of the namespace constraint.</summary>
    XsdNamespaceConstraintVariety NamespaceConstraint { get; }

    /// <summary>Gets the namespaces of the constraint, empty for <see cref="XsdNamespaceConstraintVariety.Any"/>; the empty string is the absent namespace.</summary>
    IReadOnlyList<string> Namespaces { get; }

    /// <summary>Gets the names that the wildcard disallows (XSD 1.1).</summary>
    IReadOnlyList<XPathQName> DisallowedNames { get; }
}
