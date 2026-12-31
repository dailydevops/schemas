namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;

/// <summary>
/// <c>xsl:next-iteration</c>: evaluates every <c>xsl:with-param</c> with the focus of the iteration, before any parameter is bound,
/// and leaves the values for the loop of <see cref="XsltIterateExecutable"/>, which binds them when the body has returned.
/// </summary>
internal sealed class XsltNextIterationExecutable : XsltExecutable, IXsltSlotReader
{
    private readonly int[] _indexes;
    private readonly QueryExpression[] _values;
    private readonly XsltSequenceType?[] _types;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    internal XsltNextIterationExecutable(
        int[] indexes,
        QueryExpression[] values,
        XsltSequenceType?[] types,
        DocumentLocation location
    )
    {
        ArgumentNullException.ThrowIfNull(types);

        ArgumentNullException.ThrowIfNull(indexes);
        ArgumentNullException.ThrowIfNull(values);

        _indexes = indexes;
        _values = values;
        _types = types;
        _location = location;
        var slots = new SlotSet();
        foreach (var value in values)
        {
            _ = slots.Add(value);
        }

        _slots = slots.ToArray();
    }

    /// <inheritdoc />
    public ReadOnlySpan<int> ReferencedSlots => _slots;

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        if (frame.Iteration is not { } iteration)
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    "The xsl:next-iteration instruction ran outside of an xsl:iterate loop.",
                    _location
                )
            );
        }

        if (_indexes.Length > 0 && frame.Run is not IXsltFunctionRun)
        {
            return ConstructionOutput.Unsupported(
                frame,
                _location,
                "The run cannot hold the new parameter values of xsl:next-iteration."
            );
        }

        // Every value is evaluated before the loop binds any of them, so a with-param never reads the new value of another one.
        for (var i = 0; i < _values.Length; i++)
        {
            using var items = new ItemBuffer(frame.MaxSequenceLength);
            if (frame.Run.TryEvaluate(_values[i], frame.Focus, items) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            if (items.Overflow)
            {
                return frame.Fail(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.EvaluationLimitStop,
                        $"A parameter of xsl:next-iteration has more than the limit of {frame.MaxSequenceLength} items.",
                        _location
                    )
                );
            }

            var value = items.ToSequence();
            if (_types[i] is { } type && !type.TryConvert(in value, out value, out var diagnostic, frame.Run))
            {
                return frame.Fail(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.EvaluationFailed,
                        $"A parameter of xsl:next-iteration does not match the declared type '{type.Text}' (XTTE0590): {diagnostic.Message}",
                        _location,
                        diagnostic.Code
                    )
                );
            }

            iteration.Values[_indexes[i]] = value;
        }

        foreach (var index in _indexes)
        {
            iteration.Supplied[index] = true;
        }

        return QueryStatus.Ok;
    }
}
