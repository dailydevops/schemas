namespace NetEvolve.Schemas.XPath.Abstractions;

using System;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The reserved host slots of an evaluation context. Each slot is empty (<see langword="null"/>) by default; a function that
/// needs a slot and finds it empty raises XPDY0002. Not thread-safe.
/// </summary>
public sealed class XPathHostSlots
{
    // Set for the slots of code of an untrusted module: it reads these slots of the host through, and every other slot is empty, a slot added later included.
    private readonly XPathHostSlots? _shared;
    private IXPathDecimalFormatProvider? _decimalFormats;
    private Action<string, XdmSequence>? _trace;
    private DocumentPool? _documents;
    private IXPathDocumentValidator? _expressionValidator;

    internal XPathHostSlots() { }

    internal XPathHostSlots(XPathHostSlots shared) => _shared = shared;

    /// <summary>Gets or sets the current item (XSLT <c>current()</c>), distinct from the context item.</summary>
    public XdmItem? CurrentItem { get; set; }

    /// <summary>Gets or sets the current group.</summary>
    public XdmSequence? CurrentGroup { get; set; }

    /// <summary>
    /// Gets or sets the current grouping key (XSLT <c>current-grouping-key()</c>): the key that the items of the current group share. It
    /// is unset (<see langword="null"/>) outside a grouping instruction and for a grouping by pattern; an empty sequence is a set slot
    /// that holds no key.
    /// </summary>
    public XdmSequence? CurrentGroupingKey { get; set; }

    /// <summary>Gets or sets the groups captured by the last regular expression match.</summary>
    public XPathRegexGroups? RegexGroups { get; set; }

    /// <summary>Gets or sets the provider that resolves a decimal format by name.</summary>
    public IXPathDecimalFormatProvider? DecimalFormats
    {
        get => _shared is null ? _decimalFormats : _shared.DecimalFormats;
        set
        {
            if (_shared is null)
            {
                _decimalFormats = value;
            }
            else
            {
                _shared.DecimalFormats = value;
            }
        }
    }

    /// <summary>Gets or sets the provider that resolves a key by name and value.</summary>
    public IXPathKeyProvider? Keys { get; set; }

    /// <summary>Gets or sets the provider that runs the XSLT transformation of <c>fn:transform</c>.</summary>
    public IXPathTransformProvider? Transform { get; set; }

    /// <summary>
    /// Gets or sets the validator of the documents that are loaded with an <c>xsd-validation</c> option; while it is set, the context
    /// also reads the types of the validated documents. It is unset (<see langword="null"/>) by default; such a load then raises FODC0009.
    /// </summary>
    public IXPathDocumentValidator? DocumentValidator { get; set; }

    /// <summary>
    /// Gets or sets the state of the current run, which a host function reaches through <c>invocation.Context.Host.HostState</c>. A
    /// compiled expression is shared by concurrent runs, so a registered host function holds only immutable data and reads the state of
    /// its run here. It is unset (<see langword="null"/>) by default.
    /// </summary>
    public object? HostState { get; set; }

    /// <summary>
    /// Gets or sets the sink of <c>fn:trace</c> and <c>fn:message</c>, which receives the label and the value. It is unset (<see langword="null"/>) by
    /// default; neither function then reports anything.
    /// </summary>
    public Action<string, XdmSequence>? Trace
    {
        get => _shared is null ? _trace : _shared.Trace;
        set
        {
            if (_shared is null)
            {
                _trace = value;
            }
            else
            {
                _shared.Trace = value;
            }
        }
    }

    /// <summary>
    /// Gets or sets the document pool that replaces the pool of the context, so that several contexts of one run share the documents
    /// that <c>fn:doc</c> and <c>fn:document</c> load. Internal: the Schematron run assigns it.
    /// </summary>
    internal DocumentPool? Documents
    {
        get => _shared is null ? _documents : _shared.Documents;
        set
        {
            if (_shared is null)
            {
                _documents = value;
            }
            else
            {
                _shared.Documents = value;
            }
        }
    }

    /// <summary>
    /// Gets or sets the validator that serves the validate expression of XQuery and nothing else (#3521). Internal: it is not the <see cref="DocumentValidator"/>, whose readers
    /// (<c>fn:doc</c> with <c>xsd-validation</c>, <c>fn:xsd-validator</c>, <c>fn:json-to-xml</c> with <c>validate</c>) load documents and schema documents a query names, so handing a
    /// validator in for the expression must not enable them. While it is set, the context reads the types of the trees it validated, like it does for a <see cref="DocumentValidator"/>.
    /// </summary>
    internal IXPathDocumentValidator? ExpressionValidator
    {
        get => _shared is null ? _expressionValidator : _shared.ExpressionValidator;
        set
        {
            if (_shared is null)
            {
                _expressionValidator = value;
            }
            else
            {
                _shared.ExpressionValidator = value;
            }
        }
    }

    /// <summary>Empties every slot.</summary>
    public void Clear()
    {
        CurrentItem = null;
        CurrentGroup = null;
        CurrentGroupingKey = null;
        RegexGroups = null;
        DecimalFormats = null;
        Keys = null;
        Transform = null;
        HostState = null;
        Trace = null;
        DocumentValidator = null;
        ExpressionValidator = null;
        Documents = null;
    }
}
