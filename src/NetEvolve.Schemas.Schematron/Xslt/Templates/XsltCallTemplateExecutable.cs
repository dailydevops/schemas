namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// A compiled <c>xsl:call-template</c> (XSLT 2.0 section 10.1): it evaluates the <c>xsl:with-param</c> values in the focus of the
/// caller, then hands the template and the values to the template caller of the run, which runs the body with the same focus into
/// the same sink.
/// </summary>
internal sealed class XsltCallTemplateExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly XPathQName _name;
    private readonly string _owner;
    private readonly string _displayName;
    private readonly XsltCallArgument[] _arguments;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    internal XsltCallTemplateExecutable(
        XPathQName name,
        string displayName,
        XsltCallArgument[] arguments,
        int slotEnd,
        DocumentLocation location,
        string owner = ""
    )
    {
        ArgumentNullException.ThrowIfNull(displayName);
        ArgumentNullException.ThrowIfNull(arguments);

        _name = name;
        _owner = owner;
        _displayName = displayName;
        _arguments = arguments;
        SlotEnd = slotEnd;
        _location = location;
        var set = new SlotSet();
        foreach (var argument in arguments)
        {
            _ = set.Add(argument.Value.ReferencedSlots);
        }

        _slots = set.ToArray();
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
            return ConstructionOutput.Unsupported(
                frame,
                _location,
                $"The run cannot call the template '{_displayName}'."
            );
        }

        if (!caller.Table.TryGet(in _name, out var template, _owner))
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    $"The template '{_displayName}' is not declared (XTSE0650).",
                    _location,
                    "XTSE0650"
                )
            );
        }

        // The values are all evaluated before the call binds the slots of the template, which may overlap the slots of the caller.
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

        return caller.TryCall(template, frame, sink, values);
    }
}
