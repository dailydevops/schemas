namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Buffers;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.ContextItem;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Calls the named templates for one run (XSLT 2.0 section 10.1, #15). A call checks cancellation and the depth, binds the schema-level
/// slots the template reads, saves the slots of the template, binds the parameters (a supplied value converted to the type of the
/// parameter, a tunnel value of the call chain, or the default), runs the body in the frame of the caller, so with the focus of the
/// caller and into its sink, and restores the slots. The tunnel parameters of the call join those of the caller for the duration of the
/// call, so a template that the body calls sees them too. Not thread-safe: one caller per run.
/// </summary>
/// <remarks>
/// Limitations: the depth counter is the one of the template calls only, with the limit of the stylesheet function calls, so a run that
/// nests both is bounded by the sum of the two limits (design #150 EP-16); the tunnel parameters pass through a stylesheet function
/// that calls a template, where the specification starts the function with none.
/// </remarks>
internal sealed class XsltTemplateCaller
{
    private readonly IXsltFunctionRun _run;
    private readonly ISlotBinder _binder;
    private readonly int _maxDepth;
    private Dictionary<string, XdmSequence>? _tunnel;

    /// <summary>Initializes a new instance of the <see cref="XsltTemplateCaller"/> class.</summary>
    /// <param name="table">The named templates that won the import precedence.</param>
    /// <param name="run">The run that holds the slot values.</param>
    /// <param name="binder">The binder of the schema-level slots of the run.</param>
    /// <param name="maxDepth">The limit of nested calls, 1 to <see cref="XsltFunctionCaller.MaxDepthCeiling"/>.</param>
    internal XsltTemplateCaller(
        XsltTemplateTable table,
        IXsltFunctionRun run,
        ISlotBinder binder,
        int maxDepth = XsltFunctionCaller.DefaultMaxDepth
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(binder);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDepth, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxDepth, XsltFunctionCaller.MaxDepthCeiling);

        Table = table;
        _run = run;
        _binder = binder;
        _maxDepth = maxDepth;
    }

    /// <summary>Gets the named templates.</summary>
    internal XsltTemplateTable Table { get; }

    /// <summary>Gets the number of calls that are active now.</summary>
    internal int Depth { get; private set; }

    /// <summary>Calls a template.</summary>
    /// <param name="template">The template.</param>
    /// <param name="frame">The frame of the caller; the body runs in it.</param>
    /// <param name="sink">The sink that receives the result of the body.</param>
    /// <param name="arguments">The evaluated <c>xsl:with-param</c> values.</param>
    /// <returns><see cref="QueryStatus.Problem"/> when a conversion, the body, or a limit failed; the problem is on the frame or the run.</returns>
    /// <exception cref="OperationCanceledException">The token of the frame is canceled.</exception>
    internal QueryStatus TryCall(
        XsltTemplateComponent template,
        XsltFrame frame,
        ISequenceSink sink,
        XsltTemplateArgument[] arguments
    )
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(arguments);

        frame.CancellationToken.ThrowIfCancellationRequested();
        if (Depth >= _maxDepth)
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationLimitStop,
                    $"The limit of {_maxDepth} nested calls of named templates was reached in a call of '{template.DisplayName}'.",
                    template.Location
                )
            );
        }

        Depth++;
        var saved = template.SlotCount == 0 ? null : ArrayPool<SavedSlot>.Shared.Rent(template.SlotCount);
        var inherited = _tunnel;
        var focus = frame.Focus;
        try
        {
            Save(template, saved);
            if (_binder.EnsureBound(template.ReferencedSlots) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            _tunnel = Join(inherited, arguments);
            if (
                template.ContextItem is { } contextItem
                && !contextItem.TryCheck(frame.Focus, template.DisplayName, out var problem)
            )
            {
                return frame.Fail(problem);
            }

            // use="absent": the parameter defaults and the body run without a context item.
            if (template.ContextItem is { Use: XsltContextItemUse.Absent })
            {
                frame.Focus = default;
            }

            var status = Bind(template, frame, sink, arguments);
            if (status != QueryStatus.Ok)
            {
                return status;
            }

            return template.Body.TryExecute(frame, sink);
        }
        finally
        {
            frame.Focus = focus;
            _tunnel = inherited;
            Restore(template, saved);
            Depth--;
        }
    }

    // The tunnel parameters of the call replace those of the same name that the caller passed on.
    private static Dictionary<string, XdmSequence>? Join(
        Dictionary<string, XdmSequence>? inherited,
        XsltTemplateArgument[] arguments
    )
    {
        var joined = inherited;
        foreach (var argument in arguments)
        {
            if (!argument.Tunnel)
            {
                continue;
            }

            if (ReferenceEquals(joined, inherited))
            {
                joined = inherited is null
                    ? []
                    : new Dictionary<string, XdmSequence>(inherited, StringComparer.Ordinal);
            }

            joined![argument.Key] = argument.Value;
        }

        return joined;
    }

    private QueryStatus Bind(
        XsltTemplateComponent template,
        XsltFrame frame,
        ISequenceSink sink,
        XsltTemplateArgument[] arguments
    )
    {
        foreach (var parameter in template.Parameters)
        {
            if (!TryFind(parameter, arguments, out var value))
            {
                if (parameter.Default is not { } fallback)
                {
                    return frame.Fail(
                        new SchematronProblem(
                            SchematronDiagnosticCodes.EvaluationFailed,
                            $"The required {(parameter.Tunnel ? "tunnel " : string.Empty)}parameter '{parameter.Name}' of the template '{template.DisplayName}' was not supplied (XTDE0700).",
                            parameter.Location,
                            "XTDE0700"
                        )
                    );
                }

                if (fallback.TryEvaluate(frame, sink, out value) == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }
            }
            else if (parameter.Type is { } type && !type.TryConvert(in value, out value, out var diagnostic))
            {
                return frame.Fail(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.EvaluationFailed,
                        $"The argument '{parameter.Name}' of the template '{template.DisplayName}' does not match the required type '{type.Text}' (XTTE0590): {diagnostic.Message}",
                        parameter.Location,
                        diagnostic.Code
                    )
                );
            }

            _run.SetValue(parameter.Slot, in value);
        }

        return QueryStatus.Ok;
    }

    private bool TryFind(XsltTemplateParameter parameter, XsltTemplateArgument[] arguments, out XdmSequence value)
    {
        if (parameter.Tunnel)
        {
            value = XdmSequence.Empty;
            return _tunnel is not null && _tunnel.TryGetValue(parameter.Key, out value);
        }

        foreach (var argument in arguments)
        {
            if (!argument.Tunnel && string.Equals(argument.Key, parameter.Key, StringComparison.Ordinal))
            {
                value = argument.Value;
                return true;
            }
        }

        value = XdmSequence.Empty;
        return false;
    }

    private void Save(XsltTemplateComponent template, SavedSlot[]? saved)
    {
        for (var i = 0; saved is not null && i < template.SlotCount; i++)
        {
            saved[i] = _run.TryGetValue(template.SlotBase + i, out var value) ? new SavedSlot(true, value) : default;
        }
    }

    private void Restore(XsltTemplateComponent template, SavedSlot[]? saved)
    {
        if (saved is null)
        {
            return;
        }

        for (var i = 0; i < template.SlotCount; i++)
        {
            if (saved[i].Bound)
            {
                var value = saved[i].Value;
                _run.SetValue(template.SlotBase + i, in value);
            }
            else
            {
                _run.ClearValue(template.SlotBase + i);
            }
        }

        // Cleared, because a pooled array must not keep the values of a call alive.
        ArrayPool<SavedSlot>.Shared.Return(saved, clearArray: true);
    }

    private readonly struct SavedSlot
    {
        internal SavedSlot(bool bound, XdmSequence value)
        {
            Bound = bound;
            Value = value;
        }

        internal bool Bound { get; }

        internal XdmSequence Value { get; }
    }
}
