namespace NetEvolve.Schemas.Xml.Dtd.Validation.Pipeline;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Validation.Attributes;
using NetEvolve.Schemas.Xml.Dtd.Validation.ContentModels;
using NetEvolve.Schemas.Xml.Dtd.Validation.Document;
using NetEvolve.Schemas.Xml.Dtd.Validation.Identity;
using NetEvolve.Schemas.Xml.Dtd.Validation.Notations;

/// <summary>
/// The built-in steps of <see cref="DtdValidatingPipeline.CreateSteps"/> behind one step: every event costs one interface
/// call instead of one per step, and only the steps that act on an event receive it (#941).
/// </summary>
/// <remarks>
/// The order of the calls is the registration order of design #122, D2. A step that starts to act on a further event has
/// to be added to the member of that event here. The text members of the attribute, identity, and notation steps only
/// check the kind that the reader reports, so they are not called.
/// </remarks>
internal sealed class DtdStandardSteps : IDtdValidationStep
{
    private readonly DtdContentModelStep _content = new();
    private readonly DtdAttributeStep _attributes;
    private readonly DtdIdentityStep _identity;
    private readonly DtdNotationStep _notations = new();
    private readonly DtdDocumentStep _document = new();

    /// <summary>Initializes a new instance of the <see cref="DtdStandardSteps"/> class.</summary>
    /// <param name="limits">The limits of the reader.</param>
    internal DtdStandardSteps(XmlReaderLimits limits)
    {
        ArgumentNullException.ThrowIfNull(limits);

        _attributes = new DtdAttributeStep(limits);
        _identity = new DtdIdentityStep(limits);
    }

    /// <inheritdoc />
    public void BeginDocument(DtdValidationContext context)
    {
        _content.BeginDocument(context);
        _attributes.BeginDocument(context);
        _identity.BeginDocument(context);
        _notations.BeginDocument(context);
        _document.BeginDocument(context);
    }

    /// <inheritdoc />
    public void StartElement(in ValidationElement element)
    {
        _content.StartElement(in element);
        _attributes.StartElement(in element);
        _identity.StartElement(in element);
        _notations.StartElement(in element);
        _document.StartElement(in element);
    }

    /// <inheritdoc />
    public void EntityReference(in ValidationEntityReference reference)
    {
        _content.EntityReference(in reference);
        _document.EntityReference(in reference);
    }

    /// <inheritdoc />
    public void Text(ReadOnlySpan<char> text, XmlTextKind kind, in XmlPosition position)
    {
        _content.Text(text, kind, in position);
        _document.Text(text, kind, in position);
    }

    /// <inheritdoc />
    public void Comment(in XmlPosition position) => _content.Comment(in position);

    /// <inheritdoc />
    public void ProcessingInstruction(in XmlPosition position) => _content.ProcessingInstruction(in position);

    /// <inheritdoc />
    public void EndElement(in ValidationElement element)
    {
        _content.EndElement(in element);
        _document.EndElement(in element);
    }

    /// <inheritdoc />
    public void EndDocument() => _identity.EndDocument();
}
