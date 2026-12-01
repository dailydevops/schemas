namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;

/// <summary>
/// <c>xsl:assert</c>: does nothing unless the frame has assertions enabled; then a false test fails with the dynamic error of the
/// <c>error-code</c>, or XTMM9001, and the message that the <c>xsl:message</c> executor builds. The result is the empty sequence.
/// </summary>
internal sealed class XsltAssertExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private const string DefaultErrorCode = "XTMM9001";

    private readonly QueryExpression _test;
    private readonly string? _code;
    private readonly AttributeValueTemplate? _codeTemplate;
    private readonly XsltMessageExecutable _message;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    internal XsltAssertExecutable(
        QueryExpression test,
        string? code,
        AttributeValueTemplate? codeTemplate,
        XsltMessageExecutable message,
        int slotEnd,
        DocumentLocation location
    )
    {
        ArgumentNullException.ThrowIfNull(test);
        ArgumentNullException.ThrowIfNull(message);

        _test = test;
        _code = code;
        _codeTemplate = codeTemplate;
        _message = message;
        _location = location;
        SlotEnd = slotEnd;
        _slots = new SlotSet()
            .Add(test)
            .Add(message)
            .Add(codeTemplate is null ? default : codeTemplate.ReferencedSlots)
            .ToArray();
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

        if (!frame.AssertionsEnabled)
        {
            return QueryStatus.Ok;
        }

        if (frame.Run.TryEvaluateBoolean(_test, frame.Focus, out var passed) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (passed)
        {
            return QueryStatus.Ok;
        }

        if (
            FlowTemplate.TryResolve(frame, in _location, "error-code", _code, _codeTemplate, null, out var code)
            == QueryStatus.Problem
        )
        {
            return QueryStatus.Problem;
        }

        if (_message.TryBuild(frame, out var message) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        return frame.Fail(
            new SchematronProblem(
                SchematronDiagnosticCodes.EvaluationFailed,
                message.Length == 0
                    ? "The test of xsl:assert is false."
                    : $"The test of xsl:assert is false: {message}",
                _location,
                code?.Trim() is { Length: > 0 } trimmed ? trimmed : DefaultErrorCode
            )
        );
    }
}
