namespace NetEvolve.Schemas.Xml.Reader.Core;

using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// Implemented by a document type declaration handler that records where each declaration stands (#608). The parser tells it
/// where the internal subset starts before it calls <see cref="IXmlDoctypeHandler.Handle"/>, and only when
/// <see cref="RecordsLocations"/> is set, so a plain read pays nothing.
/// </summary>
internal interface IXmlDoctypeOrigin
{
    /// <summary>Gets a value indicating whether the handler records locations.</summary>
    bool RecordsLocations { get; }

    /// <summary>Sets the position of the first character of the internal subset in the document.</summary>
    XmlPosition SubsetStart { set; }
}
