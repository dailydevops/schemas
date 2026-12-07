namespace NetEvolve.Schemas.Xml.Tests.Unit.Input.Stream;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Input.Stream;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Tests.Unit.Contracts.Fakes;

#pragma warning disable CA1849, VSTHRD103 // The tests call the synchronous entry points on purpose.

/// <summary>Synchronous stream reading: <c>Read</c> and <c>Load(Stream)</c> give what the asynchronous path gives.</summary>
public class XmlStreamReaderSyncTests
{
    [Test]
    [MethodDataSource(typeof(XmlStreamReaderTests), nameof(XmlStreamReaderTests.Samples))]
    public async Task Read_SamplesAtEveryChunkAndBufferSize_GiveTheEventsOfTheSpanPath(string _, byte[] bytes)
    {
        var expected = StreamRuns.Span(bytes);

        foreach (var bufferSize in new[] { 1, 5, 4096 })
        {
            foreach (var seed in new[] { 17, 2026 })
            {
                var actual = StreamRuns.Sync(bytes, StreamRuns.Seeded(seed, 11), bufferSize, null);
                await Assert.That(actual).IsEqualTo(expected);
            }
        }
    }

    [Test]
    [MethodDataSource(typeof(XmlStreamReaderTests), nameof(XmlStreamReaderTests.Failures))]
    public async Task Read_Failures_GiveTheStatusAndDiagnosticOfTheAsynchronousRead(
        string _,
        byte[] bytes,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expected = await StreamRuns.StreamAsync(bytes, _ => 3, 4, null, cancellationToken);
        var actual = StreamRuns.Sync(bytes, _ => 3, 4, null);

        await Assert.That(actual).IsEqualTo(expected);
    }

    [Test]
    public async Task Read_StreamWithThrowingReadAsync_NeverCallsReadAsync()
    {
        using var stream = new SynchronousOnlyStream("<a><b>text</b></a>"u8.ToArray());
        using var reader = new XmlStreamReader<RecordingXmlSink>(stream, StreamRuns.NewSink());

        var status = reader.Read();

        await Assert.That(status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(stream.Reads).IsGreaterThan(0);
    }

    [Test]
    public async Task Read_AfterFinished_ReturnsTheSameStatus()
    {
        using var stream = new SynchronousOnlyStream("<a/>"u8.ToArray());
        using var reader = new XmlStreamReader<RecordingXmlSink>(stream, StreamRuns.NewSink());

        var first = reader.Read();
        var second = reader.Read();

        await Assert.That(second).IsEqualTo(first);
    }

    [Test]
    public async Task Load_Stream_GivesTheTreeOfTheSpanPathWithoutReadAsync()
    {
        const string xml = "<?xml version=\"1.0\"?><r a=\"1\"><c>café</c></r>";
        var bytes = new System.Text.UTF8Encoding(false).GetBytes(xml);
        using var stream = new SynchronousOnlyStream(bytes);

        var tree = XmlDocumentLoader.Load(stream);

        await Assert
            .That(tree.Document.StringValue)
            .IsEqualTo(XmlDocumentLoader.Load(bytes.AsSpan()).Document.StringValue);
        await Assert.That(stream.Reads).IsGreaterThan(0);
    }

    [Test]
    public async Task Load_MalformedStream_ThrowsXmlParseException()
    {
        using var stream = new SynchronousOnlyStream("<a><b></a>"u8.ToArray());

        _ = await Assert.That(() => XmlDocumentLoader.Load(stream)).Throws<XmlParseException>();
    }

    [Test]
    public async Task Load_NullStream_Throws() =>
        _ = await Assert.That(() => XmlDocumentLoader.Load((Stream)null!)).Throws<ArgumentNullException>();

    private sealed class SynchronousOnlyStream(byte[] data) : Stream
    {
        private int _position;

        internal int Reads { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            Reads++;
            var take = Math.Min(count, data.Length - _position);
            Array.Copy(data, _position, buffer, offset, take);
            _position += take;
            return take;
        }

        public override Task<int> ReadAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken
        ) => throw new InvalidOperationException("ReadAsync must not be called.");

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("ReadAsync must not be called.");

        public override void Flush() { }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
