namespace NetEvolve.Schemas.Xml.Datatypes.Core;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Binary;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Duration;
using NetEvolve.Schemas.Xml.Datatypes.Numeric;
using NetEvolve.Schemas.Xml.Datatypes.Strings;

/// <summary>Turns a lexical form, a list item, or a union member into an <see cref="XsdValue"/> through a datatype descriptor.</summary>
/// <remarks>
/// <para>
/// The validation path stays allocation-free; this type is the explicit, opt-in typed read. The common kinds (boolean, floating point,
/// small integers and decimals, strings, lists, unions) allocate nothing beyond what the descriptor's own parse does. A view kind
/// (<see cref="XsdValueKind.String"/>, <see cref="XsdValueKind.Text"/>, <see cref="XsdValueKind.List"/>, <see cref="XsdValueKind.Union"/>)
/// holds ranges into the span that the caller passed; keep that span alive while the value is used. Ranges of an item or a member are
/// relative to the whole lexical form.
/// </para>
/// <para>Limitation: only descriptors whose value type is one of the built-in shapes are supported; any other descriptor throws <see cref="NotSupportedException"/>. Name-list descriptors are not covered.</para>
/// </remarks>
public static class XsdValueMaterializer
{
    /// <summary>Parses a lexical form with a descriptor into a tagged value.</summary>
    /// <param name="descriptor">The datatype. A list gives its <see cref="XsdList"/> and a union its <see cref="XsdUnion"/> view; use <see cref="MaterializeItems"/> and <see cref="MaterializeMember"/> for the typed content.</param>
    /// <param name="lexical">The lexical form.</param>
    /// <returns>The value, or the error and offset of the descriptor.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="descriptor"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">The descriptor has no supported value shape.</exception>
    public static ParseResult<XsdValue> Materialize(IDatatypeDescriptor descriptor, ReadOnlySpan<char> lexical)
    {
        ArgumentNullException.ThrowIfNull(descriptor);

        return descriptor switch
        {
            IDatatypeDescriptor<bool> t => Wrap(t.Parse(lexical), static v => XsdValue.From(v)),
            IDatatypeDescriptor<float> t => Wrap(t.Parse(lexical), static v => XsdValue.From(v)),
            IDatatypeDescriptor<double> t => Wrap(t.Parse(lexical), static v => XsdValue.From(v)),
            IDatatypeDescriptor<XsdInteger> t => Wrap(t.Parse(lexical), static v => XsdValue.From(v)),
            IDatatypeDescriptor<XsdDecimal> t => Wrap(t.Parse(lexical), static v => XsdValue.From(v)),
            IDatatypeDescriptor<XsdDateTime> t => Wrap(t.Parse(lexical), static v => XsdValue.From(v)),
            IDatatypeDescriptor<XsdDuration> t => Wrap(t.Parse(lexical), static v => XsdValue.From(v)),
            IDatatypeDescriptor<XsdBinary> t => Wrap(t.Parse(lexical), static v => XsdValue.From(v)),
            IDatatypeDescriptor<XsdString> t => Wrap(t.Parse(lexical), static v => XsdValue.From(v)),
            IDatatypeDescriptor<TextRange> t => Wrap(t.Parse(lexical), static v => XsdValue.From(v)),
            ListDescriptor t => Wrap(t.Parse(lexical), static v => XsdValue.From(v)),
            UnionDescriptor t => Wrap(t.Parse(lexical), static v => XsdValue.From(v)),
            _ => throw new NotSupportedException(
                $"The datatype '{descriptor.Name}' has no supported value shape for materialization."
            ),
        };
    }

    /// <summary>Materializes one item of a list.</summary>
    /// <param name="list">The list datatype. An item of a union type yields the value of its accepting member.</param>
    /// <param name="lexical">The whole lexical form of the list.</param>
    /// <param name="itemIndex">The zero-based index of the item.</param>
    /// <returns>The item value with view ranges relative to <paramref name="lexical"/>; <see cref="DatatypeError.InvalidListItem"/> when there is no such item, otherwise the error of the item type with an offset in <paramref name="lexical"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="list"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="itemIndex"/> is negative.</exception>
    /// <exception cref="NotSupportedException">The item type has no supported value shape.</exception>
    public static ParseResult<XsdValue> MaterializeItem(ListDescriptor list, ReadOnlySpan<char> lexical, int itemIndex)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentOutOfRangeException.ThrowIfLessThan(itemIndex, 0);

        var cursor = new XsdListCursor(new TextRange(0, lexical.Length));
        TextRange item = default;
        for (var i = 0; i <= itemIndex; i++)
        {
            if (!cursor.TryNext(lexical, out item))
            {
                return new ParseResult<XsdValue>(DatatypeError.InvalidListItem, lexical.Length);
            }
        }

        return ItemValue(list.ItemType, lexical, item);
    }

    /// <summary>Materializes every item of a list into a caller-provided buffer, so the allocation is bounded by the buffer.</summary>
    /// <param name="list">The list datatype.</param>
    /// <param name="lexical">The whole lexical form of the list.</param>
    /// <param name="destination">The buffer for the items, in order.</param>
    /// <returns>The number of items written; <see cref="DatatypeError.Overflow"/> when the buffer is too small, otherwise the error of the first invalid item.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="list"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">The item type has no supported value shape.</exception>
    public static ParseResult<int> MaterializeItems(
        ListDescriptor list,
        ReadOnlySpan<char> lexical,
        Span<XsdValue> destination
    )
    {
        ArgumentNullException.ThrowIfNull(list);

        var cursor = new XsdListCursor(new TextRange(0, lexical.Length));
        var count = 0;
        while (cursor.TryNext(lexical, out var item))
        {
            if (count == destination.Length)
            {
                return new ParseResult<int>(DatatypeError.Overflow, item.Offset);
            }

            var value = ItemValue(list.ItemType, lexical, item);
            if (!value.Success)
            {
                return new ParseResult<int>(value.Error, value.ErrorOffset);
            }

            destination[count++] = value.Value;
        }

        return new ParseResult<int>(count);
    }

    /// <summary>Materializes a union value through the first member that accepts it.</summary>
    /// <param name="union">The union datatype.</param>
    /// <param name="lexical">The lexical form.</param>
    /// <param name="memberIndex">The zero-based index of the accepting member, -1 when none accepts.</param>
    /// <returns>The value of the member; a list or union member gives its view; <see cref="DatatypeError.NoUnionMember"/> when none accepts.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="union"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">The accepting member has no supported value shape.</exception>
    public static ParseResult<XsdValue> MaterializeMember(
        UnionDescriptor union,
        ReadOnlySpan<char> lexical,
        out int memberIndex
    )
    {
        ArgumentNullException.ThrowIfNull(union);

        if (!union.TryGetMemberIndex(lexical, out memberIndex))
        {
            return new ParseResult<XsdValue>(DatatypeError.NoUnionMember, 0);
        }

        return Materialize(union.Members[memberIndex], lexical);
    }

    private static ParseResult<XsdValue> ItemValue(
        IDatatypeDescriptor itemType,
        ReadOnlySpan<char> lexical,
        TextRange item
    )
    {
        var slice = item.Slice(lexical);
        var result = itemType is UnionDescriptor union
            ? MaterializeMember(union, slice, out _)
            : Materialize(itemType, slice);
        return result.Success
            ? new ParseResult<XsdValue>(result.Value.Shift(item.Offset))
            : new ParseResult<XsdValue>(result.Error, item.Offset + result.ErrorOffset);
    }

    private static ParseResult<XsdValue> Wrap<T>(ParseResult<T> parsed, Func<T, XsdValue> map) =>
        parsed.Success
            ? new ParseResult<XsdValue>(map(parsed.Value))
            : new ParseResult<XsdValue>(parsed.Error, parsed.ErrorOffset);
}
