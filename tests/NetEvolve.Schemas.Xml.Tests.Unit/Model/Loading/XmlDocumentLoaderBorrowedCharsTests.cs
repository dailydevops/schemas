namespace NetEvolve.Schemas.Xml.Tests.Unit.Model.Loading;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;

/// <summary>Loading from a character span reads the span in place and gives the same result as the memory overload.</summary>
public class XmlDocumentLoaderBorrowedCharsTests
{
    private const string Entities =
        "<!DOCTYPE r [<!ENTITY e \"x&#38;#65;y\"><!ATTLIST r id ID #IMPLIED>]><r id=\"a\">&e;<c/></r>";

    [Test]
    public async Task Load_CharSpanWithInternalEntities_MatchesTheMemoryOverload(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var options = XmlReaderOptions.Default.WithDtdProcessing(true);

        var fromSpan = XmlDocumentLoader.Load(Entities.AsSpan(), options);
        var fromMemory = XmlDocumentLoader.LoadFromMemory(Entities.AsMemory(), options);

        await Assert.That(fromSpan.Document.StringValue).IsEqualTo("xAy");
        await Assert.That(fromSpan.Document.StringValue).IsEqualTo(fromMemory.Document.StringValue);
    }

    [Test]
    public async Task Load_CharSpanWithXmlId_MatchesTheMemoryOverload(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        const string xml = "<r xml:id=\"i1\"><c xml:id=\"i2\"/></r>";
        var options = XmlReaderOptions.Default.WithXmlId(true);

        var fromSpan = XmlDocumentLoader.Load(xml.AsSpan(), options);
        var fromMemory = XmlDocumentLoader.LoadFromMemory(xml.AsMemory(), options);

        await Assert.That(fromSpan.Document.FirstChild.FirstAttribute.StringValue).IsEqualTo("i1");
        await Assert.That(fromMemory.Document.FirstChild.FirstAttribute.StringValue).IsEqualTo("i1");
    }

    [Test]
    public async Task Load_CharSpan_AllocatesNoMoreThanTheMemoryOverload(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var xml = "<r>" + new string('x', 4_096) + "</r>";
        var memory = xml.AsMemory();

        for (var i = 0; i < 5; i++)
        {
            _ = XmlDocumentLoader.Load(xml.AsSpan());
            _ = XmlDocumentLoader.LoadFromMemory(memory);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        _ = XmlDocumentLoader.LoadFromMemory(memory);
        var memoryBytes = GC.GetAllocatedBytesForCurrentThread() - before;

        before = GC.GetAllocatedBytesForCurrentThread();
        _ = XmlDocumentLoader.Load(xml.AsSpan());
        var spanBytes = GC.GetAllocatedBytesForCurrentThread() - before;

        await Assert.That(spanBytes).IsLessThanOrEqualTo(memoryBytes);
    }
}
