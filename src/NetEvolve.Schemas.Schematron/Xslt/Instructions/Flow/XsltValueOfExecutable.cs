namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;

/// <summary>
/// <c>xsl:value-of</c>: evaluates the <see langword="select"/> expression, or runs the content, into a <see cref="JoinSink"/> that
/// pushes the joined text into the sink (design #150 EP-8). The content form has no local variable that outlives it.
/// </summary>
internal sealed class XsltValueOfExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly QueryExpression? _select;
    private readonly XsltBodyExecutable? _body;
    private readonly string _separator;
    private readonly AttributeValueTemplate? _separatorTemplate;
    private readonly AttributeValueTemplate? _cdataTemplate;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    /// <summary>Initializes a new instance of the <see cref="XsltValueOfExecutable"/> class; exactly one of <paramref name="select"/> and <paramref name="body"/> is set.</summary>
    /// <param name="select">The <see langword="select"/> expression, or <see langword="null"/>.</param>
    /// <param name="body">The content, or <see langword="null"/>.</param>
    /// <param name="separator">The text between two items.</param>
    /// <param name="separatorTemplate">The separator as a template with an expression, or <see langword="null"/> when <paramref name="separator"/> is the value.</param>
    /// <param name="location">The location of the element, for a problem.</param>
    /// <param name="slotEnd">The first slot above every slot of the content.</param>
    /// <param name="cdataTemplate">The <see langword="cdata"/> attribute as a template with an expression, or <see langword="null"/>; it has no effect but its value is checked (XSLT 4.0).</param>
    internal XsltValueOfExecutable(
        QueryExpression? select,
        XsltBodyExecutable? body,
        string separator,
        AttributeValueTemplate? separatorTemplate,
        DocumentLocation location,
        int slotEnd,
        AttributeValueTemplate? cdataTemplate = null
    )
    {
        ArgumentNullException.ThrowIfNull(separator);

        _select = select;
        _body = body;
        _separator = separator;
        _separatorTemplate = separatorTemplate;
        _cdataTemplate = cdataTemplate;
        _location = location;
        SlotEnd = slotEnd;
        _slots = new SlotSet()
            .Add(select)
            .Add(body)
            .Add(separatorTemplate is null ? default : separatorTemplate.ReferencedSlots)
            .Add(cdataTemplate is null ? default : cdataTemplate.ReferencedSlots)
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

        if (
            _cdataTemplate is not null
            && FlowTemplate.TryResolve(frame, in _location, "cdata", null, _cdataTemplate, FlowCompile.Booleans, out _)
                == QueryStatus.Problem
        )
        {
            return QueryStatus.Problem;
        }

        var separator = _separator;
        if (
            _separatorTemplate is not null
            && _separatorTemplate.TryEvaluate(frame, in _location, out separator) == QueryStatus.Problem
        )
        {
            return QueryStatus.Problem;
        }

        using var join = new JoinSink(sink, separator);
        // Temporary output state: no result document from inside the value (XTDE1480).
        var documents = frame.ResultDocuments;
        frame.ResultDocuments = null;
        var status = _select is not null
            ? frame.Run.TryEvaluate(_select, frame.Focus, join)
            : _body!.TryExecute(frame, join);
        frame.ResultDocuments = documents;
        if (status == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        join.Complete();
        return join.Failure is { } failure
            ? frame.Fail(new SchematronProblem(SchematronDiagnosticCodes.EvaluationFailed, failure, _location))
            : QueryStatus.Ok;
    }
}
