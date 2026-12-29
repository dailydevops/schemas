namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Evaluation.Comparison;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Sorts a sequence by a sort key specification (XSLT 2.0 section 13.1): every key is evaluated once per item with the focus of the
/// initial sequence, atomized, and compared by the XPath rules for its type (numbers with the promotion of XPath 2.0, strings by
/// codepoint, booleans), and the order is stable in both directions. An empty key sorts before every value, and NaN before every
/// other number. Instructions that take a sort key specification share this class.
/// </summary>
/// <remarks>
/// Limitation: two values are compared pairwise by the promotion of XPath 2.0, and not all by the most specific type to which every
/// value converts, so a mix of integers beyond 2^53 and doubles can order differently from the specification. The collation is the codepoint
/// collation, or the default collation of the scope for a key without a collation attribute (#1576); the collation attribute names the codepoint collation only (DEF-43, #55).
/// Keys of type xs:date, xs:dateTime, xs:time, or a duration are not sortable until the XPath package compares them (XP-26); a sort of two
/// such values raises XTDE1030. Under the <c>xslt4</c> binding a key is a sequence of atomic items that is compared item by item, and a
/// sequence that is a prefix of another sorts first (#2904); under the other bindings a key of more than one item is XTTE1020.
/// </remarks>
internal static class XsltSorter
{
    /// <summary>Computes the order of the items.</summary>
    /// <param name="frame">The frame; it evaluates the keys with its run and records a problem the instruction found.</param>
    /// <param name="keys">The sort keys, the primary key first.</param>
    /// <param name="items">The initial sequence; it answers <c>last()</c> for the key expressions.</param>
    /// <param name="order">The indexes of the items in sorted order when the status is <see cref="QueryStatus.Ok"/>.</param>
    /// <param name="beforeItem">
    /// Called with the index of an item before the keys of that item are evaluated, so that an instruction can bind what its keys read
    /// (<c>xsl:for-each-group</c> binds the current group and the grouping key of the group); <see langword="null"/> for none.
    /// </param>
    /// <returns><see cref="QueryStatus.Problem"/> when a key failed, has more than one item (XTTE1020), or two values cannot be compared (XTDE1030).</returns>
    internal static QueryStatus TrySort(
        XsltFrame frame,
        XsltSortKey[] keys,
        ItemBuffer items,
        out int[] order,
        Action<int>? beforeItem = null
    )
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(items);

        var count = items.Count;
        var width = keys.Length;
        order = new int[count];
        for (var i = 0; i < count; i++)
        {
            order[i] = i;
        }

        bool[]? descending = null;
        bool[]? asText = null;
        bool[]? asNumber = null;
        for (var k = 0; k < width; k++)
        {
            var sort = keys[k];
            if (sort.Attributes is not { } attributes)
            {
                continue;
            }

            if (descending is null || asText is null || asNumber is null)
            {
                descending = new bool[width];
                asText = new bool[width];
                asNumber = new bool[width];
                for (var j = 0; j < width; j++)
                {
                    descending[j] = keys[j].Descending;
                    asText[j] = keys[j].AsText;
                    asNumber[j] = keys[j].AsNumber;
                }
            }

            var location = sort.Location;
            if (
                attributes.TryResolve(frame, in location, out descending[k], out asText[k], out asNumber[k])
                == QueryStatus.Problem
            )
            {
                return QueryStatus.Problem;
            }
        }

        var values = new SortValue[count * width];
        using var key = NewKeyBuffer(frame, keys);
        for (var i = 0; i < count; i++)
        {
            var item = items.Get(i);
            var focus = QueryFocus.ForItem(in item, i + 1, -1, items);
            beforeItem?.Invoke(i);
            for (var k = 0; k < width; k++)
            {
                var status = TryEvaluateKey(
                    frame,
                    keys[k],
                    asText?[k] ?? keys[k].AsText,
                    asNumber?[k] ?? keys[k].AsNumber,
                    in focus,
                    key,
                    out values[(i * width) + k]
                );
                if (status == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }
            }
        }

        if (count < 2)
        {
            return QueryStatus.Ok;
        }

        var comparer = new KeyComparer(keys, descending, values);
        order = comparer.Sort(order);
        return comparer.Incomparable < 0
            ? QueryStatus.Ok
            : frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    "The values of a sort key cannot be compared with each other, because they are of types that the XPath lt operator does not compare (XTDE1030).",
                    keys[comparer.Incomparable].Location,
                    "XTDE1030"
                )
            );
    }

    /// <summary>Creates the buffer that receives one key value: one item, or up to the sequence limit when a key is composite (XSLT 4.0).</summary>
    /// <param name="frame">The frame, for the sequence limit.</param>
    /// <param name="keys">The keys that use the buffer.</param>
    /// <returns>The buffer.</returns>
    internal static ItemBuffer NewKeyBuffer(XsltFrame frame, XsltSortKey[] keys) =>
        new(Array.Exists(keys, static key => key.Composite) ? frame.MaxSequenceLength : 1);

    /// <summary>Evaluates one key for one item into a sort value; the problem is recorded on the frame.</summary>
    internal static QueryStatus TryEvaluateKey(
        XsltFrame frame,
        XsltSortKey sort,
        bool asText,
        bool asNumber,
        in QueryFocus focus,
        ItemBuffer buffer,
        out SortValue value
    )
    {
        value = SortValue.Empty;
        buffer.Reset();
        if (TryEvaluateSelect(frame, sort, in focus, buffer) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (buffer.Overflow)
        {
            return sort.Composite
                ? frame.Fail(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.EvaluationLimitStop,
                        $"A composite sort key has more than the limit of {frame.MaxSequenceLength} items.",
                        sort.Location
                    )
                )
                : frame.Fail(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.EvaluationFailed,
                        "A sort key value is a sequence of more than one item (XTTE1020).",
                        sort.Location,
                        "XTTE1020"
                    )
                );
        }

        if (buffer.Count == 0)
        {
            // Under data-type="number" the empty key is converted by fn:number, so it is NaN and not the empty key (XSLT 2.0 section 13.1.2).
            if (asNumber)
            {
                value = SortValue.Nan;
            }

            return QueryStatus.Ok;
        }

        var tail = buffer.Count > 1 ? new SortValue[buffer.Count - 1] : null;
        for (var n = 0; n < buffer.Count; n++)
        {
            var item = buffer.Get(n);
            if (!SortValue.TryCreate(in item, asText, asNumber, out var created))
            {
                return frame.Fail(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.EvaluationFailed,
                        $"A sort key value of kind {item.Kind} has no text form (no cast to xs:string).",
                        sort.Location
                    )
                );
            }

            if (n == 0)
            {
                value = created;
            }
            else
            {
                tail![n - 1] = created;
            }
        }

        if (tail is not null)
        {
            value = value.WithTail(tail);
        }

        return QueryStatus.Ok;
    }

    // A key with a sequence constructor runs it with the focus of the item; the focus of the caller is restored in every case.
    private static QueryStatus TryEvaluateSelect(
        XsltFrame frame,
        XsltSortKey sort,
        in QueryFocus focus,
        ItemBuffer buffer
    )
    {
        if (sort.Select is not null)
        {
            return frame.Run.TryEvaluate(sort.Select, in focus, buffer);
        }

        var outer = frame.Focus;
        frame.Focus = focus;
        // Temporary output state: no result document from inside a sort or merge key (XTDE1480).
        var documents = frame.ResultDocuments;
        frame.ResultDocuments = null;
        try
        {
            return sort.Body!.TryExecute(frame, buffer);
        }
        finally
        {
            frame.Focus = outer;
            frame.ResultDocuments = documents;
        }
    }

    /// <summary>Compares two key values by the rules of <c>xsl:sort</c>; the empty key is less than any value.</summary>
    /// <param name="x">The first value.</param>
    /// <param name="y">The second value.</param>
    /// <param name="comparable"><see langword="false"/> when the two values are of categories that are not comparable; the result is then 0.</param>
    /// <param name="collation">The collation of the text values, <see langword="null"/> for the codepoint collation.</param>
    /// <returns>A negative number, zero, or a positive number.</returns>
    internal static int Compare(in SortValue x, in SortValue y, out bool comparable, XPathCollation? collation = null)
    {
        var order = CompareItems(in x, in y, out comparable, collation);
        if (order != 0 || !comparable || (x.Tail is null && y.Tail is null))
        {
            return order;
        }

        // The heads are equal: the tails are compared item by item, and a sequence that is a prefix of another is the lesser (XSLT 4.0).
        var xTail = x.Tail ?? [];
        var yTail = y.Tail ?? [];
        var shared = Math.Min(xTail.Length, yTail.Length);
        for (var n = 0; n < shared; n++)
        {
            order = CompareItems(in xTail[n], in yTail[n], out comparable, collation);
            if (order != 0 || !comparable)
            {
                return order;
            }
        }

        return xTail.Length.CompareTo(yTail.Length);
    }

    private static int CompareItems(in SortValue x, in SortValue y, out bool comparable, XPathCollation? collation)
    {
        comparable = true;
        if (x.Category == SortCategory.Empty || y.Category == SortCategory.Empty)
        {
            return x.Category == y.Category ? 0
                : x.Category == SortCategory.Empty ? -1
                : 1;
        }

        if (x.Category != y.Category || x.Category == SortCategory.Other)
        {
            comparable = false;
            return 0;
        }

        return x.Category switch
        {
            SortCategory.Text => Math.Sign(
                collation is null ? CodepointComparison.Compare(x.Text!, y.Text!) : collation.Compare(x.Text!, y.Text!)
            ),
            SortCategory.Number => CompareNumbers(x.Item, y.Item),
            _ => BooleanComparison.Compare(ComparisonRelation.LessThan, x.Item, y.Item) ? -1
            : BooleanComparison.Compare(ComparisonRelation.GreaterThan, x.Item, y.Item) ? 1
            : 0,
        };
    }

    // NaN is equal to itself and less than any other number (XSLT 2.0 section 13.1.2); the XPath comparison orders it against nothing.
    private static int CompareNumbers(in XdmItem x, in XdmItem y)
    {
        var xNaN = IsNaN(in x);
        var yNaN = IsNaN(in y);
        if (xNaN || yNaN)
        {
            return xNaN == yNaN ? 0
                : xNaN ? -1
                : 1;
        }

        return NumericComparison.Compare(ComparisonRelation.LessThan, x, y) ? -1
            : NumericComparison.Compare(ComparisonRelation.GreaterThan, x, y) ? 1
            : 0;
    }

    private static bool IsNaN(in XdmItem item) =>
        item.Kind == XdmItemKind.XsDouble
            ? item.TryGetDouble(out var d) && double.IsNaN(d)
            : item.Kind == XdmItemKind.XsFloat && item.TryGetFloat(out var f) && float.IsNaN(f);

    /// <summary>Compares the items by their key values; a pair that cannot be compared counts as equal and is remembered.</summary>
    private sealed class KeyComparer
    {
        private readonly XsltSortKey[] _keys;
        private readonly bool[]? _descending;
        private readonly SortValue[] _values;

        internal KeyComparer(XsltSortKey[] keys, bool[]? descending, SortValue[] values)
        {
            _keys = keys;
            _descending = descending;
            _values = values;
        }

        /// <summary>Gets the index of the first key with two values that cannot be compared, or -1.</summary>
        internal int Incomparable { get; private set; } = -1;

        // A stable bottom-up merge sort: a right item goes first only when it is strictly less, so equal items keep their order in
        // both directions.
        internal int[] Sort(int[] order)
        {
            var count = order.Length;
            var from = order;
            var to = new int[count];
            for (var run = 1; run < count; run <<= 1)
            {
                for (var low = 0; low < count; low += 2 * run)
                {
                    var middle = Math.Min(low + run, count);
                    var high = Math.Min(low + (2 * run), count);
                    int left = low,
                        right = middle,
                        at = low;
                    while (left < middle && right < high)
                    {
                        to[at++] = Compare(from[right], from[left]) < 0 ? from[right++] : from[left++];
                    }

                    while (left < middle)
                    {
                        to[at++] = from[left++];
                    }

                    while (right < high)
                    {
                        to[at++] = from[right++];
                    }
                }

                (from, to) = (to, from);
            }

            return from;
        }

        private int Compare(int a, int b)
        {
            var width = _keys.Length;
            for (var k = 0; k < width; k++)
            {
                var order = CompareValues(_values[(a * width) + k], _values[(b * width) + k], k);
                if (order != 0)
                {
                    return (_descending?[k] ?? _keys[k].Descending) ? -order : order;
                }
            }

            return 0;
        }

        private int CompareValues(in SortValue x, in SortValue y, int key)
        {
            var order = XsltSorter.Compare(in x, in y, out var comparable, _keys[key].Collation);
            if (!comparable && Incomparable < 0)
            {
                Incomparable = key;
            }

            return order;
        }
    }
}
