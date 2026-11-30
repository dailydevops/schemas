namespace NetEvolve.Schemas.Xml.Contracts;

using System;

/// <summary>
/// An optional extension of <see cref="IXmlSink"/> for a sink that wants to know about a reference to an undeclared general
/// entity that the reader skips. When a document has an external subset or a parameter-entity reference and does not say
/// <c>standalone="yes"</c>, such a reference is not a well-formedness error (XML 1.0 (Fifth Edition), section 4.1); the
/// reader skips it, and the Entity Declared validity constraint applies.
/// </summary>
/// <remarks>
/// <para>
/// The reader calls <see cref="SkippedEntityReference"/> for a reference in content right after the reference, and for a
/// reference in an attribute value or in the default value of an attribute right after the <see cref="IXmlSink.StartElement"/>
/// event of the element, before the attribute events. The event stands in for the reference only; the reader reports no
/// replacement text for it. A reference that is an error (<c>XML2002</c> and the other codes of the entity input stack) and a
/// reference that is expanded do not reach it.
/// </para>
/// <para>
/// Limitations: only a sink of a reference type is offered the event, because the reader reaches the optional interface
/// without boxing and a boxed copy of a struct sink would lose its changes; a struct sink receives the events of
/// <see cref="IXmlSink"/> only. The memory in the argument is valid only during the call.
/// </para>
/// </remarks>
public interface IXmlSkippedEntitySink : IXmlSink
{
    /// <summary>Reports a skipped reference to an undeclared general entity.</summary>
    /// <param name="name">The entity name without the ampersand and the semicolon.</param>
    /// <param name="position">The position of the reference, or of the start tag when the reference stands in the default value of an attribute.</param>
    void SkippedEntityReference(ReadOnlySpan<char> name, XmlPosition position);
}
