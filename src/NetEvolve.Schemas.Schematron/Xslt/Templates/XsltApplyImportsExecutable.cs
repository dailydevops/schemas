namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

/// <summary>
/// A compiled <c>xsl:apply-imports</c> (XSLT 2.0 section 6.6) or <c>xsl:next-match</c> (section 6.7): it evaluates the <c>xsl:with-param</c>
/// values in the focus of the caller, then hands them to the template caller of the run, which applies the imported rules, or the next
/// matching rule, to the context node.
/// </summary>
internal sealed class XsltApplyImportsExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly XsltCallArgument[] _arguments;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;
    private readonly bool _nextMatch;
    private readonly bool _passOn;

    internal XsltApplyImportsExecutable(
        XsltCallArgument[] arguments,
        int slotEnd,
        bool nextMatch,
        DocumentLocation location,
        bool passOn = false
    )
    {
        ArgumentNullException.ThrowIfNull(arguments);

        _arguments = arguments;
        SlotEnd = slotEnd;
        _nextMatch = nextMatch;
        _location = location;
        _passOn = passOn;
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
                _nextMatch ? "The run cannot apply the next match." : "The run cannot apply imports."
            );
        }

        // The values are all evaluated before the rule binds its slots, which may overlap the slots of the caller.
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

        return _nextMatch
            ? caller.TryNextMatch(frame, sink, values, _location, _passOn)
            : caller.TryApplyImports(frame, sink, values, _location, _passOn);
    }
}
