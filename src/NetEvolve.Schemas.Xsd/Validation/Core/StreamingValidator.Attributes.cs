namespace NetEvolve.Schemas.Xsd.Validation.Core;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Attributes.Declarations;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.IdentityConstraints.Evaluation;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;

internal sealed partial class StreamingValidator
{
    /// <inheritdoc />
    public void Attribute(XmlName name, ReadOnlySpan<char> value)
    {
        if (_skip > 0)
        {
            for (var i = 0; i < _onContent.Length; i++)
            {
                _onContent[i].SkippedAttribute(name, value);
            }

            return;
        }

        if (_attributeCount == _attributes.Length)
        {
            Array.Resize(ref _attributes, _attributeCount * 2);
        }

        if (_attributeLength + value.Length > _attributeChars.Length)
        {
            Array.Resize(ref _attributeChars, Math.Max(256, (_attributeLength + value.Length) * 2));
        }

        value.CopyTo(_attributeChars.AsSpan(_attributeLength));
        _attributes[_attributeCount++] = new AttributeEntry(
            name,
            _attributeLength,
            value.Length,
            Here(_frames[_depth - 1].Location)
        );
        _attributeLength += value.Length;
    }

    /// <inheritdoc />
    public void EndAttributes()
    {
        if (_skip > 0)
        {
            return;
        }

        var frame = _frames[_depth - 1];
        if (_hints is not null)
        {
            ApplyHints(frame, _hints);
        }

        if (_inherited is not null)
        {
            EnterInherited(frame);
        }

        BeginContent(frame);
        if (_onStart.Length > 0)
        {
            var info = new ElementStartInfo(
                frame.Ordinal,
                frame.Name,
                frame.Location,
                frame.Declaration,
                frame.Type,
                _depth
            );
            for (var i = 0; i < _onStart.Length; i++)
            {
                _onStart[i].StartElement(info);
            }
        }

        FireNamespaces(frame);
        switch (frame.Content)
        {
            case FrameContent.Unassessed:
                AssessLaxAttributes(frame);
                break;
            case FrameContent.SimpleType:
                AssessSimpleTypeAttributes(frame);
                break;
            default:
                AssessAttributes(frame);
                break;
        }

        FireXsiAttributes(frame);
        if (_inherited is not null)
        {
            PublishInheritable(frame);
        }

        // The attributes of a nilled element are assessed against its type; from here on only its absent content counts.
        if (frame.IsNilled)
        {
            frame.Content = FrameContent.Nilled;
        }
    }

    // The declarations of the start tag are the ones the scope gained since the frame was pushed.
    private void FireNamespaces(ElementFrame frame)
    {
        for (var l = 0; l < _onContent.Length; l++)
        {
            for (var i = frame.NamespaceMark; i < _scope.Count; i++)
            {
                _onContent[l].NamespaceDeclaration(_scope.PrefixAt(i), _scope.UriAt(i));
            }

            _onContent[l].EndNamespaces();
        }
    }

    // The xsi attributes are attributes of the element too (an @* identity field selects them), but they are not assessed as such.
    private void FireXsiAttributes(ElementFrame frame)
    {
        if (_onXsiAttribute.Length == 0)
        {
            return;
        }

        for (var i = 0; i < _attributeCount; i++)
        {
            var entry = _attributes[i];
            if (!IsXsiControl(entry.Name, out _))
            {
                continue;
            }

            var info = new AttributeInfo(
                frame.Ordinal,
                entry.Name,
                frame.Location,
                null,
                ValueOf(entry),
                XsiAttributeType(entry.Name),
                true,
                false
            );
            for (var l = 0; l < _onXsiAttribute.Length; l++)
            {
                if (IgnoreXsiInIdentityFields && _onXsiAttribute[l] is IdentityConstraintListener)
                {
                    continue;
                }

                _onXsiAttribute[l].Attribute(info);
            }
        }
    }

    // The xsi attributes have the types of the XSI schema: xs:boolean for xsi:nil; the others are compared as strings.
    private XsdBuiltInType XsiAttributeType(XmlName name)
    {
        var wanted = Names.GetString(name.Local) == "nil" ? "boolean" : "string";
        var types = XsdBuiltInTypes.For(_model.Schema.Version);
        for (var i = 0; i < types.Count; i++)
        {
            if (types[i] is XsdBuiltInType t && t.Name.LocalName == wanted)
            {
                return t;
            }
        }

        throw new InvalidOperationException($"The built-in type '{wanted}' is not registered.");
    }

    // An element that is not assessed (no declaration) assesses an attribute only when a global declaration names it.
    private void AssessLaxAttributes(ElementFrame frame)
    {
        for (var i = 0; i < _attributeCount; i++)
        {
            var entry = _attributes[i];
            if (IsXsiControl(entry.Name, out var qname))
            {
                continue;
            }

            MarkAttribute(frame);
            AssessByDeclaration(frame, entry, qname, false);
        }
    }

    // A simple type has no attributes, except those of the schema instance namespace.
    private void AssessSimpleTypeAttributes(ElementFrame frame)
    {
        for (var i = 0; i < _attributeCount; i++)
        {
            var entry = _attributes[i];
            if (IsXsiControl(entry.Name, out var qname))
            {
                continue;
            }

            MarkAttribute(frame);
            Invalid(
                frame,
                entry.Location,
                ValidationRules.Type,
                $"The type of element {Display(frame.QName)} is a simple type, so it must not have the attribute {Display(qname)}.",
                "cvc-type.3.1.1"
            );
            FireAttribute(frame, entry, null, null, false, false);
        }
    }

    private void AssessAttributes(ElementFrame frame)
    {
        var complex = frame.Complex!;
        var uses = complex.AttributeUses;
        if (_seen.Length < uses.Count)
        {
            _seen = new bool[Math.Max(uses.Count, _seen.Length * 2)];
        }

        Array.Clear(_seen, 0, uses.Count);
        for (var i = 0; i < _attributeCount; i++)
        {
            var entry = _attributes[i];
            if (IsXsiControl(entry.Name, out var qname))
            {
                // An xsi attribute is control information and is not assessed, but it satisfies a use of the implicit declaration.
                var xsiUse = FindUse(uses, qname);
                if (xsiUse >= 0)
                {
                    _seen[xsiUse] = true;
                }

                continue;
            }

            MarkAttribute(frame);
            var index = FindUse(uses, qname);
            if (index >= 0)
            {
                _seen[index] = true;
                AssessDeclared(frame, entry, qname, uses[index].Declaration, uses[index].ValueConstraint);
            }
            else
            {
                AssessByWildcard(frame, entry, qname, complex.AttributeWildcard);
            }
        }

        for (var u = 0; u < uses.Count; u++)
        {
            if (_seen[u])
            {
                continue;
            }

            if (uses[u].Required)
            {
                Invalid(
                    frame,
                    ValidationRules.ComplexType,
                    $"The required attribute {Display(uses[u].Name)} is missing on element {Display(frame.QName)}.",
                    "cvc-complex-type.4"
                );
            }
            else if (
                uses[u].ValueConstraint.Kind != AttributeValueConstraintKind.None
                && !string.Equals(uses[u].Name.NamespaceName, XsiNamespace, StringComparison.Ordinal)
            )
            {
                // The default of an xsi attribute is ignored: it would take part in the processing of the instance.
                ApplyDefault(frame, uses[u]);
            }
        }
    }

    private void AssessByWildcard(ElementFrame frame, AttributeEntry entry, XPathQName qname, IWildcard? wildcard)
    {
        if (wildcard is null)
        {
            Invalid(
                frame,
                entry.Location,
                ValidationRules.ComplexType,
                $"The attribute {Display(qname)} is not allowed on element {Display(frame.QName)}.",
                "cvc-complex-type.3.2.1"
            );
            FireAttribute(frame, entry, null, null, false, false);
        }
        else if (!wildcard.Allows(qname))
        {
            Invalid(
                frame,
                entry.Location,
                ValidationRules.WildcardNamespace,
                "The attribute "
                    + Display(qname)
                    + " of element "
                    + Display(frame.QName)
                    + " is not in a namespace that the attribute wildcard allows.",
                "cvc-wildcard-namespace"
            );
            FireAttribute(frame, entry, null, null, false, false);
        }
        else if (wildcard.ProcessContents == XsdProcessContents.Skip)
        {
            FireAttribute(frame, entry, null, null, true, false);
        }
        else
        {
            AssessByDeclaration(frame, entry, qname, wildcard.ProcessContents == XsdProcessContents.Strict);
        }
    }

    // The global attribute declaration of the name assesses the value; without one, strict is an error and lax is not assessed.
    private void AssessByDeclaration(ElementFrame frame, AttributeEntry entry, XPathQName qname, bool strict)
    {
        if (
            !_model.Schema.TryGet(XsdComponentKind.AttributeDeclaration, qname, out var component)
            || component is not AttributeDeclaration declaration
        )
        {
            if (strict)
            {
                Invalid(
                    frame,
                    entry.Location,
                    ValidationRules.Wildcard,
                    "The attribute wildcard of element "
                        + Display(frame.QName)
                        + " is strict, but no declaration was found for the attribute "
                        + Display(qname)
                        + ".",
                    "cvc-wildcard.2"
                );
            }

            FireAttribute(frame, entry, null, null, !strict, false);
            return;
        }

        AssessDeclared(frame, entry, qname, declaration, declaration.ValueConstraint);
    }

    // The value must be valid for the type of the declaration and equal to a fixed value.
    private void AssessDeclared(
        ElementFrame frame,
        AttributeEntry entry,
        XPathQName qname,
        AttributeDeclaration declaration,
        AttributeValueConstraint constraint
    )
    {
        var value = ValueOf(entry);
        var valid = AssessValue(declaration.TypeDefinition, value, entry.Location, qname, true, out _);
        if (declaration.TypeDefinition is SimpleTypeDefinition { AbsentTypeName: var absent } && absent != default)
        {
            Report(
                ValidationRules.Type,
                entry.Location,
                $"The type of attribute {Display(qname)} depends on the type {Display(absent)}, which is not declared.",
                "cvc-type.1"
            );
            valid = false;
        }

        if (valid && !SatisfiesFixed(declaration.TypeDefinition, constraint, value))
        {
            Report(
                ValidationRules.Au,
                entry.Location,
                $"The value '{Shorten(value)}' of attribute {Display(qname)} is not its fixed value.",
                null
            );
            valid = false;
        }

        if (!valid)
        {
            frame.IsValid = false;
        }

        FireAttribute(frame, entry, declaration, declaration.TypeDefinition, valid, false);
    }

    private void ApplyDefault(ElementFrame frame, AttributeUse use)
    {
        if (_onAttribute.Length == 0)
        {
            return;
        }

        var declaration = use.Declaration;
        var name = Names.Intern(
            ReadOnlySpan<char>.Empty,
            declaration.Name.LocalName.AsSpan(),
            declaration.Name.NamespaceName.AsSpan()
        );
        var value = (use.ValueConstraint.Value ?? string.Empty).AsSpan();
        var info = new AttributeInfo(
            frame.Ordinal,
            name,
            frame.Location,
            declaration,
            value,
            declaration.TypeDefinition,
            true,
            true,
            frame.ContextOrdinal
        );
        for (var i = 0; i < _onAttribute.Length; i++)
        {
            _onAttribute[i].Attribute(info);
        }
    }

    private void FireAttribute(
        ElementFrame frame,
        AttributeEntry entry,
        IXsdComponent? declaration,
        IXsdComponent? type,
        bool valid,
        bool defaulted
    )
    {
        if (_onAttribute.Length == 0)
        {
            return;
        }

        var info = new AttributeInfo(
            frame.Ordinal,
            entry.Name,
            frame.Location,
            declaration,
            ValueOf(entry),
            type,
            valid,
            defaulted,
            frame.ContextOrdinal,
            type is not null ? TakeAttributeCodes(frame) : null
        );
        for (var i = 0; i < _onAttribute.Length; i++)
        {
            _onAttribute[i].Attribute(info);
        }
    }

    // The codes that are reported between the mark and the end of the assessment of one attribute belong to that attribute, not to its element.
    private static void MarkAttribute(ElementFrame frame) => frame.AttributeMark = frame.ErrorCodes?.Count ?? 0;

    private string[]? TakeAttributeCodes(ElementFrame frame)
    {
        if (!RecordSchemaErrors || frame.ErrorCodes is not { } codes || codes.Count <= frame.AttributeMark)
        {
            return null;
        }

        var taken = codes.GetRange(frame.AttributeMark, codes.Count - frame.AttributeMark).ToArray();
        codes.RemoveRange(frame.AttributeMark, codes.Count - frame.AttributeMark);
        return taken;
    }

    private ReadOnlySpan<char> ValueOf(AttributeEntry entry) => _attributeChars.AsSpan(entry.Start, entry.Length);

    // The attributes of the schema instance namespace that control assessment itself are not assessed as attributes: xsi:type and
    // xsi:nil are decided in BeginContent, the schema location hints are read by SchemaLocationHints.
    private bool IsXsiControl(XmlName name, out XPathQName qname)
    {
        qname = new XPathQName(Names.GetString(name.NamespaceUri), Names.GetString(name.Local));
        return name.NamespaceUri.Value != 0
            && string.Equals(qname.NamespaceName, XsiNamespace, StringComparison.Ordinal)
            && qname.LocalName is "type" or "nil" or "schemaLocation" or "noNamespaceSchemaLocation";
    }

    private static int FindUse(IReadOnlyList<AttributeUse> uses, XPathQName name)
    {
        for (var i = 0; i < uses.Count; i++)
        {
            if (uses[i].Name.Equals(name))
            {
                return i;
            }
        }

        return -1;
    }
}
