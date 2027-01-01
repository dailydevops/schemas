namespace NetEvolve.Schemas.XPath.Types;

using System;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The coercion rules of XPath 4.0 for one required sequence type, bound against a static context: a value that is an instance is
/// returned unchanged, an array, a map, or a simple record is converted member by member and entry by entry (recursively), and any other
/// item type is converted by the function conversion rules (<see cref="FunctionConversion"/>).
/// </summary>
/// <remarks>
/// Limitations: a labeled record type coerces a map only; the conversion of an atomic item is the one of <see cref="FunctionConversion"/>, which also
/// converts an untyped, URI, or node value to a choice item type or an enumeration type (the first alternative that accepts it); the members of an array, map, or
/// record that is itself an alternative of a choice are matched, not converted.
/// </remarks>
internal sealed class CoercionPlan
{
    private enum Shape
    {
        Plain,
        Array,
        Map,
        Record,
        Labeled,
        Choice,
    }

    private readonly Shape _shape;
    private readonly SequenceTypeMatcher _matcher;
    private readonly XPathParameterType _conversion;
    private readonly Occurrence _occurrence;
    private readonly CoercionPlan? _member;
    private readonly XPathParameterType _key;
    private readonly RecordField[]? _fields;
    private readonly LabeledRecordType? _labeled;
    private readonly CoercionPlan[]? _alternatives;
    private readonly SequenceTypeMatcher? _itemMatcher;

    private CoercionPlan(
        Shape shape,
        SequenceTypeMatcher matcher,
        XPathParameterType conversion,
        Occurrence occurrence,
        CoercionPlan? member = null,
        XPathParameterType key = default,
        RecordField[]? fields = null,
        LabeledRecordType? labeled = null,
        CoercionPlan[]? alternatives = null,
        SequenceTypeMatcher? itemMatcher = null
    )
    {
        _shape = shape;
        _matcher = matcher;
        _conversion = conversion;
        _occurrence = occurrence;
        _member = member;
        _key = key;
        _fields = fields;
        _labeled = labeled;
        _alternatives = alternatives;
        _itemMatcher = itemMatcher;
    }

    /// <summary>Binds a sequence type.</summary>
    /// <param name="syntax">The syntax of the required type.</param>
    /// <param name="context">The static context that resolves prefixes and the default namespace.</param>
    /// <param name="coerceChoices">Whether a choice item type and an enumeration type convert an item that is no instance (the coercion rules); a cast passes <see langword="false"/> and keeps the match.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="XPathException">A prefix is not bound (XPST0081), a type name is not a built-in type (XPST0051), or a schema declaration is named (XPST0008).</exception>
    public static CoercionPlan Create(SequenceType syntax, XPathStaticContext context, bool coerceChoices = true)
    {
        ArgumentNullException.ThrowIfNull(syntax);
        ArgumentNullException.ThrowIfNull(context);

        var matcher = SequenceTypeMatcher.Create(syntax, context);
        var conversion = XPathParameterType.FromSequenceType(syntax, context, coerceChoices);
        var item = syntax.ItemType;
        while (item is ParenthesizedItemType parenthesized)
        {
            item = parenthesized.Inner;
        }

        // The plan of a labeled record type holds the type and nothing of its fields, which bind on the first conversion: a type that refers to itself terminates here.
        if (
            LabeledRecordTypes.TryResolve(
                NamedItemTypes.Expand(item, context, out var declared),
                declared,
                out var labeled
            )
        )
        {
            return new(Shape.Labeled, matcher, conversion, syntax.Occurrence, labeled: labeled);
        }

        switch (item)
        {
            case ChoiceItemType choice when HasStructuredAlternative(choice):
                // A choice with an array, map, or record alternative converts an item by the first alternative that accepts it.
                var alternatives = new CoercionPlan[choice.Alternatives.Count];
                for (var i = 0; i < alternatives.Length; i++)
                {
                    alternatives[i] = Create(
                        new SequenceType(
                            choice.Alternatives[i].Location,
                            choice.Alternatives[i],
                            Occurrence.ExactlyOne
                        ),
                        context,
                        coerceChoices
                    );
                }

                return new(
                    Shape.Choice,
                    matcher,
                    conversion,
                    syntax.Occurrence,
                    alternatives: alternatives,
                    itemMatcher: SequenceTypeMatcher.Create(
                        new SequenceType(syntax.Location, syntax.ItemType, Occurrence.ExactlyOne),
                        context
                    )
                );
            case TypedArrayTest array:
                return new(
                    Shape.Array,
                    matcher,
                    conversion,
                    syntax.Occurrence,
                    member: Create(array.MemberType, context, coerceChoices)
                );
            case TypedMapTest map:
                NamedItemTypes.CheckMapKey(map, context);
                return new(
                    Shape.Map,
                    matcher,
                    conversion,
                    syntax.Occurrence,
                    member: Create(map.ValueType, context, coerceChoices),
                    key: XPathParameterType.FromSequenceType(
                        new SequenceType(map.KeyType.Location, map.KeyType, Occurrence.ExactlyOne),
                        context,
                        coerceChoices
                    )
                );
            case TypedRecordTest record:
                var fields = new RecordField[record.Fields.Count];
                for (var i = 0; i < fields.Length; i++)
                {
                    var field = record.Fields[i];
                    fields[i] = new(field.Name, field.Type is null ? null : Create(field.Type, context, coerceChoices));
                }

                return new(Shape.Record, matcher, conversion, syntax.Occurrence, fields: fields);
            default:
                return new(Shape.Plain, matcher, conversion, syntax.Occurrence);
        }
    }

    private static bool HasStructuredAlternative(ChoiceItemType choice)
    {
        foreach (var alternative in choice.Alternatives)
        {
            var inner = alternative;
            while (inner is ParenthesizedItemType parenthesized)
            {
                inner = parenthesized.Inner;
            }

            if (
                inner is TypedArrayTest or TypedMapTest or TypedRecordTest
                || (inner is ChoiceItemType nested && HasStructuredAlternative(nested))
            )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets a value indicating whether the required item type is an array, map, or record type, whose members and entries are converted one by one.</summary>
    public bool IsStructured => _shape != Shape.Plain;

    /// <summary>Determines whether a value is an instance of the required type.</summary>
    /// <param name="value">The value.</param>
    /// <param name="annotations">The slot that supplies the type annotation of a node.</param>
    /// <returns><see langword="true"/> when the value matches, so that coercion returns it unchanged.</returns>
    public bool Matches(in XdmSequence value, IXdmTypeAnnotationSource annotations) =>
        _matcher.Matches(value, annotations);

    /// <summary>Converts a value to the required type.</summary>
    /// <param name="value">The supplied value.</param>
    /// <param name="annotations">The slot that supplies the type annotation of a node.</param>
    /// <param name="limits">The limits that bound the nesting of arrays to atomize.</param>
    /// <param name="context">The evaluation context of the initial values and constraints of a labeled record type, <see langword="null"/> for none.</param>
    /// <returns>The value itself when it is an instance of the required type, else the converted value.</returns>
    /// <exception cref="XPathException">The value cannot be converted (XPTY0004, or the casting error of an untyped value).</exception>
    public XdmSequence Coerce(
        in XdmSequence value,
        IXdmTypeAnnotationSource annotations,
        XPathLimits? limits,
        XPathEvaluationContext? context = null
    )
    {
        // Coercion is idempotent: an instance of the required type is returned unchanged.
        if (_matcher.Matches(value, annotations))
        {
            return value;
        }

        // A JNode that is not an instance is replaced by the items of its value, which are then coerced (XPath 4.0, Coercion Rules).
        if (_matcher.TryReplaceJNodes(value, annotations, out var replaced))
        {
            return Coerce(replaced, annotations, limits, context);
        }

        if (_shape == Shape.Plain)
        {
            return FunctionConversion.Convert(value, _conversion, annotations, limits, context);
        }

        var count = value.Count;
        if (
            _occurrence switch
            {
                Occurrence.ExactlyOne => count != 1,
                Occurrence.ZeroOrOne => count > 1,
                Occurrence.OneOrMore => count < 1,
                _ => false,
            }
        )
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var items = new XdmItem[count];
        for (var i = 0; i < count; i++)
        {
            items[i] = CoerceItem(value[i], annotations, limits, context);
        }

        return XdmSequence.FromOwnedArray(items);
    }

    private XdmItem CoerceItem(
        in XdmItem item,
        IXdmTypeAnnotationSource annotations,
        XPathLimits? limits,
        XPathEvaluationContext? context
    )
    {
        if (_shape == Shape.Choice)
        {
            var single = XdmSequence.Create(item);
            if (_itemMatcher!.Matches(single, annotations))
            {
                return item;
            }

            foreach (var alternative in _alternatives!)
            {
                try
                {
                    return alternative.Coerce(single, annotations, limits, context)[0];
                }
                catch (XPathException exception)
                    when (exception.Diagnostic.QName == XPathErrorCodes.XPTY0004
                        || exception.Diagnostic.QName == XPathErrorCodes.FORG0001
                    )
                {
                    // The next alternative decides.
                }
            }

            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (_shape == Shape.Array && XdmArray.TryGet(in item, out var array))
        {
            var members = new XdmSequence[array!.Size];
            for (var i = 0; i < members.Length; i++)
            {
                members[i] = _member!.Coerce(array[i], annotations, limits, context);
            }

            return XdmArray.Create(members).ToItem();
        }

        if (item.TryGetFunction(out var function) && function is XdmMap map)
        {
            if (_shape == Shape.Map)
            {
                return CoerceMap(map, annotations, limits, context).ToSequence()[0];
            }

            if (_shape == Shape.Labeled)
            {
                return _labeled!.Coerce(map, annotations, limits, context).ToSequence()[0];
            }

            if (_shape == Shape.Record)
            {
                return CoerceRecord(map, annotations, limits, context).ToSequence()[0];
            }
        }

        throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    // Each key is converted to the key type, each value to the value type, the order is kept; two keys that become equal are an error.
    private XdmMap CoerceMap(
        XdmMap map,
        IXdmTypeAnnotationSource annotations,
        XPathLimits? limits,
        XPathEvaluationContext? context
    )
    {
        var result = XdmMap.Empty;
        foreach (var entry in map.Entries())
        {
            var converted = FunctionConversion.Convert(
                XdmSequence.Create(entry.Key),
                _key,
                annotations,
                limits,
                context
            );
            var key = converted[0];
            if (result.TryGetEntry(in key, out _))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            result = result.Put(in key, _member!.Coerce(entry.Value, annotations, limits, context));
        }

        return result;
    }

    // An entry that names no field is an error; the entries keep their order, followed by an empty value for each missing field.
    private XdmMap CoerceRecord(
        XdmMap map,
        IXdmTypeAnnotationSource annotations,
        XPathLimits? limits,
        XPathEvaluationContext? context
    )
    {
        var fields = _fields!;
        var result = XdmMap.Empty;
        var matched = 0;
        foreach (var entry in map.Entries())
        {
            var field = FieldOf(entry.Key) ?? throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            matched++;
            var key = field.Key;
            result = result.Put(
                in key,
                field.Value is null ? entry.Value : field.Value.Coerce(entry.Value, annotations, limits, context)
            );
        }

        if (matched < fields.Length)
        {
            foreach (var field in fields)
            {
                var key = field.Key;
                if (result.TryGetEntry(in key, out _))
                {
                    continue;
                }

                result = result.Put(
                    in key,
                    field.Value is null
                        ? XdmSequence.Empty
                        : field.Value.Coerce(XdmSequence.Empty, annotations, limits, context)
                );
            }
        }

        return result;
    }

    // Only a key that is an xs:string names a field.
    private RecordField? FieldOf(in XdmItem key)
    {
        if (!XdmTypes.IsDerivedFrom(key.TypeId, XdmTypeId.XsString) || !key.TryGetString(out var text))
        {
            return null;
        }

        foreach (var field in _fields!)
        {
            if (string.Equals(field.Name, text, StringComparison.Ordinal))
            {
                return field;
            }
        }

        return null;
    }

    private sealed class RecordField
    {
        public RecordField(string name, CoercionPlan? value)
        {
            Name = name;
            Value = value;
            Key = XdmItem.FromString(name);
        }

        public string Name { get; }

        public CoercionPlan? Value { get; }

        public XdmItem Key { get; }
    }
}
