namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Streaming;
using NetEvolve.Schemas.Schematron.Xslt.Streaming.Interop;

/// <summary>
/// <c>xsl:iterate</c>: evaluates <see langword="select"/> into a bounded buffer, binds the initial parameter values with the focus of
/// the caller, and runs the body once per item with the focus (item, position, size). After a body, <c>xsl:break</c> ends the loop
/// and <c>xsl:next-iteration</c> binds the new parameter values, all at once; when the items are used up the completion runs without
/// a focus. Every iteration is a cancellation point (design #150 EP-16), and the focus of the caller and the signal channel of an
/// enclosing loop are restored when the loop ends, also when it fails.
/// </summary>
internal sealed class XsltIterateExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots, IXsltStreamedLoop
{
    private readonly QueryExpression _select;
    private readonly int[] _parameterSlots;
    private readonly QueryExpression[] _initialValues;
    private readonly XsltBodyExecutable _body;
    private readonly QueryExpression? _completionSelect;
    private readonly XsltBodyExecutable? _completionBody;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    internal XsltIterateExecutable(
        QueryExpression select,
        int[] parameterSlots,
        QueryExpression[] initialValues,
        XsltBodyExecutable body,
        QueryExpression? completionSelect,
        XsltBodyExecutable? completionBody,
        int slotEnd,
        DocumentLocation location
    )
    {
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(parameterSlots);
        ArgumentNullException.ThrowIfNull(initialValues);
        ArgumentNullException.ThrowIfNull(body);

        _select = select;
        _parameterSlots = parameterSlots;
        _initialValues = initialValues;
        _body = body;
        _completionSelect = completionSelect;
        _completionBody = completionBody;
        _location = location;
        SlotEnd = slotEnd;
        var slots = new SlotSet().Add(select).Add(body).Add(completionSelect).Add(completionBody);
        foreach (var value in initialValues)
        {
            _ = slots.Add(value);
        }

        _slots = slots.ToArray();
    }

    /// <inheritdoc />
    public ReadOnlySpan<int> ReferencedSlots => _slots;

    /// <inheritdoc />
    public int SlotEnd { get; }

    internal QueryExpression Select => _select;

    /// <inheritdoc />
    public QueryStatus TryExecuteStreamed(XsltFrame frame, ISequenceSink sink, StreamedDocumentReader document)
    {
        if (TryBindInitial(frame) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        var outer = frame.Focus;
        var outerIteration = frame.Iteration;
        var iteration = new XsltIteration(_parameterSlots.Length);
        frame.Iteration = iteration;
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
                    if (RunBody(frame, sink, iteration) == QueryStatus.Problem)
                    {
                        return QueryStatus.Problem;
                    }

                    if (iteration.Broke)
                    {
                        return QueryStatus.Ok;
                    }
                }
            }

            return document.Failed ? QueryStatus.Problem : Complete(frame, sink);
        }
        finally
        {
            frame.Focus = outer;
            frame.Iteration = outerIteration;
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
            return QueryStatus.Problem;
        }

        if (items.Overflow)
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationLimitStop,
                    $"The select of xsl:iterate has more than the limit of {frame.MaxSequenceLength} items.",
                    _location
                )
            );
        }

        if (TryBindInitial(frame) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        var outer = frame.Focus;
        var outerIteration = frame.Iteration;
        var iteration = new XsltIteration(_parameterSlots.Length);
        frame.Iteration = iteration;
        try
        {
            for (var i = 0; i < items.Count; i++)
            {
                frame.CancellationToken.ThrowIfCancellationRequested();
                var item = items.Get(i);
                frame.Focus = QueryFocus.ForItem(in item, i + 1, -1, items);
                if (RunBody(frame, sink, iteration) == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }

                if (iteration.Broke)
                {
                    return QueryStatus.Ok;
                }
            }

            return Complete(frame, sink);
        }
        finally
        {
            frame.Focus = outer;
            frame.Iteration = outerIteration;
        }
    }

    private QueryStatus TryBindInitial(XsltFrame frame)
    {
        for (var i = 0; i < _parameterSlots.Length; i++)
        {
            if (frame.Run.TryBindVariable(_parameterSlots[i], _initialValues[i], frame.Focus) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }
        }

        return QueryStatus.Ok;
    }

    // One iteration: the body and, unless it broke out of the loop, the new parameter values.
    private QueryStatus RunBody(XsltFrame frame, ISequenceSink sink, XsltIteration iteration)
    {
        iteration.Reset();
        if (_body.TryExecute(frame, sink) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        return iteration.Broke ? QueryStatus.Ok : TryBindNext(frame, iteration);
    }

    // A parameter that next-iteration did not supply keeps its value (and without xsl:next-iteration none changes).
    private QueryStatus TryBindNext(XsltFrame frame, XsltIteration iteration)
    {
        for (var j = 0; j < _parameterSlots.Length; j++)
        {
            if (!iteration.Supplied[j])
            {
                continue;
            }

            if (frame.Run is not IXsltFunctionRun run)
            {
                return ConstructionOutput.Unsupported(
                    frame,
                    _location,
                    "The run cannot hold the new parameter values of xsl:next-iteration."
                );
            }

            run.SetValue(_parameterSlots[j], in iteration.Values[j]);
        }

        return QueryStatus.Ok;
    }

    // The completion has no focus: its context item is absent (XSLT 3.0 section 8.1).
    private QueryStatus Complete(XsltFrame frame, ISequenceSink sink)
    {
        frame.Focus = default;
        if (_completionSelect is not null)
        {
            return frame.Run.TryEvaluate(_completionSelect, frame.Focus, sink);
        }

        return _completionBody is null ? QueryStatus.Ok : _completionBody.TryExecute(frame, sink);
    }
}
