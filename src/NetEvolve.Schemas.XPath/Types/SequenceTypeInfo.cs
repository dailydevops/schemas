namespace NetEvolve.Schemas.XPath.Types;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A sequence type as the signature of a function item holds it: enough to decide whether one sequence type is a subtype of another
/// (XPath 3.0, 2.5.5.2), and the conversion that applies to a value of the type (XPath 3.0, 3.1.5.2, function conversion rules).
/// Immutable.
/// </summary>
/// <remarks>
/// Limitations: a record test is closed (it lists every field and has no optional field or extension marker); a kind test is compared by its kind and its names as written, so two element tests that name the same expanded name through
/// different prefixes are not subtypes of each other; the numeric pseudo type of a built-in parameter is the union of the three primitive numeric types; an enumeration type or a typed record test as the key type of a map test is described as <c>item()</c>.
/// </remarks>
internal sealed partial class SequenceTypeInfo
{
    private static readonly XdmTypeId AnyAtomic = XdmTypes.Get("anyAtomicType");

    private static readonly SequenceTypeInfo ArrayPosition = FromParameter(
        new XPathParameterType(XPathItemType.Integer, Occurrence.ExactlyOne)
    );

    private static readonly SequenceTypeInfo MapKey = FromParameter(
        new XPathParameterType(XPathItemType.AnyAtomic, Occurrence.ExactlyOne)
    );

    // The keys of map(*) and of a record.
    private static readonly SequenceTypeInfo[] AnyMapKeys = [MapKey];

    private static readonly SequenceTypeInfo[] StringKeys =
    [
        new(
            ItemKind.Atomic,
            XdmTypeId.XsString,
            null,
            null,
            Occurrence.ExactlyOne,
            false,
            new XPathParameterType(XPathItemType.String, Occurrence.ExactlyOne)
        ),
    ];

    // The alternatives of the key type of a typed map test; null for every other type.
    private readonly SequenceTypeInfo[]? _keys;

    // The listed strings of an enumeration type and the alternatives of a choice item type; null for every other type.
    private readonly string[]? _strings;
    private readonly SequenceTypeInfo[]? _alternatives;

    // The fields of a record test, in the order written; null for every other type.
    private readonly RecordField[]? _fields;

    // The names and the content of an element, attribute, or document test, so that one test can be compared with another; null for every other type.
    private readonly NodeDetail? _detail;

    private readonly ItemKind _kind;
    private readonly XdmTypeId _atomic;
    private readonly string? _node;
    private readonly bool _emptySequence;

    // The value type of a map test or the member type of an array test; null for map(*) and array(*) and for any other type.
    private readonly SequenceTypeInfo? _memberType;

    // The labeled record type of a labeled record test; null for every other type.
    private readonly LabeledRecordType? _labeled;

    // The key constraint of a JNode test: null for every other type, and for jnode() and jnode(*) (any key, or none).
    private readonly JNodeKey? _jnodeKey;

    private SequenceTypeInfo(
        ItemKind kind,
        XdmTypeId atomic,
        string? node,
        FunctionSignature? function,
        Occurrence occurrence,
        bool emptySequence,
        XPathParameterType conversion,
        SequenceTypeInfo? memberType = null,
        LabeledRecordType? labeled = null,
        JNodeKey? jnodeKey = null,
        SequenceTypeInfo[]? keys = null,
        string[]? strings = null,
        SequenceTypeInfo[]? alternatives = null,
        RecordField[]? fields = null,
        NodeDetail? detail = null
    )
    {
        _fields = fields;
        _detail = detail;
        _keys = keys;
        _strings = strings;
        _alternatives = alternatives;
        _jnodeKey = jnodeKey;
        _memberType = memberType;
        _labeled = labeled;
        _kind = kind;
        _atomic = atomic;
        _node = node;
        Function = function;
        Occurrence = occurrence;
        _emptySequence = emptySequence;
        Conversion = conversion;
    }

    /// <summary>Gets <c>item()*</c>: the type of a parameter or result that declares no type.</summary>
    public static SequenceTypeInfo AnyItems { get; } =
        new(
            ItemKind.Any,
            default,
            null,
            null,
            Occurrence.ZeroOrMore,
            emptySequence: false,
            new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrMore)
        );

    /// <summary>Gets the type of a node parameter of a built-in function: <c>node()</c> that accepts XNodes only, so it equals <c>xnode()</c> as well.</summary>
    /// <param name="occurrence">The occurrence indicator.</param>
    /// <returns>The type.</returns>
    public static SequenceTypeInfo BuiltInNodes(Occurrence occurrence) =>
        FromParameter(new XPathParameterType(XPathItemType.Node, occurrence));

    /// <summary>Gets the type of exactly one instance of a labeled record type, the result type of its constructor function.</summary>
    /// <param name="record">The record type.</param>
    /// <returns>The type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="record"/> is <see langword="null"/>.</exception>
    internal static SequenceTypeInfo OfLabeledRecord(LabeledRecordType record)
    {
        ArgumentNullException.ThrowIfNull(record);

        return new(
            ItemKind.Labeled,
            default,
            null,
            null,
            Occurrence.ExactlyOne,
            false,
            new XPathParameterType(XPathItemType.Item, Occurrence.ExactlyOne),
            labeled: record
        );
    }

    /// <summary>Gets the signature of a typed function test, <see langword="null"/> for <c>function(*)</c> and for a type that is not a function test.</summary>
    public FunctionSignature? Function { get; }

    /// <summary>Gets the occurrence indicator.</summary>
    public Occurrence Occurrence { get; }

    /// <summary>Gets the conversion that applies to a value of the type.</summary>
    public XPathParameterType Conversion { get; }

    /// <summary>Binds a sequence type.</summary>
    /// <param name="syntax">The syntax of the sequence type.</param>
    /// <param name="context">The static context that resolves prefixes.</param>
    /// <returns>The type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="syntax"/> or <paramref name="context"/> is <see langword="null"/>.</exception>
    /// <exception cref="NetEvolve.Schemas.XPath.Errors.XPathException">A prefix is not bound (XPST0081) or a type name is not a built-in type (XPST0051).</exception>
    public static SequenceTypeInfo Bind(SequenceType syntax, XPathStaticContext context)
    {
        ArgumentNullException.ThrowIfNull(syntax);
        ArgumentNullException.ThrowIfNull(context);

        // The conversion binds, and so validates, the item type first.
        var conversion = XPathParameterType.FromSequenceType(syntax, context);
        if (syntax.ItemType is null)
        {
            return new(ItemKind.Any, default, null, null, Occurrence.ZeroOrOne, emptySequence: true, conversion);
        }

        var item = syntax.ItemType;
        while (item is ParenthesizedItemType parenthesized)
        {
            item = parenthesized.Inner;
        }

        // XPath 4.0: xs:error has no value, so xs:error? and xs:error* are empty-sequence(), and xs:error and xs:error+ have no value at all.
        if (ItemTypeMatcher.IsErrorType(item, context))
        {
            return syntax.Occurrence is Occurrence.ZeroOrOne or Occurrence.ZeroOrMore
                ? new(ItemKind.Any, default, null, null, Occurrence.ZeroOrOne, emptySequence: true, conversion)
                : new(ItemKind.Never, default, null, null, syntax.Occurrence, false, conversion);
        }

        item = NamedItemTypes.Expand(item, context, out context)!;

        if (LabeledRecordTypes.TryResolve(item, context, out var labeled))
        {
            return new(ItemKind.Labeled, default, null, null, syntax.Occurrence, false, conversion, labeled: labeled);
        }

        switch (item)
        {
            case AtomicType atomic:
                var bound = ItemTypeMatcher.Bind(atomic, context);
                return bound.IsNumeric
                    ? new(ItemKind.Numeric, default, null, null, syntax.Occurrence, false, conversion)
                    : new(ItemKind.Atomic, bound.Type, null, null, syntax.Occurrence, false, conversion);
            case KindItemType kind:
                return new(
                    ItemKind.Node,
                    default,
                    NodeKey(kind.Test),
                    null,
                    syntax.Occurrence,
                    false,
                    conversion,
                    detail: DetailOf(kind.Test)
                );
            case JNodeType jnode:
                return new(
                    ItemKind.JNode,
                    default,
                    null,
                    null,
                    syntax.Occurrence,
                    false,
                    conversion,
                    jnode.ValueType is null ? null : Bind(jnode.ValueType, context),
                    null,
                    JNodeKey.Create(jnode, context)
                );
            case EnumerationType enumeration:
                var strings = new string[enumeration.Values.Count];
                for (var i = 0; i < strings.Length; i++)
                {
                    strings[i] = enumeration.Values[i];
                }

                return new(
                    ItemKind.Enumeration,
                    default,
                    null,
                    null,
                    syntax.Occurrence,
                    false,
                    conversion,
                    strings: strings
                );
            case ChoiceItemType choiceType:
                var alternatives = new SequenceTypeInfo[choiceType.Alternatives.Count];
                for (var i = 0; i < alternatives.Length; i++)
                {
                    alternatives[i] = Bind(
                        new SequenceType(
                            choiceType.Alternatives[i].Location,
                            choiceType.Alternatives[i],
                            Occurrence.ExactlyOne
                        ),
                        context
                    );
                }

                return new(
                    ItemKind.Choice,
                    default,
                    null,
                    null,
                    syntax.Occurrence,
                    false,
                    conversion,
                    alternatives: alternatives
                );
            case AnyFunctionTest:
                return new(ItemKind.Function, default, null, null, syntax.Occurrence, false, conversion);
            case TypedFunctionTest typed:
                var parameters = new SequenceTypeInfo[typed.ParameterTypes.Count];
                for (var i = 0; i < parameters.Length; i++)
                {
                    parameters[i] = Bind(typed.ParameterTypes[i], context);
                }

                var result = Bind(typed.ReturnType, context);
                var signature =
                    context.Version >= XPathVersion.V40
                        ? new QualifiedFunctionSignature(parameters, result, invariantParameters: true)
                        : new FunctionSignature(parameters, result);
                return new(ItemKind.Function, default, null, signature, syntax.Occurrence, false, conversion);
            case AnyMapTest:
                return new(ItemKind.Map, default, null, null, syntax.Occurrence, false, conversion);
            case TypedMapTest map:
                NamedItemTypes.CheckMapKey(map, context);
                var keys = new List<SequenceTypeInfo>();
                AddKeyTypes(map.KeyType, context, keys);
                return new(
                    ItemKind.Map,
                    default,
                    null,
                    null,
                    syntax.Occurrence,
                    false,
                    conversion,
                    Bind(map.ValueType, context),
                    keys: [.. keys]
                );
            case AnyRecordTest:
                return new(ItemKind.AnyRecord, default, null, null, syntax.Occurrence, false, conversion);
            case TypedRecordTest record:
                var fields = new RecordField[record.Fields.Count];
                for (var i = 0; i < fields.Length; i++)
                {
                    var field = record.Fields[i];
                    fields[i] = new(field.Name, field.Type is null ? AnyItems : Bind(field.Type, context));
                }

                return new(ItemKind.Record, default, null, null, syntax.Occurrence, false, conversion, fields: fields);
            case AnyArrayTest:
                return new(ItemKind.Array, default, null, null, syntax.Occurrence, false, conversion);
            case TypedArrayTest array:
                return new(
                    ItemKind.Array,
                    default,
                    null,
                    null,
                    syntax.Occurrence,
                    false,
                    conversion,
                    Bind(array.MemberType, context)
                );
            default:
                return new(ItemKind.Any, default, null, null, syntax.Occurrence, false, conversion);
        }
    }

    // The alternatives of the key type of a map test: a choice is flattened, any other item type is its only alternative.
    private static void AddKeyTypes(ItemType item, XPathStaticContext context, List<SequenceTypeInfo> keys)
    {
        while (item is ParenthesizedItemType parenthesized)
        {
            item = parenthesized.Inner;
        }

        item = NamedItemTypes.Expand(item, context, out context)!;
        if (item is ChoiceItemType choice)
        {
            foreach (var alternative in choice.Alternatives)
            {
                AddKeyTypes(alternative, context, keys);
            }

            return;
        }

        keys.Add(Bind(new SequenceType(item.Location, item, Occurrence.ExactlyOne), context));
    }

    // Keys are atomic values, so item() and xs:anyAtomicType admit every key type; otherwise each alternative of the key type
    // has to be a subtype of one of the required alternatives.
    private static bool KeysAreSubtype(SequenceTypeInfo[] keys, SequenceTypeInfo[] required) =>
        Array.Exists(required, static other =>
            other._kind == ItemKind.Any || (other._kind == ItemKind.Atomic && other._atomic == AnyAtomic)
        ) || Array.TrueForAll(keys, key => Array.Exists(required, key.ItemIsSubtype));

    /// <summary>Describes the declared type of a parameter of a built-in function.</summary>
    /// <param name="parameter">The declared type.</param>
    /// <returns>The type; a parameter that a kind test constrains is described as <c>item()*</c>.</returns>
    public static SequenceTypeInfo FromParameter(XPathParameterType parameter)
    {
        if (parameter.Matcher is not null)
        {
            return new(ItemKind.Any, default, null, null, Occurrence.ZeroOrMore, false, parameter);
        }

        var occurrence = parameter.Occurrence;
        return parameter.ItemType switch
        {
            XPathItemType.Item => new(ItemKind.Any, default, null, null, occurrence, false, parameter),
            // Statically an XNode (see BuiltInNodeKey): under the static typing feature a JNode operand is rejected, although evaluation would coerce it.
            XPathItemType.Node => new(ItemKind.Node, default, BuiltInNodeKey, null, occurrence, false, parameter),
            XPathItemType.AnyAtomic => new(ItemKind.Atomic, AnyAtomic, null, null, occurrence, false, parameter),
            XPathItemType.Numeric => new(ItemKind.Numeric, default, null, null, occurrence, false, parameter),
            _ when parameter.AtomicTypeId.Value > 0 => new(
                ItemKind.Atomic,
                parameter.AtomicTypeId,
                null,
                null,
                occurrence,
                false,
                parameter
            ),
            _ => new(ItemKind.Any, default, null, null, occurrence, false, parameter),
        };
    }

    /// <summary>Determines whether every value of this type is also a value of another type.</summary>
    /// <param name="other">The other type.</param>
    /// <returns><see langword="true"/> when this type is a subtype of <paramref name="other"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="other"/> is <see langword="null"/>.</exception>
    public bool IsSubtypeOf(SequenceTypeInfo other)
    {
        ArgumentNullException.ThrowIfNull(other);

        // XPath 4.0: no value belongs to xs:error, so it is a subtype of every sequence type, the empty sequence included.
        if (_kind == ItemKind.Never)
        {
            return true;
        }

        if (_emptySequence)
        {
            return other._emptySequence || other.Occurrence is Occurrence.ZeroOrOne or Occurrence.ZeroOrMore;
        }

        return !other._emptySequence && OccurrenceIsSubtype(Occurrence, other.Occurrence) && ItemIsSubtype(other);
    }

    private static bool OccurrenceIsSubtype(Occurrence sub, Occurrence super) =>
        super == Occurrence.ZeroOrMore
        || sub == super
        || (super == Occurrence.ZeroOrOne && sub == Occurrence.ExactlyOne)
        || (super == Occurrence.OneOrMore && sub == Occurrence.ExactlyOne);

    private bool ItemIsSubtype(SequenceTypeInfo other)
    {
        if (other._kind == ItemKind.Any)
        {
            return true;
        }

        // A choice is a subtype when every alternative is; any other type is a subtype of a choice when it is a subtype of one alternative.
        if (_kind == ItemKind.Choice)
        {
            return Array.TrueForAll(_alternatives!, alternative => alternative.ItemIsSubtype(other));
        }

        if (other._kind == ItemKind.Choice && _kind != ItemKind.Never)
        {
            // A type that is no subtype of one alternative can still be covered by all of them together: split it into the parts that are
            // (item() into node(), xs:anyAtomicType, and function(*); node() into xnode() and jnode(); a name union into its names).
            return Array.Exists(other._alternatives!, alternative => ItemIsSubtype(alternative))
                || PartsAreSubtype(other);
        }

        switch (_kind)
        {
            case ItemKind.Never:
                // No value belongs to the type, so it is a subtype of every type.
                return true;
            case ItemKind.Enumeration:
                // enum(A) is a subtype of enum(B) when A is a subset of B, and of xs:string and its base types.
                return other._kind switch
                {
                    ItemKind.Enumeration => Array.TrueForAll(_strings!, value =>
                        Array.Exists(other._strings!, listed => string.Equals(value, listed, StringComparison.Ordinal))
                    ),
                    ItemKind.Atomic => XdmTypes.IsDerivedFrom(XdmTypeId.XsString, other._atomic),
                    _ => false,
                };
            case ItemKind.Atomic:
                return other._kind switch
                {
                    ItemKind.Atomic => XdmTypes.IsDerivedFrom(_atomic, other._atomic),
                    ItemKind.Numeric => IsNumeric(_atomic),
                    _ => false,
                };
            case ItemKind.Numeric:
                return other._kind == ItemKind.Numeric
                    || (other._kind == ItemKind.Atomic && other._atomic == AnyAtomic);
            case ItemKind.Node:
                return other._kind == ItemKind.Node
                    && (
                        _detail is not null && other._detail is not null && _detail.Kind == other._detail.Kind
                            ? _detail.IsSubtypeOf(other._detail)
                            : NodeIsSubtype(_node, other._node)
                    );
            case ItemKind.JNode:
                // jnode(C, T) <= jnode(*, T) <= jnode(), jnode(()) <= jnode(*), and every JNode is a node() (XPath 4.0, Subtyping JNodes).
                return other._kind switch
                {
                    ItemKind.Node => other._node is null,
                    ItemKind.JNode => JNodeKey.IsSubtype(_jnodeKey, other._jnodeKey)
                        && (other._memberType is null || (_memberType ?? AnyItems).IsSubtypeOf(other._memberType)),
                    _ => false,
                };
            case ItemKind.Function:
                return other._kind == ItemKind.Function
                    && (other.Function is null || (Function is not null && Function.IsSubtypeOf(other.Function)));
            case ItemKind.Map:
                // map(K, V) is a subtype of map(K2, V2) when K is derived from K2 and V is a subtype of V2; map(*) is map(xs:anyAtomicType, item()*).
                // As a function it is function(xs:anyAtomicType) as V? (XPath 3.1, 2.5.6.2).
                return other._kind switch
                {
                    ItemKind.Map => other._memberType is null
                        || KeysAreSubtype(_keys ?? AnyMapKeys, other._keys!)
                            && (_memberType ?? AnyItems).IsSubtypeOf(other._memberType),
                    ItemKind.Function => other.Function is null || AsFunction().IsSubtypeOf(other.Function),
                    _ => false,
                };
            case ItemKind.Array:
                // array(X) is a subtype of array(Y) when X is a subtype of Y, and as a function it is function(xs:integer) as X.
                return other._kind switch
                {
                    ItemKind.Array => other._memberType is null
                        || (_memberType ?? AnyItems).IsSubtypeOf(other._memberType),
                    ItemKind.Function => other.Function is null || AsFunction().IsSubtypeOf(other.Function),
                    _ => false,
                };
            case ItemKind.Record:
                // A record test is a subtype of another when both list the same fields and each field type is a subtype (records are not extensible),
                // of record(*), of a map test that admits xs:string keys and every field value, and of a function test that a map lookup satisfies.
                return other._kind switch
                {
                    ItemKind.Record => RecordIsSubtype(other),
                    ItemKind.AnyRecord => true,
                    ItemKind.Map => other._memberType is null
                        || (KeysAreSubtype(StringKeys, other._keys!) && FieldsAreSubtype(other._memberType)),
                    ItemKind.Function => other.Function is null || RecordIsSubtypeOfFunction(other.Function),
                    _ => false,
                };
            case ItemKind.Labeled:
                // A labeled record type is a subtype of another one only through extends, and of record(*), which is a map(xs:string, item()*).
                return other._kind switch
                {
                    ItemKind.Labeled => _labeled!.IsSubtypeOf(other._labeled!),
                    ItemKind.AnyRecord => true,
                    ItemKind.Map => IsAnyStringMap(other),
                    ItemKind.Function => other.Function is null,
                    _ => false,
                };
            case ItemKind.AnyRecord:
                return other._kind switch
                {
                    ItemKind.AnyRecord => true,
                    ItemKind.Map => IsAnyStringMap(other),
                    ItemKind.Function => other.Function is null,
                    _ => false,
                };
            default:
                return false;
        }
    }

    // Every field value is a subtype of the value type of a map test.
    private bool FieldsAreSubtype(SequenceTypeInfo value)
    {
        foreach (var field in _fields!)
        {
            if (!field.Type.IsSubtypeOf(value))
            {
                return false;
            }
        }

        return true;
    }

    private bool RecordIsSubtype(SequenceTypeInfo other)
    {
        if (_fields!.Length != other._fields!.Length)
        {
            return false;
        }

        foreach (var required in other._fields)
        {
            var found = false;
            foreach (var field in _fields)
            {
                if (string.Equals(field.Name, required.Name, StringComparison.Ordinal))
                {
                    found = field.Type.IsSubtypeOf(required.Type);
                    break;
                }
            }

            if (!found)
            {
                return false;
            }
        }

        return true;
    }

    // As a function, a record is function(xs:anyAtomicType) as V? for the value type V of each field, so every field has to satisfy the test.
    private bool RecordIsSubtypeOfFunction(FunctionSignature test)
    {
        if (_fields!.Length == 0)
        {
            return new FunctionSignature([MapKey], AnyItems).IsSubtypeOf(test);
        }

        foreach (var field in _fields)
        {
            var value = field.Type;
            var result = value.Occurrence switch
            {
                Occurrence.ExactlyOne => value.WithOccurrence(Occurrence.ZeroOrOne),
                Occurrence.OneOrMore => value.WithOccurrence(Occurrence.ZeroOrMore),
                _ => value,
            };
            if (!new FunctionSignature([MapKey], result).IsSubtypeOf(test))
            {
                return false;
            }
        }

        return true;
    }

    // The parts of a type that is a union of simpler types; null when it has none. The parts are not overlapping types of the same kind,
    // so a type is a subtype of a choice when every part is (XPath 4.0, Subtyping Item Types).
    private SequenceTypeInfo[]? Parts()
    {
        switch (_kind)
        {
            case ItemKind.Any:
                return
                [
                    Part(ItemKind.Node, null),
                    Part(ItemKind.Atomic, null, AnyAtomic),
                    Part(ItemKind.Function, null),
                ];
            case ItemKind.Node when _node is null:
                return [Part(ItemKind.Node, XNodeKey), Part(ItemKind.JNode, null)];
            case ItemKind.Node when string.Equals(_node, XNodeKey, StringComparison.Ordinal):
                return
                [
                    Part(ItemKind.Node, $"element(*,*)", NodeDetail.Of("element", null, "*", null)),
                    Part(ItemKind.Node, $"attribute(*,*)", NodeDetail.Of("attribute", null, "*", null)),
                    Part(ItemKind.Node, $"{nameof(TextTest)}()"),
                    Part(ItemKind.Node, $"{nameof(CommentTest)}()"),
                    Part(ItemKind.Node, "processing-instruction()"),
                    Part(ItemKind.Node, "document-node()", NodeDetail.Of("document-node", null, "*", null)),
                    Part(ItemKind.Node, $"{nameof(NamespaceNodeTest)}()"),
                ];
            case ItemKind.Node when _detail is not null:
                return _detail.Parts(_node!) is { } names ? PartsOf(names) : null;
            default:
                return null;
        }
    }

    private static SequenceTypeInfo[] PartsOf(List<(string Key, NodeDetail Detail)> names)
    {
        var parts = new SequenceTypeInfo[names.Count];
        for (var i = 0; i < parts.Length; i++)
        {
            parts[i] = Part(ItemKind.Node, names[i].Key, names[i].Detail);
        }

        return parts;
    }

    private static SequenceTypeInfo Part(
        ItemKind kind,
        string? node,
        XdmTypeId atomic = default,
        NodeDetail? detail = null
    ) => new(kind, atomic, node, null, Occurrence.ExactlyOne, false, AnyItems.Conversion, detail: detail);

    private static SequenceTypeInfo Part(ItemKind kind, string? node, NodeDetail detail) =>
        Part(kind, node, default, detail);

    private bool PartsAreSubtype(SequenceTypeInfo choice)
    {
        if (Parts() is not { } parts)
        {
            return false;
        }

        foreach (var part in parts)
        {
            if (!part.ItemIsSubtype(choice))
            {
                return false;
            }
        }

        return true;
    }

    // The detail of a kind test that can be compared by name; null for every other kind test.
    private static NodeDetail? DetailOf(KindTest test) =>
        test switch
        {
            ElementTest element => NodeDetail.Of(
                "element",
                NamesOf(element.Name, element.NameUnion),
                Name(element.TypeName),
                null
            ),
            AttributeTest attribute => NodeDetail.Of(
                "attribute",
                NamesOf(attribute.Name, attribute.NameUnion),
                Name(attribute.TypeName),
                null
            ),
            DocumentTest { Element: ElementTest inner } => NodeDetail.Of("document-node", null, "*", DetailOf(inner)),
            DocumentTest { Element: null } => NodeDetail.Of("document-node", null, "*", null),
            _ => null,
        };

    private static NodeName[]? NamesOf(QualifiedName? name, IReadOnlyList<NameTest>? union)
    {
        if (union is not null)
        {
            var names = new NodeName[union.Count];
            for (var i = 0; i < names.Length; i++)
            {
                names[i] = new(union[i].Kind, union[i].Prefix, union[i].LocalName, union[i].NamespaceUri);
            }

            return names;
        }

        return name is null ? null : [new(NameTestKind.QualifiedName, name.Prefix, name.LocalName, name.NamespaceUri)];
    }

    // One name of a name test, as written: prefixes are compared as text, like the rest of the kind test comparison.
    private readonly struct NodeName
    {
        public NodeName(NameTestKind kind, string? prefix, string? local, string? uri)
        {
            Kind = kind;
            Prefix = prefix;
            Local = local;
            Uri = uri;
        }

        public NameTestKind Kind { get; }

        public string? Prefix { get; }

        public string? Local { get; }

        public string? Uri { get; }

        private bool SameNamespace(NodeName other) =>
            string.Equals(Prefix, other.Prefix, StringComparison.Ordinal)
            && string.Equals(Uri, other.Uri, StringComparison.Ordinal);

        // Whether every name that this one matches is also matched by the other.
        public bool IsCoveredBy(NodeName other) =>
            other.Kind switch
            {
                NameTestKind.AnyName => true,
                NameTestKind.AnyLocalName => Kind is NameTestKind.QualifiedName or NameTestKind.AnyLocalName
                    && SameNamespace(other),
                NameTestKind.AnyNamespace => Kind is NameTestKind.QualifiedName or NameTestKind.AnyNamespace
                    && string.Equals(Local, other.Local, StringComparison.Ordinal),
                _ => Kind == NameTestKind.QualifiedName
                    && string.Equals(Local, other.Local, StringComparison.Ordinal)
                    && SameNamespace(other),
            };
    }

    // An element, attribute, or document test: its names (null for any name), its type name (* for none), and the element test inside a document test.
    private sealed class NodeDetail
    {
        private readonly NodeName[]? _names;
        private readonly string _type;
        private readonly NodeDetail? _inner;

        private NodeDetail(string kind, NodeName[]? names, string type, NodeDetail? inner)
        {
            Kind = kind;
            _names = names;
            _type = type;
            _inner = inner;
        }

        public string Kind { get; }

        public static NodeDetail Of(string kind, NodeName[]? names, string type, NodeDetail? inner) =>
            new(kind, names, type, inner);

        public bool IsSubtypeOf(NodeDetail other)
        {
            if (Kind == "document-node")
            {
                // document-node() matches any document, document-node(element(...)) only a document with one such child element.
                return other._inner is null || (_inner is not null && _inner.IsSubtypeOf(other._inner));
            }

            if (other._names is not null)
            {
                if (_names is null)
                {
                    return false;
                }

                foreach (var name in _names)
                {
                    var covered = false;
                    foreach (var candidate in other._names)
                    {
                        if (name.IsCoveredBy(candidate))
                        {
                            covered = true;
                            break;
                        }
                    }

                    if (!covered)
                    {
                        return false;
                    }
                }
            }

            return string.Equals(other._type, "*", StringComparison.Ordinal)
                || string.Equals(_type, other._type, StringComparison.Ordinal);
        }

        // One part for each name of a name union, with the key that a test of that one name has; null for a test without a union of names.
        public List<(string Key, NodeDetail Detail)>? Parts(string key)
        {
            if (Kind == "document-node")
            {
                if (_inner?._names is not { Length: > 1 } names)
                {
                    return null;
                }

                var parts = new List<(string Key, NodeDetail Detail)>();
                foreach (var name in names)
                {
                    parts.Add(($"{key}|{parts.Count}", Of(Kind, null, "*", Of("element", [name], _inner._type, null))));
                }

                return parts;
            }

            if (_names is not { Length: > 1 })
            {
                return null;
            }

            var list = new List<(string Key, NodeDetail Detail)>();
            foreach (var name in _names)
            {
                list.Add(($"{key}|{list.Count}", Of(Kind, [name], _type, null)));
            }

            return list;
        }
    }

    private sealed class RecordField
    {
        public RecordField(string name, SequenceTypeInfo type)
        {
            Name = name;
            Type = type;
        }

        public string Name { get; }

        public SequenceTypeInfo Type { get; }
    }

    // map(*), or a map test whose keys admit xs:string and whose values are item()*.
    private static bool IsAnyStringMap(SequenceTypeInfo map) =>
        map._memberType is null || (KeysAreSubtype(StringKeys, map._keys!) && AnyItems.IsSubtypeOf(map._memberType));

    // The signature of a map test or an array test taken as a function: function(xs:anyAtomicType) as V? or function(xs:integer) as X.
    // Only reached when a map or an array test is compared with a typed function test, so the signature is not cached.
    private FunctionSignature AsFunction()
    {
        if (_kind == ItemKind.Array)
        {
            return new FunctionSignature([ArrayPosition], _memberType ?? AnyItems);
        }

        var value = _memberType ?? AnyItems;
        var result = value.Occurrence switch
        {
            Occurrence.ExactlyOne => value.WithOccurrence(Occurrence.ZeroOrOne),
            Occurrence.OneOrMore => value.WithOccurrence(Occurrence.ZeroOrMore),
            _ => value,
        };
        return new FunctionSignature([MapKey], result);
    }

    private SequenceTypeInfo WithOccurrence(Occurrence occurrence) =>
        new(
            _kind,
            _atomic,
            _node,
            Function,
            occurrence,
            _emptySequence,
            Conversion,
            _memberType,
            _labeled,
            _jnodeKey,
            _keys,
            _strings,
            _alternatives,
            _fields,
            _detail
        );

    private static bool IsNumeric(XdmTypeId type) =>
        XdmTypes.IsDerivedFrom(type, XdmTypeId.XsDecimal)
        || XdmTypes.IsDerivedFrom(type, XdmTypeId.XsFloat)
        || XdmTypes.IsDerivedFrom(type, XdmTypeId.XsDouble);

    // A null key is node(); otherwise the key names the kind test with its names, and a test without names covers every test of its kind.
    private static bool NodeIsSubtype(string? sub, string? super)
    {
        // The node() parameter of a built-in function is declared node() and accepts XNodes only, so it is equal to
        // node() and to xnode() for the invariant comparison of function types (XPath 4.0, Subtyping Functions).
        if (string.Equals(super, BuiltInNodeKey, StringComparison.Ordinal))
        {
            return true;
        }

        if (string.Equals(sub, BuiltInNodeKey, StringComparison.Ordinal))
        {
            return super is null || string.Equals(super, XNodeKey, StringComparison.Ordinal);
        }

        if (super is null)
        {
            return true;
        }

        if (sub is null)
        {
            return false;
        }

        // Every kind test other than node() describes XNodes, and so does xnode() (XPath 4.0, JNode Types).
        if (string.Equals(super, XNodeKey, StringComparison.Ordinal))
        {
            return true;
        }

        if (string.Equals(sub, super, StringComparison.Ordinal))
        {
            return true;
        }

        var general =
            super.EndsWith("()", StringComparison.Ordinal) || super.EndsWith("(*,*)", StringComparison.Ordinal);
        return general && sub.StartsWith($"{super.Split('(')[0]}(", StringComparison.Ordinal);
    }

    private static string? NodeKey(KindTest test) =>
        test switch
        {
            AnyKindTest => null,
            AnyXNodeTest => XNodeKey,
            ElementTest element => $"element({Name(element)},{Name(element.TypeName)})",
            AttributeTest attribute => $"attribute({Name(attribute)},{Name(attribute.TypeName)})",
            DocumentTest { Element: { } element } => $"document-node({NodeKey(element)})",
            DocumentTest => "document-node()",
            ProcessingInstructionTest instruction => $"processing-instruction({instruction.Target})",
            _ => $"{test.GetType().Name}()",
        };

    // A name test union has no general form; its key lists the members, so it only equals itself.
    private static string Name(ElementTest test) => test.NameUnion is { } union ? Join(union) : Name(test.Name);

    private static string Name(AttributeTest test) => test.NameUnion is { } union ? Join(union) : Name(test.Name);

    private static string Join(IReadOnlyList<NameTest> union)
    {
        var parts = new string[union.Count];
        for (var i = 0; i < parts.Length; i++)
        {
            var test = union[i];
            parts[i] = $"{test.Kind}:{test.Prefix}:{test.LocalName}:{test.NamespaceUri}";
        }

        return string.Join("|", parts);
    }

    private static string Name(QualifiedName? name) =>
        name is null ? "*"
        : name.NamespaceUri is { } uri ? $"Q{{{uri}}}{name.LocalName}"
        : (name.Prefix is null ? string.Empty : $"{name.Prefix}:") + name.LocalName;

    private enum ItemKind
    {
        Any = 0,
        Atomic = 1,
        Numeric = 2,
        Node = 3,
        Function = 4,
        Map = 5,
        Array = 6,
        Labeled = 7,
        AnyRecord = 8,
        JNode = 9,
        Never = 10,
        Record = 11,
        Enumeration = 12,
        Choice = 13,
    }

    private const string XNodeKey = "xnode()";

    private const string BuiltInNodeKey = "node(xnode)";

    // The key constraint of a JNode test.
    private sealed class JNodeKey
    {
        private readonly JNodeKeySelector _selector;
        private readonly XdmItem _key;

        private JNodeKey(JNodeKeySelector selector, XdmItem key)
        {
            _selector = selector;
            _key = key;
        }

        // jnode() and jnode(*) do not constrain the key, so they have no constraint at all.
        public static JNodeKey? Create(JNodeType syntax, XPathStaticContext context)
        {
            var matcher = JNodeTypeMatcher.Create(syntax, context);
            return matcher.Selector is JNodeKeySelector.Root or JNodeKeySelector.Constant
                ? new JNodeKey(matcher.Selector, matcher.Key)
                : null;
        }

        public static bool IsSubtype(JNodeKey? sub, JNodeKey? super)
        {
            if (super is null)
            {
                return true;
            }

            if (sub is null || sub._selector != super._selector)
            {
                return false;
            }

            return sub._selector == JNodeKeySelector.Root || MapKeys.SameKey(in sub._key, in super._key);
        }
    }
}
