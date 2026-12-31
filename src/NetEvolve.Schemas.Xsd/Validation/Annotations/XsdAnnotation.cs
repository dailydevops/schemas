#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the annotated result and its annotations (design #146 DP-1, DP-18)

namespace NetEvolve.Schemas.Xsd;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Functions.QNames;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.SchemaDocuments;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;
using NetEvolve.Schemas.Xsd.Validation.Annotations;

/// <summary>
/// The annotation of one node: validity, type name, nilled state, and typed value (design #146 DP-18). It holds the source and the node,
/// not a copy of the record's data, because the typed value is not stored: it is derived from the text of the node when it is read, or, for an
/// empty element that took the default or fixed value of its declaration, from that value (design #146 DP-19).
/// <see langword="default"/> is safe and reads as not known, with empty names and no typed value.
/// </summary>
/// <remarks>
/// Limitations: the white space facet of a user-defined type is not applied. The schema error codes name the rules that the validator core reports
/// for the node; an issue that the ID, entity, identity constraint, or assertion checks report carries no code here.
/// </remarks>
public readonly struct XsdAnnotation : IEquatable<XsdAnnotation>
{
    private static readonly XsdTypeName AnyType = Schema("anyType");
    private static readonly XsdTypeName AnySimpleType = Schema("anySimpleType");
    private static readonly XsdTypeName Untyped = Schema("untyped");
    private static readonly XsdTypeName UntypedAtomic = Schema("untypedAtomic");

    private readonly AnnotationSource? _source;
    private readonly XmlNode _node;
    private readonly AnnotationRecord _record;

    internal XsdAnnotation(AnnotationSource source, XmlNode node, in AnnotationRecord record)
    {
        ArgumentNullException.ThrowIfNull(source);

        _source = source;
        _node = node;
        _record = record;
    }

    /// <summary>Gets the validity.</summary>
    public XsdValidity Validity => _record.Validity;

    /// <summary>
    /// Gets the type name as the data model requires it (XDM, construction from a PSVI): the name of the type for a valid node,
    /// <c>xs:anyType</c> for an invalid element and <c>xs:anySimpleType</c> for an invalid attribute, and <c>xs:untyped</c> and
    /// <c>xs:untypedAtomic</c> for a node that is not known.
    /// </summary>
    public XsdTypeName TypeName
    {
        get
        {
            if (_source is null)
            {
                return default;
            }

            return _record.Validity switch
            {
                XsdValidity.Valid => NameOf(_record.Type),
                XsdValidity.Invalid => _record.IsAttribute ? AnySimpleType : AnyType,
                _ => _record.IsAttribute ? UntypedAtomic : Untyped,
            };
        }
    }

    /// <summary>Gets a value indicating whether the element is nilled; only a valid element can be.</summary>
    public bool IsNilled => _record.IsNilled;

    /// <summary>
    /// Gets the kind of the typed value: the string value as <c>xs:untypedAtomic</c> for a node that is invalid or not known and for mixed
    /// content, empty for a nilled element and for empty content, the lexical mapping of the simple type for an attribute, a simple type,
    /// and simple content, and none for element-only content.
    /// </summary>
    public XsdTypedValueKind TypedValueKind
    {
        get
        {
            if (_source is null)
            {
                return XsdTypedValueKind.None;
            }

            if (_record.Validity != XsdValidity.Valid)
            {
                return XsdTypedValueKind.Untyped;
            }

            if (_record.IsNilled)
            {
                return XsdTypedValueKind.Empty;
            }

            return _record.IsAttribute ? XsdTypedValueKind.Atomic : KindOfElement(_record.Type);
        }
    }

    /// <summary>
    /// Gets the name of the member type that accepted the value when the type of the node is a union (XSD part 1, PSVI member type
    /// definition); <see langword="default"/> for every other type, for an invalid or not known node, and for a value that no member accepts. It is
    /// derived when it is read and allocates; nothing is stored for it during validation.
    /// </summary>
    public XsdTypeName MemberTypeName
    {
        get
        {
            var member = Member();
            return member is null ? default : NameOf(member);
        }
    }

    /// <summary>
    /// Gets the declaration of the node: an <see cref="IXsdElementDeclaration"/> for an element and an <see cref="IXsdAttributeDeclaration"/> for
    /// an attribute (XSD part 1, PSVI element and attribute declaration). It is <see langword="null"/> unless the validator ran at
    /// <see cref="XsdPsviLevel.Full"/>, and for a node without a declaration, such as one that a wildcard accepted.
    /// </summary>
    public IXsdSchemaComponent? Declaration => _source?.DeclarationOf(in _record) as IXsdSchemaComponent;

    /// <summary>
    /// Gets the member type definition that accepted the value when the type of the node is a union (XSD part 1, PSVI member type definition);
    /// <see langword="null"/> for every other type, for an invalid or not known node, for a value that no member accepts, and unless the
    /// validator ran at <see cref="XsdPsviLevel.Full"/>. It is derived when it is read and allocates; nothing is stored for it during validation.
    /// </summary>
    public IXsdSimpleTypeDefinition? MemberType => _source is { HasDeclarations: true } ? Member() : null;

    /// <summary>
    /// Gets the schema default (XSD part 1, PSVI schema default): the lexical value of the default or fixed value constraint of the declaration of
    /// the node, whether or not the node used it; <see langword="null"/> when the declaration has none, and unless the validator ran at
    /// <see cref="XsdPsviLevel.Full"/>. <see cref="DefaultedValue"/> tells the value that the node actually took.
    /// </summary>
    /// <remarks>Limitations: the value is the lexical form of the schema document, not its canonical form; for an attribute it is the constraint of the declaration, not the one of an attribute use that overrides it.</remarks>
    public string? SchemaDefault =>
        Declaration switch
        {
            IXsdElementDeclaration element => element.ValueConstraint.Value,
            IXsdAttributeDeclaration attribute => attribute.ValueConstraint.Value,
            _ => null,
        };

    /// <summary>
    /// Gets the schema error codes (XSD part 1, PSVI schema error code): the ids of the rules, such as <c>cvc-complex-type</c> (see
    /// <see cref="XsdRuleCodes"/>), that the node itself violated. A constraint that a child or an attribute violated is recorded on that
    /// node, not on this one. It is empty for a valid node, for a node that is not known, and unless the validator ran at
    /// <see cref="XsdPsviLevel.Full"/>.
    /// </summary>
    public IReadOnlyList<string> SchemaErrorCodes => _source?.DetailOf(in _record).ErrorCodes ?? [];

    /// <summary>
    /// Gets the validation context (XSD part 1, PSVI validation context): the element at which the assessment that covers the node began.
    /// It is the node itself for the root of the assessment. It is the empty node unless the validator ran at <see cref="XsdPsviLevel.Full"/>
    /// and for a node that is not known.
    /// </summary>
    public XmlNode ValidationContext => _source?.ContextOf(in _record) ?? default;

    /// <summary>
    /// Gets the schema information (XSD part 1, PSVI schema information): one entry per target namespace of the schema that assessed the
    /// node. It is empty unless the validator ran at <see cref="XsdPsviLevel.Full"/> and for a node that is not known. The list is built when
    /// it is first read; the annotation stores only a reference to the schema.
    /// </summary>
    public IReadOnlyList<IXsdSchemaInformation> SchemaInformation =>
        _source is { HasDeclarations: true } ? _source.SchemaInformation : [];

    /// <summary>Gets a value indicating whether the node took its value from the default or fixed value of its declaration: an empty element, or an attribute that the document did not specify.</summary>
    public bool IsDefaulted => _record.DefaultedValue is not null;

    /// <summary>Gets the default or fixed value that the node took, <see langword="null"/> when <see cref="IsDefaulted"/> is <see langword="false"/>.</summary>
    public string? DefaultedValue => _record.DefaultedValue;

    /// <summary>Gets the number of items of the typed value, zero for an empty typed value and for none; it reads the text of the node and allocates.</summary>
    public int TypedValueCount =>
        TypedValueKind switch
        {
            XsdTypedValueKind.Untyped => 1,
            XsdTypedValueKind.Atomic => AtomicValues().Count,
            _ => 0,
        };

    /// <summary>Gets the type that assessed the node, <see langword="null"/> when none did.</summary>
    internal IXsdComponent? TypeDefinition => _record.Type;

    /// <summary>Gets the data model type of the node, which is what the annotation slot of the XPath node adapter reads.</summary>
    internal XdmTypeId DataModelType
    {
        get
        {
            if (_record.Validity == XsdValidity.Valid)
            {
                return TypedValues.DataModelType(_record.Type!);
            }

            if (_record.Validity == XsdValidity.Invalid)
            {
                return _record.IsAttribute ? TypedValues.AnySimpleType : TypedValues.AnyType;
            }

            return _record.IsAttribute ? XdmTypeId.UntypedAtomic : XdmTypeId.Untyped;
        }
    }

    /// <summary>Copies the typed value.</summary>
    /// <param name="destination">The destination; items beyond its length are not written.</param>
    /// <returns>The number of items written.</returns>
    public int CopyTypedValue(Span<XdmItem> destination)
    {
        var kind = TypedValueKind;
        if (kind == XsdTypedValueKind.Untyped)
        {
            if (destination.Length == 0)
            {
                return 0;
            }

            destination[0] = XdmItem.FromUntypedAtomic(_node.StringValue);
            return 1;
        }

        if (kind != XsdTypedValueKind.Atomic)
        {
            return 0;
        }

        var items = AtomicValues();
        var written = Math.Min(items.Count, destination.Length);
        for (var i = 0; i < written; i++)
        {
            destination[i] = items[i];
        }

        return written;
    }

    /// <summary>Gets the complete typed value as a sequence: empty for a nilled element and for empty content, several items for a list type.</summary>
    /// <param name="values">The typed value, empty for element-only content, which has none.</param>
    internal void GetTypedValues(out XdmSequence values)
    {
        switch (TypedValueKind)
        {
            case XsdTypedValueKind.Untyped:
                values = XdmSequence.Create(XdmItem.FromUntypedAtomic(_node.StringValue));
                break;
            case XsdTypedValueKind.Atomic:
                var items = AtomicValues();
                values = items.Count == 1 ? XdmSequence.Create(items[0]) : XdmSequence.FromOwnedArray(items.ToArray());
                break;
            default:
                values = XdmSequence.Empty;
                break;
        }
    }

    /// <summary>Gets the typed value as one item, when it is exactly one atomic item.</summary>
    /// <param name="item">The item.</param>
    /// <returns><see langword="true"/> when the typed value is one atomic item.</returns>
    internal bool TryGetSingleItem(out XdmItem item)
    {
        if (TypedValueKind == XsdTypedValueKind.Atomic)
        {
            var items = AtomicValues();
            if (items.Count == 1)
            {
                item = items[0];
                return true;
            }
        }

        item = default;
        return false;
    }

    /// <inheritdoc />
    public bool Equals(XsdAnnotation other) => ReferenceEquals(_source, other._source) && _node == other._node;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is XsdAnnotation other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => _node.IsEmpty ? 0 : _node.GetHashCode();

    /// <summary>Determines whether two annotations are equal.</summary>
    /// <param name="left">The first annotation.</param>
    /// <param name="right">The second annotation.</param>
    /// <returns><see langword="true"/> when equal.</returns>
    public static bool operator ==(XsdAnnotation left, XsdAnnotation right) => left.Equals(right);

    /// <summary>Determines whether two annotations differ.</summary>
    /// <param name="left">The first annotation.</param>
    /// <param name="right">The second annotation.</param>
    /// <returns><see langword="true"/> when different.</returns>
    public static bool operator !=(XsdAnnotation left, XsdAnnotation right) => !left.Equals(right);

    [ThreadStatic]
    private static List<XdmItem>? t_items;

    // The member of a union type that accepts the text of the node, derived from the text; null for every other type and for no accepting member.
    private SimpleTypeDefinition? Member()
    {
        if (_source is null || _record.Validity != XsdValidity.Valid || _record.Type is null)
        {
            return null;
        }

        if (TypedValues.SimpleTypeOf(_record.Type) is not SimpleTypeDefinition { Variety: DatatypeVariety.Union } union)
        {
            return null;
        }

        _ = _source.Assessor.Assess(union, Text.AsSpan(), out var member);
        return member < 0 ? null : union.MemberTypes[member];
    }

    private static XsdTypeName Schema(string local) => new(SchemaGrammar.Namespace, local, false);

    private static XsdTypeName NameOf(IXsdComponent? type) =>
        type is { } named && named.Name != default
            ? new XsdTypeName(named.Name.NamespaceName, named.Name.LocalName, false)
            : XsdTypeName.ForAnonymous(type);

    // A complex type decides by its content type; xs:anyType is mixed; every other type is a simple type.
    private static XsdTypedValueKind KindOfElement(IXsdComponent? type) =>
        type switch
        {
            ComplexTypeDefinition { ContentKind: ComplexContentKind.Empty } => XsdTypedValueKind.Empty,
            ComplexTypeDefinition { ContentKind: ComplexContentKind.ElementOnly } => XsdTypedValueKind.None,
            ComplexTypeDefinition { ContentKind: ComplexContentKind.Simple } => XsdTypedValueKind.Atomic,
            ComplexTypeDefinition => XsdTypedValueKind.Untyped,
            _ => XsdTypedValueKind.Atomic,
        };

    // A valid empty element that took a default or fixed value has no text in the tree; the validator substituted the value in its own hook.
    // An invalid node keeps the untyped value of its text.
    private string Text => _record.DefaultedValue ?? _node.StringValue;

    // Every caller reads the list before the next call, so one list per thread serves all of them instead of one per read.
    private List<XdmItem> AtomicValues()
    {
        var items = t_items ??= new List<XdmItem>(1);
        items.Clear();
        var owner = _record.IsAttribute ? _node.Parent : _node;
        TypedValues.Append(
            TypedValues.SimpleTypeOf(_record.Type!),
            Text,
            _source!.Assessor,
            items,
            new ElementNamespaces(new XPathNode(owner)),
            _record.Validity == XsdValidity.Valid ? _source.UserTypes : null
        );
        return items;
    }

    // The namespaces in scope of the element, or of the owner of an attribute, resolve the prefix of a QName or NOTATION value.
    private sealed class ElementNamespaces(XPathNode element) : INamespaceContext
    {
        public bool TryResolvePrefix(ReadOnlySpan<char> prefix, out string? namespaceName)
        {
            var found = InScopeNamespaces.TryResolve(in element, prefix, out var resolved);
            namespaceName = found ? resolved : null;
            return found;
        }
    }
}
