namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>xsl:map</c>: runs the constructor, requires every item to be a map, and pushes the union; a shared key is XTDE3365.</summary>
internal sealed class XsltMapExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly XsltBodyExecutable _body;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    internal XsltMapExecutable(XsltBodyExecutable body, int slotEnd, DocumentLocation location)
    {
        ArgumentNullException.ThrowIfNull(body);

        _body = body;
        SlotEnd = slotEnd;
        _location = location;
        _slots = new SlotSet().Add(body).ToArray();
    }

    /// <inheritdoc />
    public ReadOnlySpan<int> ReferencedSlots => _slots;

    /// <inheritdoc />
    public int SlotEnd { get; }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        // The constructor can build nodes (an error here), so it runs into an item sink on the name table of a temporary tree of the output sink.
        if (!ConstructionOutput.TryBeginTree(frame, sink, _location, out var probe))
        {
            return QueryStatus.Problem;
        }

        var items = new ItemSequenceSink(probe.Names);
        _ = sink.EndTree(probe);
        if (_body.TryExecute(frame, items) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        var constructed = items.Result;
        var merged = XdmMap.Empty;
        for (var i = 0; i < constructed.Count; i++)
        {
            if (!constructed[i].TryGetFunction(out var function) || function is not XdmMap map)
            {
                return NotMap(frame);
            }

            foreach (var entry in map.Entries())
            {
                if (merged.TryGetEntry(entry.Key, out _))
                {
                    return ConstructionOutput.Error(
                        frame,
                        _location,
                        "XTDE3365",
                        "Two entries of xsl:map have the same key."
                    );
                }

                merged = merged.Put(entry.Key, entry.Value);
            }
        }

        sink.Item(XdmItem.FromFunction(merged));
        return ConstructionOutput.Surface(frame, sink, _location);
    }

    private QueryStatus NotMap(XsltFrame frame) =>
        ConstructionOutput.Error(frame, _location, "XTTE3375", "The content of xsl:map must produce maps only.");
}
