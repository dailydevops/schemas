namespace NetEvolve.Schemas.Xsd.Contracts;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;

/// <summary>
/// A hook of the streaming validator. Per run the validator calls <see cref="BeginRun"/>, then <see cref="Doctype"/> once when
/// the instance has a document type declaration, then for every element <see cref="StartElement"/>, one
/// <see cref="Attribute"/> per attribute, <see cref="SimpleValue"/> for simple content, and <see cref="EndElement"/>, and
/// finally <see cref="EndRun"/>. With <see cref="ListenerInterest.Content"/>, <see cref="NamespaceDeclaration"/> and
/// <see cref="EndNamespaces"/> follow <see cref="StartElement"/> directly, <see cref="Text"/> arrives inside the root, and a skipped element
/// yields <see cref="SkippedStart"/>, <see cref="SkippedAttribute"/>, and <see cref="SkippedEnd"/>. A hook outside <see cref="Interest"/> is never called.
/// </summary>
internal abstract class ValidationListener
{
    /// <summary>Gets the hooks this listener wants.</summary>
    public abstract ListenerInterest Interest { get; }

    /// <summary>Called before the first event.</summary>
    /// <param name="context">The run context.</param>
    public virtual void BeginRun(in ValidationRunContext context) { }

    /// <summary>
    /// Called on the document type declaration of the instance, after <see cref="BeginRun"/> and before the root start tag. The
    /// view carries the declarations the reader parsed, including the external subset when the reader loads it.
    /// </summary>
    /// <param name="declarations">The declarations.</param>
    public virtual void Doctype(IDtdDeclarations declarations) { }

    /// <summary>Called at the end of the attributes, after declaration, type, and xsi are decided.</summary>
    /// <param name="info">The element.</param>
    public virtual void StartElement(in ElementStartInfo info) { }

    /// <summary>Called per attribute, specified or defaulted, after <see cref="StartElement"/>.</summary>
    /// <param name="info">The attribute.</param>
    public virtual void Attribute(in AttributeInfo info) { }

    /// <summary>Called at the end tag for simple content.</summary>
    /// <param name="info">The value.</param>
    public virtual void SimpleValue(in SimpleValueInfo info) { }

    /// <summary>Called after the validity of the content is known.</summary>
    /// <param name="info">The element.</param>
    public virtual void EndElement(in ElementEndInfo info) { }

    /// <summary>Called for every text event inside the root, in the content of an assessed or a skipped element alike (<see cref="ListenerInterest.Content"/>).</summary>
    /// <param name="text">The text.</param>
    /// <param name="kind">The kind of the text.</param>
    public virtual void Text(ReadOnlySpan<char> text, XmlTextKind kind) { }

    /// <summary>
    /// Called for a namespace declaration. For an assessed element the declarations of its start tag come right after
    /// <see cref="StartElement"/>, followed by <see cref="EndNamespaces"/>; for a skipped element they come in the reader order
    /// (<see cref="ListenerInterest.Content"/>).
    /// </summary>
    /// <param name="prefix">The prefix, empty for the default namespace.</param>
    /// <param name="uri">The namespace name, empty for an undeclaration.</param>
    public virtual void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) { }

    /// <summary>Called after the namespace declarations of the start tag of an assessed element, even when it has none (<see cref="ListenerInterest.Content"/>).</summary>
    public virtual void EndNamespaces() { }

    /// <summary>Called at the start of an element the validator skips, which has no <see cref="StartElement"/> (<see cref="ListenerInterest.Content"/>).</summary>
    /// <param name="name">The name of the element.</param>
    public virtual void SkippedStart(XmlName name) { }

    /// <summary>Called for an attribute of a skipped element (<see cref="ListenerInterest.Content"/>).</summary>
    /// <param name="name">The name of the attribute.</param>
    /// <param name="value">The value.</param>
    public virtual void SkippedAttribute(XmlName name, ReadOnlySpan<char> value) { }

    /// <summary>Called at the end of a skipped element (<see cref="ListenerInterest.Content"/>).</summary>
    public virtual void SkippedEnd() { }

    /// <summary>Called after the last event, for deferred checks.</summary>
    public virtual void EndRun() { }
}
