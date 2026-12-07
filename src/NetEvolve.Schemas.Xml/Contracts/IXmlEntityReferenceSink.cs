namespace NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// An optional extension of <see cref="IXmlSink"/> for a sink that keeps entity references: the events that make up the expansion
/// of a general entity are wrapped in a start and an end event.
/// </summary>
/// <remarks>
/// <para>
/// A producer that holds entity reference nodes (the tree pump over a tree built with <c>PreserveDtdNodes</c>) calls
/// <see cref="StartEntityReference"/>, then the events of the expansion, then <see cref="EndEntityReference"/>. References nest.
/// A sink that does not implement this interface receives the expansion as plain content, so the events of
/// <see cref="IXmlSink"/> alone always describe the expanded document.
/// </para>
/// <para>Limitation: only a sink of a reference type is offered the events, the same as <see cref="IXmlDoctypeDeclarationsSink"/>.</para>
/// </remarks>
public interface IXmlEntityReferenceSink : IXmlSink
{
    /// <summary>Starts an entity reference; the events up to the matching <see cref="EndEntityReference"/> are its expansion.</summary>
    /// <param name="name">The entity name.</param>
    void StartEntityReference(XmlSymbol name);

    /// <summary>Ends the entity reference that was started last.</summary>
    /// <param name="name">The entity name.</param>
    void EndEntityReference(XmlSymbol name);
}
