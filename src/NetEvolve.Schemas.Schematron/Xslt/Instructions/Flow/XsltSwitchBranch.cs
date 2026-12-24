namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;

/// <summary>A branch of <c>xsl:switch</c>: the comparison of its <c>test</c> with the selector, and the result by <see langword="select"/> or by content.</summary>
internal sealed class XsltSwitchBranch
{
    private readonly QueryExpression? _select;
    private readonly XsltBodyExecutable? _body;

    internal XsltSwitchBranch(QueryExpression? test, QueryExpression? select, XsltBodyExecutable? body)
    {
        Test = test;
        _select = select;
        _body = body;
        var slots = new SlotSet().Add(test).Add(select);
        ReferencedSlots = (_body is null ? slots : slots.Add(_body)).ToArray();
    }

    /// <summary>Gets the comparison of the test with the selector; <see langword="null"/> for <c>xsl:otherwise</c>.</summary>
    internal QueryExpression? Test { get; }

    /// <summary>Gets the slots that the branch reads.</summary>
    internal int[] ReferencedSlots { get; }

    /// <summary>Runs the result of the branch into the sink.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="sink">The sink.</param>
    /// <returns>The status of the run.</returns>
    internal QueryStatus Run(XsltFrame frame, ISequenceSink sink) =>
        _select is not null ? frame.Run.TryEvaluate(_select, frame.Focus, sink)
        : _body is not null ? _body.TryExecute(frame, sink)
        : QueryStatus.Ok;
}
