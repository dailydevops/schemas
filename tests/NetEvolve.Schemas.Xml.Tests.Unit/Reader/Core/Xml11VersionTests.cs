namespace NetEvolve.Schemas.Xml.Tests.Unit.Reader.Core;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Reader.Core;

/// <summary>XML 1.1 declaration: the version is chosen once from the declaration, and NEL or LINE SEPARATOR in it is an error.</summary>
public class Xml11VersionTests
{
    private const string Body = "<a x=\"1\">t<!--c--><?p d?></a>";

    [Test]
    [Arguments(0)]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(5)]
    public async Task Run_Version11WithOnlyXml10Content_GivesTheEventsOfVersion10(int chunkSize)
    {
        var v11 = ReaderHarness.Run($"<?xml version=\"1.1\"?>{Body}", chunkSize: chunkSize, allowXml11: true);
        var v10 = ReaderHarness.Run($"<?xml version=\"1.0\"?>{Body}", chunkSize: chunkSize, allowXml11: true);

        await Assert.That(v11.Code).IsNull();
        await Assert.That(v11.Events.Replace("SD(1.1)", "SD(1.0)", StringComparison.Ordinal)).IsEqualTo(v10.Events);
    }

    [Test]
    [Arguments("1.2")]
    [Arguments("1.10")]
    [Arguments("1.")]
    [Arguments("2.0")]
    public async Task Run_OtherVersionsWithTheGate_AreRejected(string version)
    {
        var run = ReaderHarness.Run($"<?xml version=\"{version}\"?><a/>", allowXml11: true);

        await Assert.That(run.Code).IsSameReferenceAs(XmlErrorCodes.XML0010);
    }

    [Test]
    [Arguments("<?xml version=\"1.1\"\u0085?><a/>", 19)]
    [Arguments("<?xml version=\"1.1\" \u2028encoding=\"UTF-8\"?><a/>", 20)]
    [Arguments("<?xml version=\"1.1\u0085\"?><a/>", 18)]
    [Arguments("<?xml version=\"1.1\" encoding=\"UTF-8\u2028\"?><a/>", 35)]
    [Arguments("<?xml version=\"1.0\"\u0085?><a/>", 19)]
    public async Task Run_NextLineInTheDeclaration_IsAnIllegalCharacterForEveryChunking(string xml, int offset)
    {
        ArgumentNullException.ThrowIfNull(xml);

        var whole = ReaderHarness.Run(xml, allowXml11: true);

        await Assert.That(whole.Code).IsSameReferenceAs(XmlErrorCodes.XML0002);
        await Assert.That(whole.ErrorPosition!.Value.CharOffset).IsEqualTo(offset);

        for (var size = 1; size <= 4; size++)
        {
            var chunked = ReaderHarness.Run(xml, chunkSize: size, allowXml11: true);
            await Assert.That(chunked.Code).IsSameReferenceAs(whole.Code);
            await Assert.That(chunked.ErrorPosition).IsEqualTo(whole.ErrorPosition);
        }

        for (var split = 1; split < xml.Length; split++)
        {
            var cut = ReaderHarness.Run(xml, split: split, allowXml11: true);
            await Assert.That(cut.Code).IsSameReferenceAs(whole.Code);
            await Assert.That(cut.ErrorPosition).IsEqualTo(whole.ErrorPosition);
        }
    }

    [Test]
    [Arguments("<?xml version=\"1.1\"?><a/>", true)]
    [Arguments("<?xml version=\"1.0\"?><a/>", false)]
    [Arguments("<a/>", false)]
    public async Task Next_Declaration_SelectsTheVersionOnce(
        string xml,
        bool expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tokenizer = new XmlTokenizer(XmlReaderLimits.Default, false, false, allowXml11Declaration: true);
        await Assert.That(tokenizer.IsXml11).IsFalse();

        var status = tokenizer.Next(xml.AsSpan(), true, out _, out _);

        await Assert.That(status).IsEqualTo(XmlTokenStatus.Token);
        await Assert.That(tokenizer.IsXml11).IsEqualTo(expected);
    }
}
