namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.ResultDocument;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>
/// <c>xsl:result-document</c>: builds a document from the content in a private tree and hands it to the result channel of the frame.
/// The result of the instruction is the empty sequence.
/// </summary>
internal sealed class XsltResultDocumentExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    // Bounds the private name table of one secondary result document.
    private const int MaxDistinctNames = 4096;

    private readonly string? _href;
    private readonly AttributeValueTemplate? _template;
    private readonly XsltBodyExecutable _body;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    internal XsltResultDocumentExecutable(
        string? href,
        AttributeValueTemplate? template,
        XsltBodyExecutable body,
        DocumentLocation location,
        int slotEnd
    )
    {
        ArgumentNullException.ThrowIfNull(body);

        _href = href;
        _template = template;
        _body = body;
        _location = location;
        SlotEnd = slotEnd;
        _slots = new SlotSet().Add(body).Add(template is null ? default : template.ReferencedSlots).ToArray();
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
            FlowTemplate.TryResolve(frame, in _location, "href", _href, _template, null, out var href)
            == QueryStatus.Problem
        )
        {
            return QueryStatus.Problem;
        }

        var items = new ItemSequenceSink(new SpanInterningNameTable(MaxDistinctNames));
        if (ElementConstruction.ConstructDocument(frame, items, _location, _body) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        frame.ResultDocuments?.Add(href ?? string.Empty, items.Result[0]);
        return QueryStatus.Ok;
    }
}
