namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using System.Diagnostics;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// One compiled <c>xsl:sort</c>: the key expression, the direction, and whether the values are compared as strings
/// (<c>data-type="text"</c>). It does nothing when executed, because the instruction that holds the sort key specification
/// (<c>xsl:for-each</c>, <c>xsl:for-each-group</c>, and <c>xsl:apply-templates</c>) applies it with <see cref="XsltSorter"/>.
/// </summary>
internal sealed class XsltSortKey : XsltExecutable, IXsltSlotReader
{
    private readonly int[] _slots;

    internal XsltSortKey(
        QueryExpression? select,
        XsltBodyExecutable? body,
        int slotEnd,
        bool descending,
        bool asText,
        bool asNumber,
        DocumentLocation location,
        XsltSortAttributes? attributes = null,
        XPathCollation? collation = null,
        bool composite = false
    )
    {
        Debug.Assert(select is null != body is null, "Exactly one of select and body is set.");
        Select = select;
        Body = body;
        SlotEnd = slotEnd;
        Descending = descending;
        AsText = asText;
        AsNumber = asNumber;
        Location = location;
        Attributes = attributes;
        Collation = collation;
        Composite = composite;
        var slots = new SlotSet();
        if (select is not null)
        {
            _ = slots.Add(select);
        }
        else
        {
            _ = slots.Add(body!.ReferencedSlots);
        }

        if (attributes is not null)
        {
            _ = slots.Add(attributes.ReferencedSlots);
        }

        _slots = slots.ToArray();
    }

    /// <summary>Gets the key expression, evaluated with the focus of the initial sequence; <see langword="null"/> for a key given as a sequence constructor.</summary>
    internal QueryExpression? Select { get; }

    /// <summary>Gets the sequence constructor that computes the key, run with the focus of the initial sequence; <see langword="null"/> for a key with a select expression.</summary>
    internal XsltBodyExecutable? Body { get; }

    /// <summary>Gets the end of the slots the sequence constructor of the key uses.</summary>
    internal int SlotEnd { get; }

    /// <summary>Gets a value indicating whether the key values are converted to numbers (<c>data-type="number"</c>).</summary>
    internal bool AsNumber { get; }

    /// <summary>Gets the highest slot end of the keys, so an instruction reserves the slots of the sequence constructors of its keys.</summary>
    /// <param name="keys">The keys.</param>
    /// <param name="slotEnd">The slot end of the instruction itself.</param>
    /// <returns>The larger slot end.</returns>
    internal static int MaxSlotEnd(XsltSortKey[] keys, int slotEnd)
    {
        foreach (var key in keys)
        {
            slotEnd = Math.Max(slotEnd, key.SlotEnd);
        }

        return slotEnd;
    }

    /// <summary>Gets a value indicating whether the order is descending.</summary>
    internal bool Descending { get; }

    /// <summary>Gets a value indicating whether the key values are converted to strings before they are compared.</summary>
    internal bool AsText { get; }

    /// <summary>Gets the attributes that have an attribute value template with an expression, or <see langword="null"/> for none.</summary>
    internal XsltSortAttributes? Attributes { get; }

    /// <summary>Gets the default collation that orders the text values, <see langword="null"/> for the codepoint collation or for a collation attribute.</summary>
    internal XPathCollation? Collation { get; }

    /// <summary>Gets a value indicating whether the key is a sequence of atomic items compared item by item (XSLT 4.0, <c>xslt4</c> binding).</summary>
    internal bool Composite { get; }

    /// <summary>Gets the location of the <c>xsl:sort</c> element, for a problem.</summary>
    internal DocumentLocation Location { get; }

    /// <inheritdoc />
    public ReadOnlySpan<int> ReferencedSlots => _slots;

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        return QueryStatus.Ok;
    }
}
