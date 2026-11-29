namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

/// <summary>A text node that is a text value template (XSLT 3.0 section 5.6.2): evaluates the template and pushes the text.</summary>
internal sealed class XsltTextValueExecutable : XsltExecutable, IXsltSlotReader
{
    private readonly AttributeValueTemplate _template;
    private readonly DocumentLocation _location;

    internal XsltTextValueExecutable(AttributeValueTemplate template, DocumentLocation location)
    {
        _template = template;
        _location = location;
    }

    /// <inheritdoc />
    public ReadOnlySpan<int> ReferencedSlots => _template.ReferencedSlots;

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        if (_template.TryEvaluate(frame, in _location, out var value) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (value.Length > 0)
        {
            sink.Text(value.AsSpan());
        }

        return QueryStatus.Ok;
    }
}
