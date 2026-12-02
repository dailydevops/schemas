namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.General;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Declarations;
using NetEvolve.Schemas.Xml.Input.Stream;
using NetEvolve.Schemas.Xml.Tests.Unit.Contracts.Fakes;
using NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.Loader;
using static NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.General.GeneralHarness;

/// <summary>#1880: the token of the running read reaches the external subset and the external entity loads.</summary>
public class ExternalLoadCancellationTests
{
    private const string Document = "<!DOCTYPE doc SYSTEM \"s.dtd\" [<!ENTITY e SYSTEM \"e.ent\">]>\n<doc>&e;</doc>";

    // Serves both resources and records the token of every call; it can cancel a source while it resolves.
    private sealed class TokenResolver : IResourceResolver
    {
        internal List<CancellationToken> Tokens { get; } = [];

        internal CancellationTokenSource? CancelOnResolve { get; set; }

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Tokens.Add(cancellationToken);
            CancelOnResolve?.Cancel();
            var text = (request.ResolvedUri ?? request.Reference).EndsWith("s.dtd", StringComparison.Ordinal)
                ? "<!ELEMENT doc ANY>"
                : "<b/>";

            return ResourceResult.Found(new MemoryStream(Encoding.UTF8.GetBytes(text)), null);
        }
    }

    private static async Task<XmlReadStatus> ReadAsync(TokenResolver resolver, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var options = Options(LoaderHarness.Open(resolver));
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Document));
        using var reader = new XmlStreamReader<RecordingXmlSink>(stream, new RecordingXmlSink(), options);

        return await reader.ReadAsync(cancellationToken);
    }

    [Test]
    public async Task ReadAsync_PassesItsTokenToTheResolverForTheSubsetAndTheEntity(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var resolver = new TokenResolver();

        var status = await ReadAsync(resolver, source.Token);

        await Assert.That(status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(resolver.Tokens.Count).IsEqualTo(2);
        await Assert.That(resolver.Tokens[0]).IsEqualTo(source.Token);
        await Assert.That(resolver.Tokens[1]).IsEqualTo(source.Token);
    }

    [Test]
    public async Task ReadAsync_CanceledWhileTheExternalSubsetLoads_ThrowsOperationCanceled(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = new CancellationTokenSource();
        var resolver = new TokenResolver { CancelOnResolve = source };

        await Assert.That(async () => await ReadAsync(resolver, source.Token)).Throws<OperationCanceledException>();
    }

    [Test]
    public async Task Handler_WithExternalAccess_KeepsTheTokenOnTheSharedLoader(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = new CancellationTokenSource();
        var handler = new DtdDoctypeHandler(XmlReaderLimits.Default, LoaderHarness.Open(new TokenResolver()), null)
        {
            Token = source.Token,
        };

        await Assert.That(handler.Token).IsEqualTo(source.Token);
        await Assert.That(handler.External!.Loader.Token).IsEqualTo(source.Token);
    }

    [Test]
    public async Task Handler_WithoutExternalAccess_IgnoresTheToken(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = new CancellationTokenSource();
        var handler = new DtdDoctypeHandler(XmlReaderLimits.Default) { Token = source.Token };

        await Assert.That(handler.Token).IsEqualTo(CancellationToken.None);
    }

    [Test]
    public async Task ReadAsync_WithDtdProcessingAndNoExternalAccess_Completes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("<!DOCTYPE d [<!ELEMENT d ANY>]><d/>"));
        var options = XmlReaderOptions.Default.WithDtdProcessing(true);
        using var reader = new XmlStreamReader<RecordingXmlSink>(stream, new RecordingXmlSink(), options);

        await Assert.That(await reader.ReadAsync(cancellationToken)).IsEqualTo(XmlReadStatus.Completed);
    }
}
