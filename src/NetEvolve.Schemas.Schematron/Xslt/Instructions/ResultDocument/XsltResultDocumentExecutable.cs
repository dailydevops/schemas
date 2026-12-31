namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.ResultDocument;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Serialization;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>xsl:result-document</c>: builds a document from the content in a private tree, or evaluates the XSLT 4.0 <see langword="select"/>
/// attribute, and hands the raw result to the result channel of the frame.
/// The result of the instruction is the empty sequence.
/// </summary>
internal sealed class XsltResultDocumentExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    // Bounds the private name table of one secondary result document.
    private const int MaxDistinctNames = 4096;

    private static readonly string[] YesNo = ["yes", "no", "true", "false", "1", "0"];

    private readonly (string Name, string? Constant, AttributeValueTemplate? Template)[] _serialization;
    private readonly Selection _selection;
    private readonly string? _href;
    private readonly AttributeValueTemplate? _template;
    private readonly XsltBodyExecutable? _body;
    private readonly QueryExpression? _select;
    private readonly DocumentLocation _location;
    private readonly int[] _slots;

    /// <summary>Gets the serialization attributes of the instruction that apply to a serialized delivery.</summary>
    internal static string[] SerializationAttributes { get; } =
    [
        "method",
        "indent",
        "omit-xml-declaration",
        "item-separator",
        "version",
        "standalone",
        "doctype-public",
        "doctype-system",
        "json-node-output-method",
        "allow-duplicate-names",
    ];

    /// <summary>Gets the serialization attributes that XSLT 4.0 adds; they are read under <c>xslt4</c> only (#2989).</summary>
    internal static string[] SerializationAttributes4 { get; } =
    [
        "canonical",
        "escape-solidus",
        "json-lines",
        "indent-unit",
        "indent-attributes",
        "line-ending",
        "csv-separator",
        "csv-quote-character",
        "csv-header",
    ];

    internal XsltResultDocumentExecutable(
        string? href,
        AttributeValueTemplate? template,
        XsltBodyExecutable? body,
        QueryExpression? select,
        List<(string Name, string? Constant, AttributeValueTemplate? Template)> serialization,
        Selection selection,
        DocumentLocation location,
        int slotEnd
    )
    {
        _href = href;
        _template = template;
        _body = body;
        _select = select;
        _serialization = [.. serialization];
        _selection = selection;
        _location = location;
        SlotEnd = slotEnd;
        var slots = (select is null ? new SlotSet().Add(body!) : new SlotSet().Add(select)).Add(
            template is null ? default : template.ReferencedSlots
        );
        foreach (var (_, _, attribute) in _serialization)
        {
            slots = slots.Add(attribute is null ? default : attribute.ReferencedSlots);
        }

        slots = slots.Add(selection.FormatTemplate is null ? default : selection.FormatTemplate.ReferencedSlots);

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

        if (frame.ResultDocuments is not { } documents)
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    "xsl:result-document is not allowed in temporary output state (XTDE1480).",
                    _location,
                    "XTDE1480"
                )
            );
        }

        if (
            FlowTemplate.TryResolve(frame, in _location, "href", _href, _template, null, out var href)
            == QueryStatus.Problem
        )
        {
            return QueryStatus.Problem;
        }

        if (!TryEvaluateRaw(frame, out var raw))
        {
            return QueryStatus.Problem;
        }

        XdmMap? parameters = null;
        if (_serialization.Length > 0)
        {
            var map = XdmMap.Empty;
            foreach (var (name, constant, attribute) in _serialization)
            {
                var flag =
                    name
                    is "indent"
                        or "omit-xml-declaration"
                        or "canonical"
                        or "escape-solidus"
                        or "json-lines"
                        or "indent-attributes"
                        or "csv-header"
                        or "allow-duplicate-names";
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

        string? format = null;
        if (_selection.Format is not null || _selection.FormatTemplate is not null)
        {
            if (
                FlowTemplate.TryResolve(
                    frame,
                    in _location,
                    "format",
                    _selection.Format,
                    _selection.FormatTemplate,
                    null,
                    out var text
                ) == QueryStatus.Problem
            )
            {
                return QueryStatus.Problem;
            }

            // A value that is no EQName stays as it is; the runner reports it as XTDE1460.
            format = XsltOutputDefinitions.ExpandName(_selection.Element, text!) ?? text;
        }

        return documents.TryAdd(
            href ?? string.Empty,
            raw,
            parameters,
            format,
            _selection.CharacterMaps,
            _selection.Owner,
            _location,
            out var refused
        )
            ? QueryStatus.Ok
            : frame.Fail(refused);
    }

    // The raw result of XSLT 4.0: the value of select, or else the document that the content constructs.
    private bool TryEvaluateRaw(XsltFrame frame, out XdmSequence raw)
    {
        raw = XdmSequence.Empty;
        if (_select is null)
        {
            var items = new ItemSequenceSink(new SpanInterningNameTable(MaxDistinctNames));
            if (ElementConstruction.ConstructDocument(frame, items, _location, _body!) == QueryStatus.Problem)
            {
                return false;
            }

            raw = items.Result;
            return true;
        }

        using var found = new ItemBuffer(frame.MaxSequenceLength);
        if (frame.Run.TryEvaluate(_select, frame.Focus, found) == QueryStatus.Problem)
        {
            return false;
        }

        if (found.Overflow)
        {
            _ = frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationLimitStop,
                    $"The select of xsl:result-document has more than the limit of {frame.MaxSequenceLength} items.",
                    _location
                )
            );
            return false;
        }

        raw = found.ToSequence();
        return true;
    }

    /// <summary>The attributes of the instruction that select the output definition and its character maps.</summary>
    internal sealed class Selection(
        NetEvolve.Schemas.XPath.Xdm.Nodes.XPathNode element,
        string? format,
        AttributeValueTemplate? formatTemplate,
        string[]? characterMaps,
        string owner = ""
    )
    {
        internal NetEvolve.Schemas.XPath.Xdm.Nodes.XPathNode Element { get; } = element;

        internal string? Format { get; } = format;

        internal AttributeValueTemplate? FormatTemplate { get; } = formatTemplate;

        internal string[]? CharacterMaps { get; } = characterMaps;

        /// <summary>Gets the owner of the declaration that holds the instruction; its output definitions apply (#2767).</summary>
        internal string Owner { get; } = owner;
    }
}
