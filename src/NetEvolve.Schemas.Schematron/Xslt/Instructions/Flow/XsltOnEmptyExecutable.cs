namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;

/// <summary>
/// <c>xsl:on-empty</c> and <c>xsl:on-non-empty</c> (XSLT 3.0 sections 8.4.2 and 8.4.3): the content works like that of
/// <c>xsl:sequence</c>, a <see langword="select"/> expression or a sequence constructor. Whether it runs is decided by the
/// sequence constructor that holds it, see <see cref="XsltBodyExecutable"/>.
/// </summary>
internal sealed class XsltOnEmptyExecutable : XsltExecutable, IXsltConditionalContent, IXsltSlotReader, IXsltLocalSlots
{
    private readonly QueryExpression? _select;
    private readonly XsltBodyExecutable? _body;
    private readonly int[] _slots;

    internal XsltOnEmptyExecutable(
        bool isOnEmpty,
        QueryExpression? select,
        XsltBodyExecutable? body,
        int slotEnd,
        DocumentLocation location
    )
    {
        IsOnEmpty = isOnEmpty;
        _select = select;
        _body = body;
        SlotEnd = slotEnd;
        Location = location;
        _slots = new SlotSet().Add(select).Add(body).ToArray();
    }

    /// <inheritdoc />
    public bool IsOnEmpty { get; }

    /// <inheritdoc />
    public DocumentLocation Location { get; }

    /// <inheritdoc />
    public ReadOnlySpan<int> ReferencedSlots => _slots;

    /// <inheritdoc />
    public int SlotEnd { get; }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        return _select is not null ? frame.Run.TryEvaluate(_select, frame.Focus, sink) : _body!.TryExecute(frame, sink);
    }
}
