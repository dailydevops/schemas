namespace NetEvolve.Schemas.Xsd.Wildcards.Negation;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Contracts;

// Limitation: the keywords ##defined and ##definedSibling have no public view; they depend on the declarations around the wildcard.
internal sealed partial class NegatedWildcard : IXsdWildcard
{
    XsdSchemaComponentKind IXsdSchemaComponent.Kind => XsdSchemaComponentKind.Wildcard;

    XsdWildcardProcessing IXsdWildcard.ProcessContents => PsviMap.Processing(ProcessContents);

    XsdNamespaceConstraintVariety IXsdWildcard.NamespaceConstraint => Core.Wildcard.VarietyView(Constraint.Variety);

    IReadOnlyList<string> IXsdWildcard.Namespaces => Constraint.Namespaces;

    IReadOnlyList<XPathQName> IXsdWildcard.DisallowedNames => Constraint.DisallowedNames;
}
