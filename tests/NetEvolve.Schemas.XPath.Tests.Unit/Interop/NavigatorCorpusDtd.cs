namespace NetEvolve.Schemas.XPath.Tests.Unit.Interop;

using System;
using System.IO;
using System.Xml;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Interop;
using NetEvolve.Schemas.Xml.Model.Loading;

/// <summary>Loads documents with a document type declaration for the navigator tests.</summary>
internal static class NavigatorCorpusDtd
{
    internal static XmlTree Load(string xml) =>
        XmlDocumentLoader.Load(xml.AsSpan(), XmlReaderOptions.Default.WithDtdProcessing(true));

    /// <summary>Loads a document and keeps the document type and entity reference nodes, which the data model does not have.</summary>
    internal static XmlTree LoadPreserving(string xml)
    {
        using var reader = XmlReader.Create(
            new StringReader(xml),
            new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = null }
        );
        return XmlInterop.FromXmlReader(reader, new XmlInteropOptions(allowDocumentType: true, preserveDtdNodes: true));
    }
}
