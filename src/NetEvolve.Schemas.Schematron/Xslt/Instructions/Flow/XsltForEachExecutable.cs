namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Streaming;
using NetEvolve.Schemas.Schematron.Xslt.Streaming.Interop;

/// <summary>
/// <c>xsl:for-each</c>: evaluates <see langword="select"/> with the focus of the frame into a bounded buffer, sorts it when sort keys
/// are present, and runs the body once per item with the focus (item, position in the sorted sequence, size). The size is left at -1
/// and answered by the buffer when <c>last()</c> asks for it (design #150 RD-7). Every iteration is a cancellation point
/// (design #150 EP-16), and the focus of the caller is restored when the loop ends, also when it fails.
/// </summary>
internal sealed class XsltForEachExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots, IXsltStreamedLoop
{
    private readonly QueryExpression _select;
    private readonly XsltSortKey[] _keys;
    private readonly XsltBodyExecutable _body;
    private readonly string? _separator;
    private readonly AttributeValueTemplate? _separatorTemplate;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;
    private readonly string? _invalidCode;

    internal XsltForEachExecutable(
        QueryExpression select,
        XsltSortKey[] keys,
        XsltBodyExecutable body,
        int slotEnd,
        string? separator,
        AttributeValueTemplate? separatorTemplate,
        DocumentLocation location,
        string? invalidCode = null
    )
    {
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(body);

        _select = select;
        _keys = keys;
        _body = body;
        _separator = separator;
        _separatorTemplate = separatorTemplate;
        _location = location;
        _invalidCode = invalidCode;
        SlotEnd = XsltSortKey.MaxSlotEnd(keys, slotEnd);
        var slots = new SlotSet()
            .Add(select)
            .Add(body)
            .Add(separatorTemplate is null ? default : separatorTemplate.ReferencedSlots);
        foreach (var key in keys)
        {
            _ = slots.Add(key);
        }

        _slots = slots.ToArray();
    }

    /// <inheritdoc />
    public ReadOnlySpan<int> ReferencedSlots => _slots;

    /// <inheritdoc />
    public int SlotEnd { get; }

    internal QueryExpression Select => _select;

    internal XsltBodyExecutable Body => _body;

    // The analysis allows no sort keys, no separator, and no last() in a streamed loop.
    /// <inheritdoc />
    public QueryStatus TryExecuteStreamed(XsltFrame frame, ISequenceSink sink, StreamedDocumentReader document)
    {
        var outer = frame.Focus;
        try
        {
            var position = 0;
            while (document.MoveNext(out var burst))
            {
                using var items = new ItemBuffer(frame.MaxSequenceLength);
                if (frame.Run.TryEvaluate(_select, burst, items) == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }

                for (var i = 0; i < items.Count; i++)
                {
                    var item = items.Get(i);
                    frame.Focus = QueryFocus.ForItem(in item, ++position, -1, items);
                    if (_body.TryExecute(frame, sink) == QueryStatus.Problem)
                    {
                        return QueryStatus.Problem;
                    }
                }
            }

            return document.Failed ? QueryStatus.Problem : QueryStatus.Ok;
        }
        finally
        {
            frame.Focus = outer;
        }
    }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        using var items = new ItemBuffer(frame.MaxSequenceLength);
        if (frame.Run.TryEvaluate(_select, frame.Focus, items) == QueryStatus.Problem)
        {
            // xsl:source-document: the FODC0014 of the load is the type error of its validation attribute.
            return _invalidCode is not null && frame.Run.GetProblem() is { Constraint: "FODC0014" } invalid
                ? frame.Fail(
                    new SchematronProblem(
                        invalid.Code,
                        invalid.Message,
                        invalid.Location,
                        _invalidCode,
                        invalid.ErrorNamespace,
                        invalid.IsUncatchable
                    )
                )
                : QueryStatus.Problem;
        }

        if (items.Overflow)
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationLimitStop,
                    $"The select of xsl:for-each has more than the limit of {frame.MaxSequenceLength} items.",
                    _location
                )
            );
        }

        var order = Array.Empty<int>();
        if (_keys.Length > 0 && XsltSorter.TrySort(frame, _keys, items, out order) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        // The separator is an attribute value template of the focus of the instruction, evaluated once (XSLT 4.0 for-each-separator).
        var separator = _separator;
        if (
            _separatorTemplate is not null
            && _separatorTemplate.TryEvaluate(frame, in _location, out separator) == QueryStatus.Problem
        )
        {
            return QueryStatus.Problem;
        }

        var outer = frame.Focus;
        try
        {
            for (var i = 0; i < items.Count; i++)
            {
                frame.CancellationToken.ThrowIfCancellationRequested();
                var item = items.Get(_keys.Length == 0 ? i : order[i]);
                if (i > 0 && separator is not null)
                {
                    sink.Text(separator.AsSpan());
                }

                frame.Focus = QueryFocus.ForItem(in item, i + 1, -1, items);
                if (_body.TryExecute(frame, sink) == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }
            }

            return QueryStatus.Ok;
        }
        finally
        {
            frame.Focus = outer;
        }
    }
}
