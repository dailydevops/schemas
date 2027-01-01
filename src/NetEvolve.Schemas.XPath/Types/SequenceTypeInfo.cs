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
/// Limitations: a simple record type that is not <c>record(*)</c> is described as <c>item()</c>, so a labeled record type is a subtype of it; a kind test is compared by its kind and its names as written, so two element tests that name the same expanded name through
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
        SequenceTypeInfo[]? alternatives = null
    )
    {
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
                return new(ItemKind.Node, default, NodeKey(kind.Test), null, syntax.Occurrence, false, conversion);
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
            case TypedRecordTest:
                return new(ItemKind.Record, default, null, null, syntax.Occurrence, false, conversion);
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

        // A labeled record type is nominal: it is no subtype of a record test that only lists fields (XPath 4.0, Record Types). The fields of such a test are not
        // compared here, so any other type stays a subtype of it, as it was before the test had a kind of its own.
        if (other._kind == ItemKind.Record && _kind != ItemKind.Labeled)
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
            return Array.Exists(other._alternatives!, alternative => ItemIsSubtype(alternative));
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
                return other._kind == ItemKind.Node && NodeIsSubtype(_node, other._node);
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
            _alternatives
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
