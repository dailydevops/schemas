namespace NetEvolve.Schemas.Xsd.Wildcards.Core;

using System.Collections.Generic;
using NetEvolve.Schemas.Xsd.Contracts;

internal sealed partial class Wildcard : IXsdWildcard
{
    XsdSchemaComponentKind IXsdSchemaComponent.Kind => XsdSchemaComponentKind.Wildcard;

    XsdWildcardProcessing IXsdWildcard.ProcessContents => PsviMap.Processing(ProcessContents);

    XsdNamespaceConstraintVariety IXsdWildcard.NamespaceConstraint => VarietyView(Constraint.Variety);

    // The internal enumeration orders Not before Enumeration, the public one the other way round: never cast.
    internal static XsdNamespaceConstraintVariety VarietyView(NamespaceConstraintVariety variety) =>
        variety switch
        {
            NamespaceConstraintVariety.Any => XsdNamespaceConstraintVariety.Any,
            NamespaceConstraintVariety.Not => XsdNamespaceConstraintVariety.Not,
            _ => XsdNamespaceConstraintVariety.Enumeration,
        };

    IReadOnlyList<string> IXsdWildcard.Namespaces => Constraint.Values;

    IReadOnlyList<NetEvolve.Schemas.XPath.Api.XPathQName> IXsdWildcard.DisallowedNames => [];
}
