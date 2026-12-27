namespace NetEvolve.Schemas.Xsd.Validation.Core;

using System;
using System.Threading;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.Xsd.Assertions.Facet;
using NetEvolve.Schemas.Xsd.Attributes.Declarations;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Elements;
using NetEvolve.Schemas.Xsd.IdentityConstraints.Evaluation;
using NetEvolve.Schemas.Xsd.SchemaDocuments;
using NetEvolve.Schemas.Xsd.SimpleTypes.Checks;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;
using NetEvolve.Schemas.Xsd.Validation.Annotations;

internal sealed partial class StreamingValidator
{
    // The value of an element with simple content is its coalesced character data. An empty element takes the default or
    // fixed value of its declaration, which is assessed like a given value and reported to the listeners as defaulted.
    private void EndSimpleContent(ElementFrame frame)
    {
        if (frame.ContentFailed || frame.SimpleType is null)
        {
            return;
        }

        var constraint = frame.Declaration?.ValueConstraint ?? default;
        var defaulted = !frame.HasText && constraint.Kind != ElementValueConstraintKind.None;
        var value = defaulted ? constraint.Value.AsSpan() : _text.AsSpan(0, _textLength);
        var valid = AssessValue(
            frame.SimpleType,
            value,
            frame.Location,
            frame.QName,
            false,
            out var member,
            !defaulted
        );
        if (
            valid
            && !defaulted
            && constraint.Kind == ElementValueConstraintKind.Fixed
            && !IsFixed(frame.SimpleType, value, constraint.Value)
        )
        {
            Invalid(
                frame,
                frame.TextLocation,
                ValidationRules.Elt,
                $"The value '{Shorten(value)}' of element {Display(frame.QName)} is not its fixed value '{constraint.Value}'.",
                "cvc-elt.5.2.2.2.2"
            );
            valid = false;
        }

        if (!valid)
        {
            frame.IsValid = false;
        }

        if (_onValue.Length > 0)
        {
            var info = new SimpleValueInfo(
                frame.Ordinal,
                value,
                frame.SimpleType,
                member,
                valid,
                defaulted,
                frame.Location,
                _depth > 1 ? _frames[_depth - 2].Ordinal : -1
            );
            for (var i = 0; i < _onValue.Length; i++)
            {
                _onValue[i].SimpleValue(info);
            }
        }
    }

    // An element with mixed content and a value constraint: without children and text it takes the value (cvc-elt.5.1), a fixed
    // value is compared lexically with the character data of an element without children (cvc-elt.5.2.2).
    private void EndMixedValue(ElementFrame frame)
    {
        var constraint = frame.Declaration?.ValueConstraint ?? default;
        if (constraint.Kind == ElementValueConstraintKind.None || frame.ContentFailed)
        {
            return;
        }

        if (frame.HasChild)
        {
            if (constraint.Kind == ElementValueConstraintKind.Fixed)
            {
                Invalid(
                    frame,
                    ValidationRules.Elt,
                    $"The element {Display(frame.QName)} has a fixed value, so it must not have child elements.",
                    "cvc-elt.5.2.2.1"
                );
            }

            return;
        }

        if (frame.HasText)
        {
            var text = _text.AsSpan(0, _textLength);
            if (constraint.Kind == ElementValueConstraintKind.Fixed && !IsEqual(text, constraint.Value))
            {
                Invalid(
                    frame,
                    ValidationRules.Elt,
                    $"The value '{Shorten(text)}' of element {Display(frame.QName)} is not its fixed value '{constraint.Value}'.",
                    "cvc-elt.5.2.2.2.1"
                );
            }

            return;
        }

        if (_onValue.Length > 0)
        {
            var info = new SimpleValueInfo(frame.Ordinal, constraint.Value.AsSpan(), null, -1, true, true);
            for (var i = 0; i < _onValue.Length; i++)
            {
                _onValue[i].SimpleValue(info);
            }
        }
    }

    // The datatype contract decides; a failure is reported by the rule of the failed facet and carries the datatype error.
    private bool AssessValue(
        IXsdComponent? type,
        ReadOnlySpan<char> value,
        DocumentLocation location,
        XPathQName name,
        bool isAttribute,
        out int memberIndex,
        bool resolve = true
    )
    {
        memberIndex = -1;
        if (type is null)
        {
            return true;
        }

        var result = _assessor.Assess(type, value, out memberIndex);
        if (result.IsValid)
        {
            // A default or fixed value of a declaration resolves against the schema document, whose declarations are not in scope here.
            if (
                resolve
                && !QNameResolution.Resolves(
                    type,
                    value,
                    AcceptXmlnsQNamePrefix ? new XmlnsBound(_scope) : _scope,
                    _assessor
                )
            )
            {
                Report(
                    ValidationRules.ResolveInstance,
                    location,
                    "The value '"
                        + Shorten(value)
                        + "' of "
                        + (isAttribute ? "attribute " : "element ")
                        + Display(name)
                        + " has a prefix that is not bound to a namespace.",
                    null
                );
                memberIndex = -1;
                return false;
            }

            if (resolve && QNameResolution.FailedFacet(type, value, _scope, _assessor) is { } failed)
            {
                Report(
                    ValidationRules.ForFacet(failed),
                    location,
                    $"The value '{Shorten(value)}' of {(isAttribute ? "attribute " : "element ")}{Display(name)} is not valid: {(failed == FacetKind.Enumeration ? "it is not in the enumeration of its type" : "its expanded name does not have the length that its type requires")}.",
                    null
                );
                memberIndex = -1;
                return false;
            }

            // Deviation from the standard (RejectListValueInEnumeration). A value of the schema document belongs to the other switch.
            if (resolve && RejectListValueInEnumeration && UnmatchedByBaseline(type, value, memberIndex))
            {
                Report(
                    ValidationRules.ForFacet(FacetKind.Enumeration),
                    location,
                    $"The value '{Shorten(value)}' of {(isAttribute ? "attribute " : "element ")}{Display(name)} is not valid: the compatibility baseline finds no list value in the enumeration of its type.",
                    null
                );
                memberIndex = -1;
                return false;
            }

            return CheckFacetAssertions(type, value, location);
        }

        Report(
            ValidationRules.ForFacet(result.FailedFacet),
            location,
            $"The value '{Shorten(value)}' of {(isAttribute ? "attribute " : "element ")}{Display(name)} is not valid: {result.Error}.",
            null
        );
        return false;
    }

    // ponytail: a union does not try a later member when this rejects the list member that the datatype contract chose.
    private static bool UnmatchedByBaseline(IXsdComponent type, ReadOnlySpan<char> value, int memberIndex)
    {
        if (TypedValues.SimpleTypeOf(type) is not SimpleTypeDefinition definition)
        {
            return false;
        }

        if (memberIndex >= 0 && definition.Variety == DatatypeVariety.Union)
        {
            definition = definition.MemberTypes[memberIndex];
        }

        return ValueConstraintCheck.IsUnmatchedByBaseline(definition, value);
    }

    // The assertion facets of the type, with the inherited ones, see the value bound to $value; the datatype contract does not know them (XSD 1.1).
    private bool CheckFacetAssertions(IXsdComponent type, ReadOnlySpan<char> value, DocumentLocation location)
    {
        if (
            _facetAssertions is null
            || TypedValues.SimpleTypeOf(type) is not SimpleTypeDefinition definition
            || !_facetAssertions.Reaches(definition)
        )
        {
            return true;
        }

        return FacetAssertionEvaluator.Check(
            _facetAssertions,
            definition,
            value.ToString(),
            _assessor,
            _facetContext ??= new XPathEvaluationContext
            {
                CancellationToken = _cancellationToken,
                WorkBudget = WorkBudget,
            },
            location,
            _reporter
        );
    }

    private bool SatisfiesFixed(IXsdComponent? type, AttributeValueConstraint constraint, ReadOnlySpan<char> value) =>
        constraint.Kind != AttributeValueConstraintKind.Fixed || IsFixed(type, value, constraint.Value);

    // The value equals the fixed value in the value space of the type; the same lexical form is equal without parsing.
    private bool IsFixed(IXsdComponent? type, ReadOnlySpan<char> value, string? fixedValue) =>
        IsEqual(value, fixedValue)
        || (
            type is not null
            && !IsUrType(type)
            && (_valueSpace ??= new ValueSpace(_assessor, _model.Schema.Version)).AreEqual(
                type,
                value,
                type,
                (fixedValue ?? string.Empty).AsSpan()
            )
        );

    private static bool IsEqual(ReadOnlySpan<char> value, string? expected) =>
        value.Equals((expected ?? string.Empty).AsSpan(), StringComparison.Ordinal);

    // anySimpleType and anyAtomicType keep the white space of their values, which the value space comparison would collapse.
    private static bool IsUrType(IXsdComponent type)
    {
        var name = type switch
        {
            XsdBuiltInType builtIn => builtIn.Name,
            SimpleTypeDefinition definition => definition.Name,
            _ => default,
        };
        return string.Equals(name.NamespaceName, SchemaGrammar.Namespace, StringComparison.Ordinal)
            && (
                string.Equals(name.LocalName, "anySimpleType", StringComparison.Ordinal)
                || string.Equals(name.LocalName, "anyAtomicType", StringComparison.Ordinal)
            );
    }

    private static string Shorten(ReadOnlySpan<char> value) =>
        value.Length <= MaxReportedValue ? value.ToString() : $"{value.Slice(0, MaxReportedValue).ToString()}...";

    // Switch AcceptQNameWithXmlnsPrefix: the baseline resolves the prefix xmlns, which Namespaces in XML leaves unbound.
    private sealed class XmlnsBound(INamespaceContext inner) : INamespaceContext
    {
        public bool TryResolvePrefix(ReadOnlySpan<char> prefix, out string? namespaceName)
        {
            if (prefix.SequenceEqual("xmlns".AsSpan()))
            {
                namespaceName = "http://www.w3.org/2000/xmlns/";
                return true;
            }

            return inner.TryResolvePrefix(prefix, out namespaceName);
        }
    }
}
