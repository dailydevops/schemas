namespace NetEvolve.Schemas.Xml.Tests.Unit.Namespaces;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>#1883: the QName checks of the namespace layer follow the configured name edition.</summary>
public class XmlNamespaceScopeNameEditionTests
{
    // U+0E31 is a CombiningChar of the Second Edition (a name character, not a name start character); U+0660 is a Digit.
    private const string Combining = "ั";
    private const string Digit = "٠";

    private static string? Code(XmlReaderOptions options, string xml)
    {
        try
        {
            _ = XmlDocumentLoader.Load(xml.AsSpan(), options);
            return null;
        }
        catch (XmlParseException exception)
        {
            return exception.Diagnostic?.Code.Alias ?? "unknown";
        }
    }

    [Test]
    [Arguments("<p:" + Combining + "x xmlns:p=\"u\"/>")]
    [Arguments("<p:" + Digit + "x xmlns:p=\"u\"/>")]
    [Arguments("<a xmlns:p=\"u\" p:" + Combining + "x=\"1\"/>")]
    [Arguments("<a xmlns:" + Combining + "p=\"u\"/>")]
    public async Task LocalPartStartingWithANonStartChar_UnderTheSecondEdition_IsAnNcNameError(
        string xml,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(xml);

        var code = Code(XmlReaderOptions.Default.WithNameEdition(NameEdition.Xml10SecondEdition), xml);

        await Assert.That(code).IsEqualTo("XML3004");
    }

    [Test]
    [Arguments("<p:" + Combining + "x xmlns:p=\"u\"/>")]
    [Arguments("<p:" + Digit + "x xmlns:p=\"u\"/>")]
    public async Task LocalPartStartingWithTheSameChar_UnderTheFifthEdition_IsAccepted(
        string xml,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(xml);

        await Assert.That(Code(XmlReaderOptions.Default, xml)).IsNull();
    }

    [Test]
    public async Task ValidSecondEditionQName_IsAccepted(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var options = XmlReaderOptions.Default.WithNameEdition(NameEdition.Xml10SecondEdition);

        await Assert.That(Code(options, "<p:x" + Combining + " xmlns:p=\"u\" p:y=\"1\"/>")).IsNull();
    }
}
