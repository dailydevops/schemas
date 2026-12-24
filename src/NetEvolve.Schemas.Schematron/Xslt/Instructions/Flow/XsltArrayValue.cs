namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Evaluates the <see langword="select"/> expression or the sequence constructor of <c>xsl:array</c> and <c>xsl:array-member</c>.</summary>
internal static class XsltArrayValue
{
    /// <summary>Evaluates one value with the focus of the frame; neither a select nor a body is the empty sequence.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="sink">The output sink, whose name table a constructed node uses.</param>
    /// <param name="select">The expression, or <see langword="null"/>.</param>
    /// <param name="body">The constructor, or <see langword="null"/>.</param>
    /// <param name="location">The location of the instruction.</param>
    /// <param name="value">The value when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the value was evaluated.</returns>
    internal static bool TryEvaluate(
        XsltFrame frame,
        ISequenceSink sink,
        QueryExpression? select,
        XsltBodyExecutable? body,
        in DocumentLocation location,
        out XdmSequence value
    )
    {
        value = XdmSequence.Empty;
        if (select is not null)
        {
            using var found = new ItemBuffer(frame.MaxSequenceLength);
            if (frame.Run.TryEvaluate(select, frame.Focus, found) == QueryStatus.Problem)
            {
                return false;
            }

            if (found.Overflow)
            {
                _ = frame.Fail(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.EvaluationLimitStop,
                        $"The value of an array instruction has more than the limit of {frame.MaxSequenceLength} items.",
                        location
                    )
                );
                return false;
            }

            value = found.ToSequence();
            return true;
        }

        if (body is null)
        {
            return true;
        }

        // The constructor can build nodes, so it runs into an item sink on the name table of a temporary tree of the output sink.
        if (!ConstructionOutput.TryBeginTree(frame, sink, location, out var probe))
        {
            return false;
        }

        var items = new ItemSequenceSink(probe.Names);
        _ = sink.EndTree(probe);
        if (body.TryExecute(frame, items) == QueryStatus.Problem)
        {
            return false;
        }

        value = items.Result;
        return true;
    }
}
