namespace NetEvolve.Schemas.Xsd.Validation.Assembly;

using System.Collections.Generic;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.Versioning.Constructs;

/// <summary>
/// The one table of the XSD 1.1 constructs that the assembled validator does not support yet (design #146 DP-16). Under the
/// default version every occurrence would be a located schema error, so no schema is silently read with 1.0 semantics; XSD-78 (#360)
/// removes a row together with its tests when it implements the construct. Every construct is wired now, so the table is empty
/// and stays as the gate for a construct that a later XSD version adds. The <c>assert</c> element of a complex type, the
/// <c>assertion</c> facet of a simple type, the <c>explicitTimezone</c> facet, the <see langword="override"/> element, the type
/// <c>alternative</c>, and the <c>openContent</c> and <c>defaultOpenContent</c> elements (#1424) are wired (they have no row), and so are the <c>inheritable</c> and <c>xpathDefaultNamespace</c> attributes, the
/// <c>targetNamespace</c> attribute of a local declaration, the <see langword="ref"/> attribute of an identity constraint, the
/// <c>notNamespace</c> and <c>notQName</c> attributes of a wildcard, the <c>defaultAttributes</c> and <c>defaultAttributesApply</c> attributes, and a list of substitution group heads (XSD-78, #360).
/// </summary>
/// <remarks>
/// The rows of the strict 1.0 table (<see cref="Strict10ConstructTable"/>) would be the first rows; their not-yet-supported code is the
/// strict code plus 40, the offset that the rule codes share (NES4020 and NES4060). The datatype <c>xs:precisionDecimal</c> (NES4076, #64)
/// and the datatype <c>xs:error</c> (NES4077, #1431) are registered with the built-in types of XSD 1.1 and have no row; the two codes stay
/// in the rule catalog, retired, because the catalog is part of the public contract.
/// Conditional inclusion (<c>vc:</c> attributes) is applied before the gate sees a document, so a construct inside an excluded block is not reported.
/// </remarks>
internal static class Xsd11ConstructTable
{
    private const int NotYetSupportedOffset = 40;

    internal static IReadOnlyList<Xsd11Construct> Entries { get; } = Create();

    private static List<Xsd11Construct> Create()
    {
        var entries = new List<Xsd11Construct>(Strict10ConstructTable.Entries.Count);
        foreach (var strict in Strict10ConstructTable.Entries)
        {
            if (
                strict.IsAttribute
                    ? (
                        strict.Name
                        is "notNamespace"
                            or "notQName"
                            or "inheritable"
                            or "xpathDefaultNamespace"
                            or "defaultAttributes"
                            or "defaultAttributesApply"
                    ) || (strict.Name == "targetNamespace" && strict.LocalOnly)
                    : strict.Name
                        is "assert"
                            or "assertion"
                            or "explicitTimezone"
                            or "maxScale"
                            or "minScale"
                            or "override"
                            or "alternative"
                            or "openContent"
                            or "defaultOpenContent"
            )
            {
                continue;
            }

            entries.Add(
                new Xsd11Construct(
                    strict.IsAttribute,
                    [strict.Name],
                    XsdRuleLookup.Find(new DiagnosticCode(strict.Rule.Code.Number + NotYetSupportedOffset)),
                    strict.Owners,
                    strict.LocalOnly
                )
            );
        }

        return entries;
    }
}
