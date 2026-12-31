namespace NetEvolve.Schemas.XPath.Xdm.Maps;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Axes;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A map item (XPath 3.1, 2.1 and 3.11.1; Data Model 3.1, 6.1): an immutable map from atomic keys to sequences, and a function item of
/// arity 1 that returns the value of a key, the empty sequence for a key that the map does not have. It travels as a function item of
/// the data model, so it needs no member of the public contract.
/// </summary>
/// <remarks>
/// Limitation: the signature is <c>function(xs:anyAtomicType) as item()*</c> for every map; a function test that names a narrower result
/// type does not match a map, and the annotations of a map are not part of the model. The entries keep their insertion order: a replaced entry keeps
/// its place, a removed key that is added again goes to the end.
/// </remarks>
internal class XdmMap : XdmFunction
{
    private static readonly FunctionSignature MapSignature = new(
        [SequenceTypeInfo.FromParameter(new XPathParameterType(XPathItemType.AnyAtomic, Occurrence.ExactlyOne))],
        SequenceTypeInfo.AnyItems
    );

    private readonly HamtMap _entries;

    private XdmMap(HamtMap entries)
        : base(null, MapSignature) => _entries = entries;

    /// <summary>Gets the map without entries.</summary>
    public static XdmMap Empty { get; } = new(HamtMap.Empty);

    /// <summary>
    /// Gets the label of the map: the labeled record type that it is an instance of (XPath 4.0, Record Types), <see langword="null"/> for a map that is no record.
    /// Only the coercion and cast rules of a labeled record type set it; every operation that derives another map delivers a map without a label, because
    /// the result need not satisfy the type any more.
    /// </summary>
    public virtual LabeledRecordType? Label => null;

    /// <summary>Gets the number of entries.</summary>
    public int Count => _entries.Count;

    /// <summary>Reads the map from the value of a function argument.</summary>
    /// <param name="argument">The argument.</param>
    /// <param name="map">The map, <see langword="null"/> unless the argument is exactly one map.</param>
    /// <returns><see langword="true"/> when the argument is exactly one map.</returns>
    public static bool TryRead(in XdmSequence argument, out XdmMap? map)
    {
        map = null;
        if (argument.Count == 1 && argument[0].TryGetFunction(out var function))
        {
            map = function as XdmMap;
        }

        return map is not null;
    }

    /// <summary>Wraps the map as a sequence of one item.</summary>
    /// <returns>The sequence.</returns>
    public XdmSequence ToSequence() => XdmSequence.Create(XdmItem.FromFunction(this));

    /// <summary>Looks up the entry of a key.</summary>
    /// <param name="key">The key.</param>
    /// <param name="entry">The entry.</param>
    /// <returns><see langword="true"/> when the map has an entry with the same key.</returns>
    public bool TryGetEntry(in XdmItem key, out HamtEntry entry) => _entries.TryGetEntry(in key, out entry);

    /// <summary>Looks up the value of a key.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when the map has an entry with the same key.</returns>
    public bool TryGet(in XdmItem key, out XdmSequence value) => _entries.TryGet(in key, out value);

    /// <summary>Returns the same entries as a record of a labeled record type.</summary>
    /// <param name="label">The type.</param>
    /// <returns>The new map; this map is unchanged.</returns>
    public XdmMap WithLabel(LabeledRecordType label)
    {
        ArgumentNullException.ThrowIfNull(label);

        return new LabeledMap(_entries, label);
    }

    /// <summary>Returns the map with an entry; an entry with the same key is replaced.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <returns>The new map; this map is unchanged.</returns>
    public XdmMap Put(in XdmItem key, in XdmSequence value) => new(_entries.Put(in key, value.Materialize()));

    /// <summary>Returns the map without the entry of a key.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The new map; this map itself when it has no such entry.</returns>
    public XdmMap Remove(in XdmItem key)
    {
        var reduced = _entries.Remove(in key);
        return ReferenceEquals(reduced, _entries) ? (Label is null ? this : new(reduced)) : new(reduced);
    }

    /// <summary>Gets the entries.</summary>
    /// <returns>A new array of the entries, in the insertion order.</returns>
    public HamtEntry[] Entries() => _entries.Entries();

    /// <summary>Determines whether every key and value match the types of a map test.</summary>
    /// <param name="key">The type that each key must derive from.</param>
    /// <param name="value">The type that each value must match.</param>
    /// <param name="annotations">The slot that supplies the type annotation of a node.</param>
    /// <returns><see langword="true"/> when every entry matches; also for a map without entries.</returns>
    public bool AllMatch(XdmTypeId key, SequenceTypeMatcher value, IXdmTypeAnnotationSource annotations)
    {
        ArgumentNullException.ThrowIfNull(value);

        foreach (var entry in _entries.Entries())
        {
            if (!XdmTypes.IsDerivedFrom(entry.Key.TypeId, key) || !value.Matches(entry.Value, annotations))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Determines whether every key and value match the types of a map test with any item type as the key type.</summary>
    /// <param name="key">The type that each key must match.</param>
    /// <param name="value">The type that each value must match.</param>
    /// <param name="annotations">The slot that supplies the type annotation of a node.</param>
    /// <returns><see langword="true"/> when every entry matches; also for a map without entries.</returns>
    public bool AllMatch(ItemTypeMatcher key, SequenceTypeMatcher value, IXdmTypeAnnotationSource annotations)
    {
        ArgumentNullException.ThrowIfNull(value);

        XmlTree? tree = null;
        XPathNodeMatcher bound = default;
        foreach (var entry in _entries.Entries())
        {
            if (!key.Matches(entry.Key, annotations, ref tree, ref bound) || !value.Matches(entry.Value, annotations))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Determines whether the map is an instance of a simple record type (XPath 4.0, Record Types).</summary>
    /// <param name="fields">The bound fields.</param>
    /// <param name="annotations">The slot that supplies the type annotation of a node.</param>
    /// <returns><see langword="true"/> when the map has exactly the declared fields, each under a key that is an <c>xs:string</c>, and each value matches its type.</returns>
    public bool MatchesRecord(RecordFieldMatcher[] fields, IXdmTypeAnnotationSource annotations)
    {
        ArgumentNullException.ThrowIfNull(fields);

        // Every declared field needs an entry and no other entry may exist, so the counts decide the second condition.
        if (_entries.Count != fields.Length)
        {
            return false;
        }

        foreach (var field in fields)
        {
            // The lookup treats xs:anyURI and xs:untypedAtomic as equal to the string, but only a key that is an xs:string matches.
            var key = field.Key;
            if (
                !_entries.TryGetEntry(in key, out var entry)
                || !XdmTypes.IsDerivedFrom(entry.Key.TypeId, XdmTypeId.XsString)
                || (field.Value is not null && !field.Value.Matches(entry.Value, annotations))
            )
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc />
    public override XdmSequence Invoke(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        ArgumentNullException.ThrowIfNull(context);

        var key = FunctionConversion.Convert(arguments[0], Signature.Parameter(0).Conversion, context.Annotations);
        if (_entries.TryGet(key[0], out var value))
        {
            return value;
        }

        // The record type of a labeled record names all its fields, so a key that is none of them is a mistake and not an absent entry (XPath 4.0, Record Types).
        return Label is null ? default : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    // A record carries its type in a subclass, so that every other map does not pay for the field.
    private sealed class LabeledMap(HamtMap entries, LabeledRecordType label) : XdmMap(entries)
    {
        public override LabeledRecordType Label => label;
    }
}
