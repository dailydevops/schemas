namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Evaluation.Assertions;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>
/// <c>xsl:message</c>: builds the message into a pooled text sink, or into a temporary tree when the content constructs nodes
/// (its string value is the message), sends it to the diagnostic channel of the frame, and fails with
/// the coded error XTMM9000 when <c>terminate</c> is yes. The result of the instruction is the empty sequence.
/// </summary>
internal sealed class XsltMessageExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private const string TerminateConstraint = "XTMM9000";

    // Bounds the private name table of one message tree; a message names a handful of elements at most.
    private const int MaxDistinctNames = 4096;

    private readonly QueryExpression? _select;
    private readonly XsltBodyExecutable _body;
    private readonly bool _terminate;
    private readonly bool _tree;
    private readonly AttributeValueTemplate? _terminateTemplate;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    internal XsltMessageExecutable(
        QueryExpression? select,
        XsltBodyExecutable body,
        bool terminate,
        bool tree,
        AttributeValueTemplate? terminateTemplate,
        int slotEnd,
        DocumentLocation location
    )
    {
        ArgumentNullException.ThrowIfNull(body);

        _select = select;
        _body = body;
        _terminate = terminate;
        _tree = tree;
        _terminateTemplate = terminateTemplate;
        _location = location;
        SlotEnd = slotEnd;
        _slots = new SlotSet()
            .Add(select)
            .Add(body)
            .Add(terminateTemplate is null ? default : terminateTemplate.ReferencedSlots)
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

        var terminate = _terminate;
        if (_terminateTemplate is not null)
        {
            if (
                FlowTemplate.TryResolve(
                    frame,
                    in _location,
                    "terminate",
                    null,
                    _terminateTemplate,
                    XsltMessageInstruction.YesNo,
                    out var word
                ) == QueryStatus.Problem
            )
            {
                return QueryStatus.Problem;
            }

            terminate = string.Equals(word, "yes", StringComparison.Ordinal);
        }

        if (TryBuild(frame, out var message) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        frame.Messages?.Message(message, _location);
        return terminate
            ? frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    $"Processing was terminated by xsl:message: {message}",
                    _location,
                    TerminateConstraint
                )
            )
            : QueryStatus.Ok;
    }

    /// <summary>Builds the message from the select and the content; <c>xsl:assert</c> reuses it for the message of its error.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="message">The string value of the message when the status is <see cref="QueryStatus.Ok"/>.</param>
    /// <returns><see cref="QueryStatus.Problem"/> when the evaluation failed or the message is longer than the limit.</returns>
    internal QueryStatus TryBuild(XsltFrame frame, out string message)
    {
        // Temporary output state: no result document from inside the message (XTDE1480).
        var documents = frame.ResultDocuments;
        frame.ResultDocuments = null;
        var status = TryBuildMessage(frame, out message);
        frame.ResultDocuments = documents;
        return status;
    }

    private QueryStatus TryBuildMessage(XsltFrame frame, out string message)
    {
        message = string.Empty;
        if (_tree)
        {
            if (!TryBuildTree(frame, out var built))
            {
                return QueryStatus.Problem;
            }

            message = built!;
            return QueryStatus.Ok;
        }

        using var text = new TextSink(frame.MaxMessageLength);
        if (_select is not null && frame.Run.TryEvaluate(_select, frame.Focus, text) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (_body.TryExecute(frame, text) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (text.Failure is { } failure)
        {
            return frame.Fail(new SchematronProblem(SchematronDiagnosticCodes.EvaluationFailed, failure, _location));
        }

        if (text.IsTruncated)
        {
            return LimitExceeded(frame, text.MaxLength);
        }

        message = text.ToString();
        return QueryStatus.Ok;
    }

    private QueryStatus LimitExceeded(XsltFrame frame, int maxLength) =>
        frame.Fail(
            new SchematronProblem(
                SchematronDiagnosticCodes.EvaluationLimitStop,
                $"The message of xsl:message is longer than the limit of {maxLength} characters.",
                _location
            )
        );

    // The content constructs nodes: build them in a temporary tree over a private name table; the message is the string value.
    private bool TryBuildTree(XsltFrame frame, out string? message)
    {
        message = null;
        using var tree = new TreeContentSink(new SpanInterningNameTable(MaxDistinctNames));
        var writer = ContentWriter.ForDocument(tree, tree.Content);
        if (_select is not null && frame.Run.TryEvaluate(_select, frame.Focus, writer) == QueryStatus.Problem)
        {
            return false;
        }

        if (_body.TryExecute(frame, writer) == QueryStatus.Problem)
        {
            return false;
        }

        if ((writer.Problem ?? tree.Problem) is { } problem)
        {
            _ = frame.Fail(new SchematronProblem(problem.Code, problem.Message, _location, problem.Constraint));
            return false;
        }

        _ = tree.Document.TryGetNode(out var document);
        var value = document.Node.StringValue;
        if (value.Length > frame.MaxMessageLength)
        {
            _ = LimitExceeded(frame, frame.MaxMessageLength);
            return false;
        }

        message = value;
        return true;
    }
}
