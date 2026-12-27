namespace NetEvolve.Schemas.Schematron.Xslt.Functions;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;

/// <summary>
/// <c>xsl:select</c>: evaluates its expression with the focus of the frame and pushes the items into the sink without copying nodes.
/// With an <see langword="as"/> type the value is converted by the coercion rules first; without an expression it is the empty
/// sequence (XSLT 4.0 draft, "The xsl:select Instruction").
/// </summary>
internal sealed class XsltSelectExecutable : XsltExecutable, IXsltSlotReader
{
    private readonly QueryExpression? _value;
    private readonly XsltSequenceType? _type;
    private readonly DocumentLocation _location;

    internal XsltSelectExecutable(QueryExpression? value, XsltSequenceType? type, DocumentLocation location)
    {
        _value = value;
        _type = type;
        _location = location;
    }

    /// <inheritdoc />
    public ReadOnlySpan<int> ReferencedSlots => _value is null ? [] : _value.ReferencedSlots;

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        if (_type is null)
        {
            return _value is null ? QueryStatus.Ok : frame.Run.TryEvaluate(_value, frame.Focus, sink);
        }

        // The sink of the instruction is not the target of the value, but its tree builder gives the name table of the run.
        if (!ConstructionOutput.TryBeginTree(frame, sink, _location, out var probe))
        {
            return QueryStatus.Problem;
        }

        var items = new ItemSequenceSink(probe.Names);
        _ = sink.EndTree(probe);
        if (_value is not null && frame.Run.TryEvaluate(_value, frame.Focus, items) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        var value = items.Result;
        if (!_type.TryConvert(in value, out value, out var diagnostic, frame.Run))
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    $"The value of xsl:select does not match the declared type '{_type.Text}' (XTTE0570): {diagnostic.Message}",
                    _location,
                    diagnostic.Code
                )
            );
        }

        for (var i = 0; i < value.Count; i++)
        {
            var item = value[i];
            sink.Item(in item);
        }

        return QueryStatus.Ok;
    }
}
