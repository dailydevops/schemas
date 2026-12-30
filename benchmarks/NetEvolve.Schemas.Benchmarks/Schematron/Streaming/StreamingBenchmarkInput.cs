namespace NetEvolve.Schemas.Benchmarks.Schematron.Streaming;

using System.Globalization;
using System.Text;

/// <summary>
/// The schema and the instance of the streaming benchmark: an <c>xslt3</c> Schematron schema whose function adds up the items of a large
/// document that it reads with <c>xsl:source-document streamable="yes"</c>. The rule holds when the sum equals the number of items, so the
/// run proves that the whole document was read.
/// </summary>
internal static class StreamingBenchmarkInput
{
    /// <summary>The system id of the large document, served by the resolver of the benchmark.</summary>
    public const string DocumentUri = "file:///benchmark/big-list.xml";

    /// <summary>Gets the instance that is validated; it is small, the large document is a secondary input.</summary>
    public static byte[] Instance { get; } = Encoding.UTF8.GetBytes("<doc/>");

    /// <summary>Builds the schema for a document of <paramref name="items"/> items.</summary>
    /// <param name="items">The number of items the rule expects.</param>
    /// <returns>The schema bytes.</returns>
    public static byte[] Schema(int items) =>
        Encoding.UTF8.GetBytes(
            "<schema xmlns=\"http://purl.oclc.org/dsdl/schematron\" queryBinding=\"xslt3\" schematronEdition=\"2025\""
                + " xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:f=\"urn:benchmark:streaming\">"
                + "<ns prefix=\"f\" uri=\"urn:benchmark:streaming\"/>"
                + "<xsl:function name=\"f:total\" as=\"item()*\">"
                + $"<xsl:source-document href=\"{DocumentUri}\" streamable=\"yes\"><xsl:sequence select=\"sum(list/i)\"/></xsl:source-document>"
                + "</xsl:function>"
                + "<pattern id=\"p\"><rule context=\"doc\">"
                + $"<assert test=\"f:total() = {items.ToString(CultureInfo.InvariantCulture)}\">The sum is not the number of items.</assert>"
                + "</rule></pattern></schema>"
        );
}
