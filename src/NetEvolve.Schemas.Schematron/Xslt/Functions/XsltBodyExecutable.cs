namespace NetEvolve.Schemas.Schematron.Xslt.Functions;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A compiled sequence constructor: its instructions run in order into one sink, and the first problem ends it. It reports the
/// slots its instructions read, for the function that binds them at entry.
/// </summary>
/// <remarks>
/// A constructor with <c>xsl:on-empty</c> or <c>xsl:on-non-empty</c> (XSLT 3.0 section 8.4) runs its ordinary instructions into an item
/// sink first and decides afterwards. Limitation: an attribute or namespace node of an ordinary instruction then has no element to
/// belong to and is the unsupported construct error (#814).
/// </remarks>
internal sealed class XsltBodyExecutable : XsltExecutable, IXsltSlotReader
{
    private readonly XsltExecutable[] _instructions;
    private readonly int[] _referencedSlots;
    private readonly bool _conditional;

    internal XsltBodyExecutable(XsltExecutable[] instructions)
    {
        ArgumentNullException.ThrowIfNull(instructions);

        _instructions = instructions;
        var slots = new List<int>();
        foreach (var instruction in instructions)
        {
            _conditional |= instruction is IXsltConditionalContent;
            if (instruction is IXsltSlotReader reader)
            {
                foreach (var slot in reader.ReferencedSlots)
                {
                    if (!slots.Contains(slot))
                    {
                        slots.Add(slot);
                    }
                }
            }
        }

        slots.Sort();
        _referencedSlots = slots.ToArray();
    }

    /// <inheritdoc />
    public ReadOnlySpan<int> ReferencedSlots => _referencedSlots;

    // The instructions in order.
    internal IReadOnlyList<XsltExecutable> Instructions => _instructions;

    // The instruction of a constructor that consists of exactly one.
    internal XsltExecutable? Single => _instructions.Length == 1 && !_conditional ? _instructions[0] : null;

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        if (_conditional)
        {
            return TryExecuteConditional(frame, sink);
        }

        for (var i = 0; i < _instructions.Length; i++)
        {
            if (_instructions[i].TryExecute(frame, sink) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }
        }

        return QueryStatus.Ok;
    }

    private QueryStatus TryExecuteConditional(XsltFrame frame, ISequenceSink sink)
    {
        IXsltConditionalContent? first = null;
        XsltExecutable? onEmpty = null;
        foreach (var instruction in _instructions)
        {
            if (instruction is IXsltConditionalContent conditional)
            {
                first ??= conditional;
                if (conditional.IsOnEmpty)
                {
                    onEmpty = instruction;
                }
            }
        }

        var location = first!.Location;
        if (!ConstructionOutput.TryNewItems(frame, sink, location, out var buffer))
        {
            return QueryStatus.Problem;
        }

        // Pass 1: the ordinary instructions; an xsl:on-non-empty only marks its place in the result.
        var marks = new int[_instructions.Length];
        for (var i = 0; i < _instructions.Length; i++)
        {
            if (_instructions[i] is IXsltConditionalContent)
            {
                marks[i] = buffer.Mark();
            }
            else if (_instructions[i].TryExecute(frame, buffer) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }
        }

        var result = buffer.Result;
        var populated = false;
        for (var i = 0; i < result.Count && !populated; i++)
        {
            var item = result[i];
            populated = !XsltVacuity.IsVacuous(in item);
        }

        if (!populated && onEmpty is not null)
        {
            return onEmpty.TryExecute(frame, sink);
        }

        // Pass 2: the ordinary items in order, with the xsl:on-non-empty results at their marks.
        var sent = 0;
        for (var i = 0; i < _instructions.Length && populated; i++)
        {
            if (_instructions[i] is IXsltConditionalContent { IsOnEmpty: false })
            {
                Forward(result, ref sent, marks[i], sink);
                if (_instructions[i].TryExecute(frame, sink) == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }
            }
        }

        Forward(result, ref sent, result.Count, sink);
        return ConstructionOutput.Surface(frame, sink, location);
    }

    private static void Forward(XdmSequence result, ref int sent, int end, ISequenceSink sink)
    {
        for (; sent < end; sent++)
        {
            var item = result[sent];
            sink.Item(in item);
        }
    }
}
