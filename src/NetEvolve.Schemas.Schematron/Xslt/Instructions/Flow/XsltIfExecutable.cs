namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;

/// <summary>
/// <c>xsl:if</c> (XSLT 2.0 section 8.1) and, as a branch, <c>xsl:when</c>: the body runs when the effective boolean value of the test
/// is true. The test and the body are evaluated with the focus of the frame.
/// </summary>
internal sealed class XsltIfExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly QueryExpression _test;
    private readonly QueryExpression? _then;
    private readonly QueryExpression? _else;
    private readonly int[] _slots;

    internal XsltIfExecutable(
        QueryExpression test,
        XsltBodyExecutable body,
        int slotEnd,
        QueryExpression? then = null,
        QueryExpression? otherwise = null
    )
    {
        ArgumentNullException.ThrowIfNull(test);
        ArgumentNullException.ThrowIfNull(body);

        _test = test;
        _then = then;
        _else = otherwise;
        Body = body;
        SlotEnd = slotEnd;
        _slots = new SlotSet().Add(test).Add(then).Add(otherwise).Add(body).ToArray();
    }

    /// <summary>Gets the body.</summary>
    internal XsltBodyExecutable Body { get; }

    /// <inheritdoc />
    public ReadOnlySpan<int> ReferencedSlots => _slots;

    /// <inheritdoc />
    public int SlotEnd { get; }

    /// <summary>Evaluates the test.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="value">The effective boolean value when the status is <see cref="QueryStatus.Ok"/>.</param>
    /// <returns>The status of the evaluation.</returns>
    internal QueryStatus TryEvaluateTest(XsltFrame frame, out bool value)
    {
        ArgumentNullException.ThrowIfNull(frame);

        return frame.Run.TryEvaluateBoolean(_test, frame.Focus, out value);
    }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        if (TryEvaluateTest(frame, out var value) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        return Run(frame, sink, value);
    }

    /// <summary>Runs the chosen part once the test is evaluated: the then expression (the select of a when) or the body, or the else expression.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="sink">The sink.</param>
    /// <param name="value">The effective boolean value of the test.</param>
    /// <returns>The status of the run.</returns>
    internal QueryStatus Run(XsltFrame frame, ISequenceSink sink, bool value)
    {
        if (!value)
        {
            return _else is null ? QueryStatus.Ok : frame.Run.TryEvaluate(_else, frame.Focus, sink);
        }

        return _then is null ? Body.TryExecute(frame, sink) : frame.Run.TryEvaluate(_then, frame.Focus, sink);
    }
}
