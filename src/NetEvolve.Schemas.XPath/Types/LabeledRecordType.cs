namespace NetEvolve.Schemas.XPath.Types;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A labeled record type (XPath 4.0, Record Types): a named, nominal type of maps. Its identity is the declaration, so the identity of this
/// instance is the identity of the type; a map matches it only when the label of the map is this type or a type that extends it.
/// </summary>
/// <remarks>
/// <para>
/// Matching and subtyping never read the fields, so a type that refers to itself, directly or through other types, cannot overflow the stack.
/// The field types are bound on the first coercion or cast, where a reference to a labeled record type again binds to the reference only.
/// </para>
/// <para>
/// Limitations: the fields of the type are the complete list, the host merges the fields of a base type into it; a field value is cast
/// to its type when the type is an atomic, map, array, choice, enumeration, simple record, or labeled record type, other value types are only kept when they match.
/// </para>
/// </remarks>
internal sealed class LabeledRecordType
{
    private readonly LabeledRecordField[] _fields;
    private readonly Func<XPathStaticContext> _declaration;
    private readonly Func<XdmMap, XPathEvaluationContext?, bool>? _constraint;
    private readonly Lazy<BoundField[]> _bound;
    private readonly Lazy<XdmMap> _names;

    /// <summary>Initializes a new instance of the <see cref="LabeledRecordType"/> class.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="baseType">The type that this one extends, <see langword="null"/> for none.</param>
    /// <param name="fields">The fields in declaration order, including those of the base type; the names are distinct.</param>
    /// <param name="declaration">The static context of the declaration, which resolves the names inside the field types; read when the fields are first bound.</param>
    /// <param name="constraint">The integrity constraint of this type (not of its base types), <see langword="null"/> for none; it is given the candidate record and the evaluation context of the coercion or cast.</param>
    /// <exception cref="ArgumentNullException">An argument other than <paramref name="baseType"/> and <paramref name="constraint"/> is <see langword="null"/>.</exception>
    public LabeledRecordType(
        XPathQName name,
        LabeledRecordType? baseType,
        IReadOnlyList<LabeledRecordField> fields,
        Func<XPathStaticContext> declaration,
        Func<XdmMap, XPathEvaluationContext?, bool>? constraint = null
    )
    {
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(declaration);

        Name = name;
        BaseType = baseType;
        _fields = [.. fields];
        _declaration = declaration;
        _constraint = constraint;
        _bound = new(Bind);
        _names = new(NameTable);
    }

    /// <summary>Gets the expanded name.</summary>
    public XPathQName Name { get; }

    /// <summary>Gets the type that this one extends, <see langword="null"/> for none.</summary>
    public LabeledRecordType? BaseType { get; }

    /// <summary>Gets the fields in declaration order.</summary>
    public IReadOnlyList<LabeledRecordField> Fields => _fields;

    /// <summary>Tells whether a key names a field of this type (XPath 4.0, Lookup Expressions); keys are compared as the same key, so an <c>xs:anyURI</c> with the text of a field name names it.</summary>
    /// <param name="key">The key.</param>
    /// <returns><see langword="true"/> when a field has the name.</returns>
    public bool HasField(XdmItem key) => _names.Value.TryGet(in key, out _);

    /// <summary>Tells whether this type is the other type or extends it, directly or indirectly (XPath 4.0, Subtyping of Labeled Record Types).</summary>
    /// <param name="other">The other type.</param>
    /// <returns><see langword="true"/> when this type is a subtype of <paramref name="other"/>.</returns>
    public bool IsSubtypeOf(LabeledRecordType other)
    {
        for (var type = this; type is not null; type = type.BaseType)
        {
            if (ReferenceEquals(type, other))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Applies the coercion rules for a map and this type.</summary>
    /// <param name="map">The supplied map.</param>
    /// <param name="annotations">The slot that supplies the type annotation of a node.</param>
    /// <param name="limits">The limits that bound the nesting of arrays to atomize.</param>
    /// <param name="context">The evaluation context that the initial values and constraints are evaluated with, <see langword="null"/> for none.</param>
    /// <returns>The map itself when its label is this type or a type that extends it, otherwise a new record of this type.</returns>
    /// <exception cref="XPathException">An entry names no field, a fixed field has an entry although the map is no record of a base type, or a value cannot be coerced (XPTY0004); the integrity constraint fails (XPDY0157).</exception>
    public XdmMap Coerce(
        XdmMap map,
        IXdmTypeAnnotationSource annotations,
        XPathLimits? limits,
        XPathEvaluationContext? context = null
    )
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(annotations);

        if (map.Label is { } label && label.IsSubtypeOf(this))
        {
            return map;
        }

        var fields = _bound.Value;

        // Keys are compared as the same key, so an xs:anyURI or xs:untypedAtomic key with the text of a field name names the field;
        // each entry has its own key, so the entries that name a field are as many as the fields that have an entry.
        var named = 0;
        foreach (var field in fields)
        {
            var key = field.Key;
            if (map.TryGet(in key, out _))
            {
                named++;
            }
        }

        if (named != map.Count)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var ofBaseType = InHierarchy(map.Label);
        var result = XdmMap.Empty;
        foreach (var field in fields)
        {
            var key = field.Key;
            XdmSequence value;
            if (field.Source.IsFixed)
            {
                if (!ofBaseType && map.TryGet(in key, out _))
                {
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                }

                value = field.Plan.Coerce(Initial(field, context), annotations, limits, context);
            }
            else
            {
                value = field.Plan.Coerce(
                    map.TryGet(in key, out var supplied) ? supplied : Initial(field, context),
                    annotations,
                    limits,
                    context
                );
            }

            result = result.Put(in key, value);
        }

        return Finish(result, context);
    }

    /// <summary>Applies the cast rules for a map and this type (XPath 4.0, Casting to a Labeled Record Type).</summary>
    /// <param name="source">The map, which may be a record.</param>
    /// <param name="annotations">The slot that supplies the type annotation of a node.</param>
    /// <param name="limits">The limits that bound the nesting of arrays to atomize.</param>
    /// <param name="context">The evaluation context that the initial values and constraints are evaluated with, <see langword="null"/> for none.</param>
    /// <returns>A new record of this type; the entries that name no field are discarded.</returns>
    /// <exception cref="XPathException">A fixed field has an entry although the map is unrelated to this type, a value cannot be cast, or a required field is missing (XPTY0004, or the casting error of a value); the integrity constraint fails (XPDY0157).</exception>
    public XdmMap Cast(
        XdmMap source,
        IXdmTypeAnnotationSource annotations,
        XPathLimits? limits,
        XPathEvaluationContext? context = null
    )
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(annotations);

        var related = InHierarchy(source.Label);
        var result = XdmMap.Empty;
        foreach (var field in _bound.Value)
        {
            var key = field.Key;
            XdmSequence value;
            if (source.TryGet(in key, out var supplied))
            {
                if (field.Source.IsFixed)
                {
                    value = related
                        ? field.Plan.Coerce(Initial(field, context), annotations, limits, context)
                        : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                }
                else
                {
                    value = field.Plan.Matches(supplied, annotations)
                        ? supplied
                        : CastValue(field, supplied, annotations, context);
                }
            }
            else if (field.Source.Initializer is not null)
            {
                value = field.Plan.Coerce(Initial(field, context), annotations, limits, context);
            }
            else
            {
                value = field.Plan.Matches(default, annotations)
                    ? XdmSequence.Empty
                    : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            result = result.Put(in key, value);
        }

        return Finish(result, context);
    }

    // Whether a record is an instance of this type or of a type it extends: the records that may carry the value of a fixed field.
    // A record of a sibling type, which extends the same base type, is an instance of that base type.
    private bool InHierarchy(LabeledRecordType? label)
    {
        if (label is null)
        {
            return false;
        }

        for (var type = this; type is not null; type = type.BaseType)
        {
            if (label.IsSubtypeOf(type))
            {
                return true;
            }
        }

        return false;
    }

    private static XdmSequence Initial(BoundField field, XPathEvaluationContext? context) =>
        field.Source.Initializer?.Invoke(context) ?? XdmSequence.Empty;

    // Casting to a sequence type (XPath 4.0): each item that does not match is cast, an atomic type by the casting table and a labeled
    // record type by its cast rules; the number of items must then conform to the occurrence indicator.
    private static XdmSequence CastValue(
        BoundField field,
        XdmSequence value,
        IXdmTypeAnnotationSource annotations,
        XPathEvaluationContext? context
    )
    {
        if (field.CastTarget.Value < 1 && field.CastRecord is null && field.TypedCast is null)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var items = new List<XdmItem>(value.Count);
        for (var i = 0; i < value.Count; i++)
        {
            var single = XdmSequence.Create(value[i]);
            if (field.Plan.Matches(single, annotations))
            {
                items.Add(value[i]);
            }
            else if (field.TypedCast is { } typed)
            {
                items.Add(CastItem(typed, single, context));
            }
            else if (field.CastRecord is { } record)
            {
                items.Add(
                    value[i].TryGetFunction(out var function) && function is XdmMap map
                        ? XdmItem.FromFunction(record.Cast(map, annotations, null, context))
                        : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004)
                );
            }
            else
            {
                var atomized = XPathAtomization.Atomize(single, annotations);
                if (atomized.Count != 1)
                {
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                }

                var status = CastingCatalog.Default.Table.TryCast(atomized[0], field.CastTarget, out var cast);
                items.Add(status == CastStatus.Ok ? cast : throw XPathErrors.Exception(status.ToErrorCode()));
            }
        }

        var result = XdmSequence.FromOwnedArray([.. items]);
        return field.Plan.Matches(result, annotations) ? result : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    // A map, array, choice, enumeration, or simple record type: the item is converted by the plan of a cast expression with that target.
    private static XdmItem CastItem(TypedCastPlan plan, XdmSequence single, XPathEvaluationContext? context)
    {
        var own = context is null ? new XPathEvaluationContext() : null;
        try
        {
            var status = plan.TryCast(in single, context ?? own!, out var cast);
            return status == CastStatus.Ok && cast.Count == 1
                ? cast[0]
                : throw XPathErrors.Exception(
                    status == CastStatus.Ok ? XPathErrorCodes.XPTY0004 : status.ToErrorCode()
                );
        }
        finally
        {
            own?.Dispose();
        }
    }

    private XdmMap NameTable()
    {
        var names = XdmMap.Empty;
        foreach (var field in _fields)
        {
            var key = XdmItem.FromString(field.Name);
            names = names.Put(in key, XdmSequence.Empty);
        }

        return names;
    }

    // The label goes on first, so that a constraint reads the record as the candidate; the constraints of the base types apply as well.
    private XdmMap Finish(XdmMap entries, XPathEvaluationContext? context)
    {
        var record = entries.WithLabel(this);
        for (var type = this; type is not null; type = type.BaseType)
        {
            if (type._constraint is { } constraint && !constraint(record, context))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPDY0157);
            }
        }

        return record;
    }

    private BoundField[] Bind()
    {
        var bound = new BoundField[_fields.Length];
        for (var i = 0; i < bound.Length; i++)
        {
            var field = _fields[i];
            var statics = field.Context is { } own ? own() : _declaration();
            var type = field.Type ?? new SequenceType(default, new AnyItemType(default), Occurrence.ZeroOrMore);
            var castTarget = default(XdmTypeId);
            LabeledRecordType? castRecord = null;
            TypedCastPlan? typedCast = null;
            var itemType = NamedItemTypes.Expand(Strip(type.ItemType), statics, out var declared);
            if (LabeledRecordTypes.TryResolve(itemType, declared, out var nested))
            {
                castRecord = nested;
            }
            else if (itemType is not null && IsStructuredCastTarget(itemType))
            {
                typedCast = TypedCastPlan.Create(
                    itemType,
                    new ContextItemExpression(itemType.Location),
                    declared,
                    CastingCatalog.Default.Table
                );
            }
            else if (Strip(type.ItemType) is AtomicType atomic)
            {
                var item = ItemTypeMatcher.Bind(atomic, statics);
                if (!item.IsNumeric && CastingCatalog.Default.Table.IsTarget(item.Type))
                {
                    castTarget = item.Type;
                }
            }

            bound[i] = new(
                field,
                XdmItem.FromString(field.Name),
                CoercionPlan.Create(type, statics),
                castTarget,
                castRecord,
                typedCast
            );
        }

        return bound;
    }

    // A choice, enumeration, map, array, or simple record type; a name that stands for one has been expanded by now.
    private static bool IsStructuredCastTarget(ItemType? item)
    {
        while (item is ParenthesizedItemType parenthesized)
        {
            item = parenthesized.Inner;
        }

        return item
            is ChoiceItemType
                or EnumerationType
                or AnyMapTest
                or TypedMapTest
                or AnyArrayTest
                or TypedArrayTest
                or AnyRecordTest
                or TypedRecordTest;
    }

    private static ItemType? Strip(ItemType? item)
    {
        while (item is ParenthesizedItemType parenthesized)
        {
            item = parenthesized.Inner;
        }

        return item;
    }

    private sealed class BoundField(
        LabeledRecordField source,
        XdmItem key,
        CoercionPlan plan,
        XdmTypeId castTarget,
        LabeledRecordType? castRecord,
        TypedCastPlan? typedCast
    )
    {
        public LabeledRecordField Source { get; } = source;

        public XdmItem Key { get; } = key;

        public CoercionPlan Plan { get; } = plan;

        public XdmTypeId CastTarget { get; } = castTarget;

        public LabeledRecordType? CastRecord { get; } = castRecord;

        public TypedCastPlan? TypedCast { get; } = typedCast;
    }
}
