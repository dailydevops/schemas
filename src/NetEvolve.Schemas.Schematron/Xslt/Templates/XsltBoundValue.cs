namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The value of an <c>xsl:param</c> default or of an <c>xsl:with-param</c> (XSLT 2.0 sections 9.5 and 10.1.1): a <see langword="select"/>
/// expression or a sequence constructor that binds the value to a slot of its own. The slot is a scratch slot of the scope that the
/// element was compiled in; the value is read back from it, so the existing variable executables do the evaluating. With a
/// <see langword="select"/> the <see langword="as"/> type converts the value afterwards, and a sequence constructor converts by itself.
/// </summary>
internal sealed class XsltBoundValue : IXsltSlotReader
{
    private readonly XsltExecutable _executable;
    private readonly XsltSequenceType? _type;
    private readonly DocumentLocation _location;
    private readonly string _name;

    internal XsltBoundValue(
        string name,
        int slot,
        XsltExecutable executable,
        XsltSequenceType? type,
        int slotEnd,
        DocumentLocation location
    )
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(slot, 0);
        ArgumentNullException.ThrowIfNull(executable);
        ArgumentOutOfRangeException.ThrowIfLessThan(slotEnd, slot + 1);

        _name = name;
        Slot = slot;
        _executable = executable;
        _type = type;
        SlotEnd = slotEnd;
        _location = location;
    }

    /// <summary>Gets the scratch slot the value is bound to.</summary>
    internal int Slot { get; }

    /// <summary>Gets the first slot above the slot of the value and the locals of its content.</summary>
    internal int SlotEnd { get; }

    /// <inheritdoc />
    public ReadOnlySpan<int> ReferencedSlots =>
        _executable is IXsltSlotReader reader ? reader.ReferencedSlots : ReadOnlySpan<int>.Empty;

    /// <summary>Evaluates the value in the focus of the frame.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="sink">The sink of the instruction, which a sequence constructor uses to find the name table of the run.</param>
    /// <param name="value">The value when the status is <see cref="QueryStatus.Ok"/>.</param>
    /// <returns>The status; the problem is on the frame or the run.</returns>
    internal QueryStatus TryEvaluate(XsltFrame frame, ISequenceSink sink, out XdmSequence value)
    {
        value = XdmSequence.Empty;
        if (_executable.TryExecute(frame, sink) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (frame.Run is not IXsltFunctionRun run || !run.TryGetValue(Slot, out value))
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.XsltUnsupported,
                    $"The run cannot hold the value of the parameter '{_name}'.",
                    _location
                )
            );
        }

        if (_type is { } type && !type.TryConvert(in value, out value, out var diagnostic, run))
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    $"The value of the parameter '{_name}' does not match the required type '{type.Text}' (XTTE0590): {diagnostic.Message}",
                    _location,
                    diagnostic.Code
                )
            );
        }

        return QueryStatus.Ok;
    }
}
