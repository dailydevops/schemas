namespace NetEvolve.Schemas.Xsd.SimpleTypes.Checks;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xsd.Attributes.Declarations;
using NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Declarations11;
using NetEvolve.Schemas.Xsd.Derivation.Types;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.Elements;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;
using NetEvolve.Schemas.Xsd.Validation.Core;

/// <summary>
/// Checks that the default or fixed value of an element or attribute is valid for its type (Structures sections 3.2.6 and 3.3.6):
/// the value is assessed against the simple type, or, for an element of a complex type, against its simple content; a complex type
/// with element-only or empty content, or with mixed content whose particle cannot be empty, cannot have a value constraint. A type that is ID or derived from ID cannot carry a value constraint
/// (a-props-correct 3 and 4, e-props-correct 5) in XSD 1.0 only; XSD 1.1 dropped the rule.
/// </summary>
/// <remarks>
/// Limitations: the value is assessed through the assessor, which evaluates the own facets of a user-defined simple type; the lexical value is not converted to its
/// canonical form, as the specification does not need it for the check. An attribute use is checked against the type of its declaration; the
/// agreement of a use with the value constraint of its declaration is checked when the use is built.
/// </remarks>
internal static class ValueConstraintCheck
{
    /// <summary>Checks the value constraint of an element declaration.</summary>
    /// <param name="element">The declaration, after its type is resolved.</param>
    /// <param name="assessor">The assessor that checks the value against the type.</param>
    /// <param name="version">The XSD version.</param>
    /// <param name="reporter">The reporter.</param>
    /// <param name="deviations">The switches of the System.Xml.Schema compatibility mode.</param>
    /// <returns><see langword="true"/> when the declaration has no constraint, or when the constraint is valid.</returns>
    internal static bool Check(
        ElementDeclaration element,
        ISimpleValueAssessor assessor,
        XsdVersion version,
        XsdIssueReporter reporter,
        XsdSystemXmlSchemaDeviations deviations = XsdSystemXmlSchemaDeviations.None
    )
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(assessor);
        ArgumentNullException.ThrowIfNull(reporter);
        GuardVersion(version);

        var constraint = element.ValueConstraint;
        if (constraint.Kind == ElementValueConstraintKind.None)
        {
            return true;
        }

        switch (element.TypeDefinition)
        {
            case null:
                // An unresolved type is reported by the resolver; a second error would only repeat it.
                return true;
            case ComplexTypeDefinition complex:
                return CheckComplexType(element, complex, constraint.Value, assessor, version, reporter, deviations);
            case { Kind: XsdComponentKind.SimpleType } simple:
                return !IsIdWithConstraint(simple, element.Location, version, reporter)
                    && CheckValue(
                        simple,
                        constraint.Value,
                        assessor,
                        XsdRuleCodes.CosValidDefault,
                        element.Location,
                        reporter,
                        deviations
                    );
            default:
                // A built-in complex type is anyType, which is mixed with a particle that can be empty.
                return true;
        }
    }

    /// <summary>Checks the value constraint of an attribute declaration.</summary>
    /// <param name="attribute">The declaration.</param>
    /// <param name="assessor">The assessor that checks the value against the type.</param>
    /// <param name="version">The XSD version.</param>
    /// <param name="reporter">The reporter.</param>
    /// <param name="deviations">The switches of the System.Xml.Schema compatibility mode.</param>
    /// <returns><see langword="true"/> when the declaration has no constraint, or when the constraint is valid.</returns>
    internal static bool Check(
        AttributeDeclaration attribute,
        ISimpleValueAssessor assessor,
        XsdVersion version,
        XsdIssueReporter reporter,
        XsdSystemXmlSchemaDeviations deviations = XsdSystemXmlSchemaDeviations.None
    )
    {
        ArgumentNullException.ThrowIfNull(attribute);
        ArgumentNullException.ThrowIfNull(assessor);
        ArgumentNullException.ThrowIfNull(reporter);
        GuardVersion(version);

        if (
            attribute.ValueConstraint.Kind != AttributeValueConstraintKind.None
            && IsIdWithConstraint(attribute.TypeDefinition, attribute.Location, version, reporter, true)
        )
        {
            return false;
        }

        return CheckAttributeValue(
            attribute.ValueConstraint,
            attribute.TypeDefinition,
            attribute.Location,
            assessor,
            AttributeRule(version),
            reporter,
            deviations
        );
    }

    /// <summary>Checks the value constraint of an attribute use.</summary>
    /// <param name="use">The use.</param>
    /// <param name="assessor">The assessor that checks the value against the type of the declaration.</param>
    /// <param name="version">The XSD version.</param>
    /// <param name="reporter">The reporter.</param>
    /// <param name="deviations">The switches of the System.Xml.Schema compatibility mode.</param>
    /// <returns><see langword="true"/> when the use has no constraint, or when the constraint is valid.</returns>
    internal static bool Check(
        AttributeUse use,
        ISimpleValueAssessor assessor,
        XsdVersion version,
        XsdIssueReporter reporter,
        XsdSystemXmlSchemaDeviations deviations = XsdSystemXmlSchemaDeviations.None
    )
    {
        ArgumentNullException.ThrowIfNull(use);
        ArgumentNullException.ThrowIfNull(assessor);
        ArgumentNullException.ThrowIfNull(reporter);
        GuardVersion(version);

        // A use without an own constraint inherits the one of its declaration, which is checked with the declaration.
        var inherited = use.Declaration.ValueConstraint;
        if (
            use.ValueConstraint.Kind == inherited.Kind
            && string.Equals(use.ValueConstraint.Value, inherited.Value, StringComparison.Ordinal)
        )
        {
            return true;
        }

        return CheckAttributeValue(
            use.ValueConstraint,
            use.Declaration.TypeDefinition,
            use.Location,
            assessor,
            XsdRuleCodes.AuPropsCorrect,
            reporter,
            deviations
        );
    }

    private static void GuardVersion(XsdVersion version)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan((int)version, (int)XsdVersion.V10);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)version, (int)XsdVersion.V11);
    }

    // XSD 1.1 names the value check of an attribute 'Simple Default Valid'; XSD 1.0 states it in a-props-correct.
    private static DiagnosticCode AttributeRule(XsdVersion version) =>
        version == XsdVersion.V11 ? XsdRuleCodes.CosValidSimpleDefault : XsdRuleCodes.APropsCorrect;

    private static bool CheckAttributeValue(
        AttributeValueConstraint constraint,
        IXsdComponent type,
        DocumentLocation location,
        ISimpleValueAssessor assessor,
        DiagnosticCode rule,
        XsdIssueReporter reporter,
        XsdSystemXmlSchemaDeviations deviations
    ) =>
        constraint.Kind == AttributeValueConstraintKind.None
        || constraint.Value is null
        || CheckValue(type, constraint.Value, assessor, rule, location, reporter, deviations);

    private static bool CheckComplexType(
        ElementDeclaration element,
        ComplexTypeDefinition type,
        string value,
        ISimpleValueAssessor assessor,
        XsdVersion version,
        XsdIssueReporter reporter,
        XsdSystemXmlSchemaDeviations deviations
    )
    {
        switch (type.ContentKind)
        {
            case ComplexContentKind.Simple:
                return type.SimpleContentType is null
                    || (
                        !IsIdWithConstraint(type.SimpleContentType, element.Location, version, reporter)
                        && CheckValue(
                            type.SimpleContentType,
                            value,
                            assessor,
                            XsdRuleCodes.CosValidDefault,
                            element.Location,
                            reporter,
                            deviations
                        )
                    );
            case ComplexContentKind.Mixed
                when type.ContentParticle is null || ParticleRules.IsEmptiable(type.ContentParticle):
                return true;
            default:
                reporter.Report(
                    XsdRuleCodes.CosValidDefault,
                    element.Location,
                    "A value constraint needs a simple type, or a complex type with simple content or with mixed content that can be empty."
                );
                return false;
        }
    }

    // The type of the declaration, or the simple content of its complex type, is ID or derived from ID (Structures 3.2.6 and 3.3.6).
    private static bool IsIdWithConstraint(
        IXsdComponent type,
        DocumentLocation location,
        XsdVersion version,
        XsdIssueReporter reporter,
        bool attribute = false
    )
    {
        if (version == XsdVersion.V11)
        {
            return false;
        }

        var isId = type switch
        {
            SimpleTypeDefinition simple => IdAttributeUses.IsIdType(simple),
            // No other built-in type derives from ID.
            XsdBuiltInType builtIn => string.Equals(builtIn.Name.LocalName, "ID", StringComparison.Ordinal),
            _ => false,
        };
        if (!isId)
        {
            return false;
        }

        reporter.Report(
            attribute ? XsdRuleCodes.APropsCorrect : XsdRuleCodes.EPropsCorrect,
            location,
            "A declaration whose type is ID or derived from ID cannot have a default or fixed value."
        );
        return true;
    }

    private static bool CheckValue(
        IXsdComponent type,
        string value,
        ISimpleValueAssessor assessor,
        DiagnosticCode rule,
        DocumentLocation location,
        XsdIssueReporter reporter,
        XsdSystemXmlSchemaDeviations deviations
    )
    {
        if (assessor.Assess(type, value.AsSpan(), out _).IsValid && !RejectedByCompatibility(type, value, deviations))
        {
            return true;
        }

        reporter.Report(rule, location, "The default or fixed value is not valid for the type.");
        return false;
    }

    // Deviation from the standard (RejectListValueConstraintInEnumeration): System.Xml.Schema does not match a value with
    // several items, or any value of a list of a union type, against the enumerated values of a list type.
    private static bool RejectedByCompatibility(
        IXsdComponent type,
        string value,
        XsdSystemXmlSchemaDeviations deviations
    ) =>
        (deviations & XsdSystemXmlSchemaDeviations.RejectListValueConstraintInEnumeration) != 0
        && type is SimpleTypeDefinition definition
        && IsUnmatchedByBaseline(definition, value.AsSpan());

    // Whether System.Xml.Schema finds no enumerated value of a list type for the value: it has several items, or the items are of a
    // union type. Shared by the switches RejectListValueConstraintInEnumeration and RejectListValueInEnumeration.
    internal static bool IsUnmatchedByBaseline(SimpleTypeDefinition type, ReadOnlySpan<char> value)
    {
        if (type is not { Variety: DatatypeVariety.List, HasEnumeration: true } list)
        {
            return false;
        }

        if (list.ItemType is { Variety: DatatypeVariety.Union })
        {
            return true;
        }

        var items = 0;
        var inItem = false;
        for (var i = 0; i < value.Length; i++)
        {
            var space = value[i] is ' ' or '\t' or '\r' or '\n';
            if (!space && !inItem)
            {
                items++;
            }

            inItem = !space;
        }

        return items > 1;
    }
}
