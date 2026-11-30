namespace NetEvolve.Schemas.Xml.Tests.Unit.Reader.Core;

using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Text.CharClasses;

public class NameEditionOptionTests
{
    // U+0132 is a name character of the Fifth Edition but in no BaseChar range of the Second Edition; U+10000 is a Fifth
    // Edition name character that the closed Appendix B classes do not know at all.
    private const string Ij = "\u0132";
    private const string Supplementary = "\U00010000";

    [Test]
    public async Task Default_NameEdition_IsFifthEdition(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(XmlReaderOptions.Default.NameEdition).IsEqualTo(NameEdition.Xml10FifthEdition);
    }

    [Test]
    public async Task WithNameEdition_ReturnsACopyAndLeavesTheOriginal(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var changed = XmlReaderOptions.Default.WithNameEdition(NameEdition.Xml10SecondEdition);

        await Assert.That(changed.NameEdition).IsEqualTo(NameEdition.Xml10SecondEdition);
        await Assert.That(XmlReaderOptions.Default.NameEdition).IsEqualTo(NameEdition.Xml10FifthEdition);
    }

    [Test]
    public async Task WithNameEdition_KeepsTheOtherOptions(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var changed = XmlReaderOptions.Default.WithDtdProcessing(true).WithNameEdition(NameEdition.Xml10SecondEdition);

        await Assert.That(changed.DtdProcessing).IsTrue();
    }

    [Test]
    [Arguments("<" + Ij + "/>")]
    [Arguments("<a" + Ij + "/>")]
    [Arguments("<a b" + Ij + "='1'/>")]
    [Arguments("<a " + Ij + "='1'/>")]
    [Arguments("<?" + Ij + " x?><a/>")]
    [Arguments("<" + Supplementary + "/>")]
    [Arguments("<a" + Supplementary + "/>")]
    public async Task Document_NameOnlyTheFifthEditionAllows_IsAcceptedByDefault(
        string xml,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(xml);

        await Assert.That(Code(XmlReaderOptions.Default, xml)).IsNull();
        await Assert.That(Code(XmlReaderOptions.Default.WithNameEdition(NameEdition.Xml10FifthEdition), xml)).IsNull();
    }

    [Test]
    [Arguments("<" + Ij + "/>")]
    [Arguments("<a" + Ij + "/>")]
    [Arguments("<a b" + Ij + "='1'/>")]
    [Arguments("<a " + Ij + "='1'/>")]
    [Arguments("<?" + Ij + " x?><a/>")]
    [Arguments("<" + Supplementary + "/>")]
    [Arguments("<a" + Supplementary + "/>")]
    public async Task Document_NameOnlyTheFifthEditionAllows_IsRejectedWithTheSecondEdition(
        string xml,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(xml);

        await Assert
            .That(Code(XmlReaderOptions.Default.WithNameEdition(NameEdition.Xml10SecondEdition), xml))
            .IsNotNull();
        await Assert
            .That(
                Code(
                    XmlReaderOptions.Default.WithNameEdition(NameEdition.Xml10SecondEdition),
                    Encoding.UTF8.GetBytes(xml)
                )
            )
            .IsNotNull();
    }

    [Test]
    [Arguments("<!DOCTYPE " + Ij + " [<!ELEMENT " + Ij + " ANY>]><" + Ij + "/>")]
    [Arguments("<!DOCTYPE a [<!ELEMENT a ANY><!ATTLIST a b" + Ij + " CDATA #IMPLIED>]><a/>")]
    [Arguments("<!DOCTYPE a [<!ELEMENT a ANY><!ATTLIST a b (" + Ij + ") #IMPLIED>]><a/>")]
    [Arguments("<!DOCTYPE a [<!ELEMENT a ANY><!NOTATION " + Ij + " SYSTEM 'x'>]><a/>")]
    [Arguments("<!DOCTYPE a [<!ENTITY " + Ij + " 'x'>]><a>&" + Ij + ";</a>")]
    [Arguments("<!DOCTYPE a [<!ENTITY e '<" + Ij + "/>'>]><a>&e;</a>")]
    public async Task Dtd_NameOnlyTheFifthEditionAllows_FollowsTheEdition(
        string xml,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(xml);

        var fifth = XmlReaderOptions.Default.WithDtdProcessing(true);

        await Assert.That(Code(fifth, xml)).IsNull();
        await Assert.That(Code(fifth.WithNameEdition(NameEdition.Xml10SecondEdition), xml)).IsNotNull();
    }

    [Test]
    [Arguments("<a b='1'><c/>text &amp; more<?pi x?></a>")]
    [Arguments("<\u00E9\u00E8 \u00DC='1'><\u0436\u3042/></\u00E9\u00E8>")]
    [Arguments("<a.b-c_d x='1'/>")]
    public async Task Document_NamesOfBothEditions_AreAcceptedWithTheSecondEdition(
        string xml,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(xml);

        await Assert.That(Code(XmlReaderOptions.Default.WithNameEdition(NameEdition.Xml10SecondEdition), xml)).IsNull();
    }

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

    private static string? Code(XmlReaderOptions options, byte[] bytes)
    {
        try
        {
            _ = XmlDocumentLoader.Load(bytes.AsSpan(), options);
            return null;
        }
        catch (XmlParseException exception)
        {
            return exception.Diagnostic?.Code.Alias ?? "unknown";
        }
    }
}
