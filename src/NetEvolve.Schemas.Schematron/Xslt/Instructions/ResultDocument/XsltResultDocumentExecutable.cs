namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.ResultDocument;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>xsl:result-document</c>: builds a document from the content in a private tree and hands it to the result channel of the frame.
/// The result of the instruction is the empty sequence.
/// </summary>
internal sealed class XsltResultDocumentExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    // Bounds the private name table of one secondary result document.
    private const int MaxDistinctNames = 4096;

    private static readonly string[] YesNo = ["yes", "no", "true", "false", "1", "0"];

    private readonly (string Name, string? Constant, AttributeValueTemplate? Template)[] _serialization;
    private readonly string? _href;
    private readonly AttributeValueTemplate? _template;
    private readonly XsltBodyExecutable _body;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    /// <summary>Gets the serialization attributes of the instruction that apply to a serialized delivery.</summary>
    internal static string[] SerializationAttributes { get; } =
    ["method", "indent", "omit-xml-declaration", "item-separator"];

    internal XsltResultDocumentExecutable(
        string? href,
        AttributeValueTemplate? template,
        XsltBodyExecutable body,
        List<(string Name, string? Constant, AttributeValueTemplate? Template)> serialization,
        DocumentLocation location,
        int slotEnd
    )
    {
        ArgumentNullException.ThrowIfNull(body);

        _href = href;
        _template = template;
        _body = body;
        _serialization = [.. serialization];
        _location = location;
        SlotEnd = slotEnd;
        var slots = new SlotSet().Add(body).Add(template is null ? default : template.ReferencedSlots);
        foreach (var (_, _, attribute) in _serialization)
        {
            slots = slots.Add(attribute is null ? default : attribute.ReferencedSlots);
        }

        _slots = slots.ToArray();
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

        XdmMap? parameters = null;
        if (_serialization.Length > 0)
        {
            var map = XdmMap.Empty;
            foreach (var (name, constant, attribute) in _serialization)
            {
                var flag = name is "indent" or "omit-xml-declaration";
                if (
                    FlowTemplate.TryResolve(
                        frame,
                        in _location,
                        name,
                        constant,
                        attribute,
                        flag ? YesNo : null,
                        out var text
                    ) == QueryStatus.Problem
                )
                {
                    return QueryStatus.Problem;
                }

                var value = flag
                    ? XdmItem.FromBoolean(text!.Trim() is "yes" or "true" or "1")
                    : XdmItem.FromString(text!);
                map = map.Put(XdmItem.FromString(name), XdmSequence.Create(value));
            }

            parameters = map;
        }

        frame.ResultDocuments?.Add(href ?? string.Empty, items.Result[0], parameters);
        return QueryStatus.Ok;
    }
}
