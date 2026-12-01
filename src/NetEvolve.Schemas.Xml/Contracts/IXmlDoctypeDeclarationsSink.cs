namespace NetEvolve.Schemas.Xml.Contracts;

using NetEvolve.Schemas.Xml.Dtd.Model;

/// <summary>
/// An optional extension of <see cref="IXmlSink"/> for a sink that wants the parsed declarations of the document type
/// declaration, so it need not parse the internal subset a second time. The declarations include the external subset and the
/// external parameter entities when the reader has external access enabled.
/// </summary>
/// <remarks>
/// <para>
/// When the reader has DTD processing enabled and accepts the document type declaration, it calls
/// <see cref="DoctypeDeclarations"/> once, directly after <see cref="IXmlSink.Doctype"/> and before the first element. The model
/// is complete at that point, and it stays valid after the call.
/// </para>
/// <para>
/// Limitations: only a sink of a reference type is offered the event, because the reader reaches the optional interface
/// without boxing and a boxed copy of a struct sink would lose its changes; a struct sink receives the events of
/// <see cref="IXmlSink"/> only.
/// </para>
/// </remarks>
public interface IXmlDoctypeDeclarationsSink : IXmlSink
{
    /// <summary>Reports the parsed declarations of the document type declaration.</summary>
    /// <param name="declarations">The read-only view of the declarations.</param>
    void DoctypeDeclarations(IDtdDeclarations declarations);
}
