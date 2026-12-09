namespace NetEvolve.Schemas.Xml.Tests.Unit.Reader.Core;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;

/// <summary>Namespaces in XML 1.1, section 2.2: <c>xmlns:p=""</c> undeclares a prefix, in XML 1.1 documents only.</summary>
public class Xml11PrefixUndeclaringTests
{
    private static readonly XmlReaderOptions Options = XmlReaderOptions.Default.WithXml11Processing(true);

    private static string? Code(string xml)
    {
        try
        {
            _ = XmlDocumentLoader.Load(xml.AsSpan(), Options);
            return null;
        }
        catch (XmlParseException exception)
        {
            return exception.Diagnostic?.Code.Alias ?? "unknown";
        }
    }

    [Test]
    public async Task Undeclare_PrefixOnTheSameElement_IsWellFormed() =>
        await Assert.That(Code("<?xml version=\"1.1\"?><r xmlns:p=\"u\"><a xmlns:p=\"\"/></r>")).IsNull();

    [Test]
    public async Task Undeclare_ThenUseOfThePrefixInScope_IsXml3001() =>
        await Assert
            .That(Code("<?xml version=\"1.1\"?><r xmlns:p=\"u\"><a xmlns:p=\"\"><p:b/></a></r>"))
            .IsEqualTo("XML3001");

    [Test]
    public async Task Undeclare_ThenUseOnTheSameElement_IsXml3001() =>
        await Assert.That(Code("<?xml version=\"1.1\"?><r xmlns:p=\"u\"><p:a xmlns:p=\"\"/></r>")).IsEqualTo("XML3001");

    [Test]
    public async Task Undeclare_ScopeEndsWithTheElement_IsWellFormed() =>
        await Assert.That(Code("<?xml version=\"1.1\"?><r xmlns:p=\"u\"><a xmlns:p=\"\"/><p:b/></r>")).IsNull();

    [Test]
    public async Task Undeclare_ReservedPrefixes_IsXml3002()
    {
        await Assert.That(Code("<?xml version=\"1.1\"?><r xmlns:xml=\"\"/>")).IsEqualTo("XML3002");
        await Assert.That(Code("<?xml version=\"1.1\"?><r xmlns:xmlns=\"\"/>")).IsEqualTo("XML3002");
    }

    [Test]
    public async Task Undeclare_InAnXml10DocumentWithTheOptionOn_StaysXml3005() =>
        await Assert.That(Code("<?xml version=\"1.0\"?><r xmlns:p=\"\"/>")).IsEqualTo("XML3005");
}
