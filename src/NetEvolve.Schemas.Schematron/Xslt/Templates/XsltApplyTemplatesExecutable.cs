namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

/// <summary>
/// A compiled <c>xsl:apply-templates</c> (XSLT 2.0 section 6.4): it evaluates <see langword="select"/> in the focus of the caller into a
/// bounded buffer, sorts it when sort keys are present, evaluates the <c>xsl:with-param</c> values once in the same focus, and hands
/// the items in order to the template caller of the run, which chooses a template per node and runs it into the same sink.
/// </summary>
internal sealed class XsltApplyTemplatesExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly QueryExpression _select;
    private readonly XsltSortKey[] _keys;
    private readonly XsltCallArgument[] _arguments;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;
    private readonly string _mode;

    internal XsltApplyTemplatesExecutable(
        QueryExpression select,
        XsltSortKey[] keys,
        XsltCallArgument[] arguments,
        int slotEnd,
        DocumentLocation location,
        string mode = XsltModes.Default
    )
    {
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(arguments);

        _select = select;
        _keys = keys;
        _arguments = arguments;
        SlotEnd = slotEnd;
        _location = location;
        _mode = mode;
        var slots = new SlotSet().Add(select);
        foreach (var key in keys)
        {
            _ = slots.Add(key);
        }

        foreach (var argument in arguments)
        {
            _ = slots.Add(argument.Value.ReferencedSlots);
        }

        _slots = slots.ToArray();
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

        if (
            frame.Run is not IXsltFunctionRun run
            || run.FunctionCalls is not XsltFunctionHost { Templates: { } caller }
        )
        {
            return ConstructionOutput.Unsupported(frame, _location, "The run cannot apply templates.");
        }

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
                    $"The select of xsl:apply-templates has more than the limit of {frame.MaxSequenceLength} items.",
                    _location
                )
            );
        }

        var order = Array.Empty<int>();
        if (_keys.Length > 0 && XsltSorter.TrySort(frame, _keys, items, out order) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        // The values are all evaluated before the templates bind their slots, which may overlap the slots of the caller.
        var values = _arguments.Length == 0 ? [] : new XsltTemplateArgument[_arguments.Length];
        for (var i = 0; i < values.Length; i++)
        {
            var argument = _arguments[i];
            if (argument.Value.TryEvaluate(frame, sink, out var value) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            values[i] = new XsltTemplateArgument(argument.Key, argument.Tunnel, value);
        }

        return caller.TryApply(frame, sink, items, _keys.Length == 0 ? null : order, values, _location, _mode);
    }
}
