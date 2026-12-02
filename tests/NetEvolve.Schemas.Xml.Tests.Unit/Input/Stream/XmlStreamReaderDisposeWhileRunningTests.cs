namespace NetEvolve.Schemas.Xml.Tests.Unit.Input.Stream;

using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Input.Stream;
using NetEvolve.Schemas.Xml.Tests.Unit.Contracts.Fakes;

/// <summary>#1882: disposing a reader whose read still runs defers the release until the read ends.</summary>
public class XmlStreamReaderDisposeWhileRunningTests
{
    private static readonly byte[] Document = Encoding.UTF8.GetBytes("<a><b/></a>");

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Dispose_WhileAReadRuns_ReleasesTheBuffersWhenTheReadEnds(
        bool asynchronous,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var bytePool = new TrackingPool<byte>();
        var charPool = new TrackingPool<char>();
        var stream = new GatedReadStream(Document);
        var reader = new XmlStreamReader<RecordingXmlSink>(
            stream,
            StreamRuns.NewSink(),
            null,
            4,
            leaveOpen: false,
            bytePool,
            charPool
        );
        var pending = reader.ReadAsync(cancellationToken).AsTask();
        await stream.FirstReadStarted;

        if (asynchronous)
        {
            await reader.DisposeAsync();
        }
        else
        {
#pragma warning disable CA1849, VSTHRD103 // the synchronous path is under test
            reader.Dispose();
#pragma warning restore CA1849, VSTHRD103
        }

        await Assert.That(bytePool.Returned).IsEmpty();
        await Assert.That(charPool.Returned).IsEmpty();
        await Assert.That(stream.IsDisposed).IsFalse();

        stream.Release();
        var status = await pending;

        await Assert.That(status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(bytePool.AllReturned).IsTrue();
        await Assert.That(charPool.AllReturned).IsTrue();
        await Assert.That(stream.IsDisposed).IsTrue();
        await Assert
            .That(async () => await reader.ReadAsync(cancellationToken))
            .Throws<System.ObjectDisposedException>();
    }

    [Test]
    public async Task Dispose_WhileAReadRunsOverAStreamThatStaysOpen_LeavesTheStreamOpen(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var stream = new GatedReadStream(Document);
        var reader = new XmlStreamReader<RecordingXmlSink>(stream, StreamRuns.NewSink());
        var pending = reader.ReadAsync(cancellationToken).AsTask();
        await stream.FirstReadStarted;

        await reader.DisposeAsync();
        await reader.DisposeAsync();
        stream.Release();
        _ = await pending;

        await Assert.That(stream.IsDisposed).IsFalse();
    }
}
