namespace NetEvolve.Schemas.Benchmarks.Xml.Pipeline;

using System.Xml.Linq;
using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;

/// <summary>
/// Loads a stream that only implements the synchronous read, like a stream that was not opened for asynchronous I/O,
/// against <c>XDocument.Load</c> on the same bytes. Its asynchronous read is the one of <see cref="Stream"/>, which runs
/// the synchronous read on the thread pool. <see cref="LoadStreamBlocking"/> is the asynchronous load that a synchronous
/// caller has to block on; <see cref="LoadSyncStream"/> is the synchronous entry point.
/// </summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
public class SyncStreamLoadBenchmarks
#pragma warning restore CA1515
{
    private readonly byte[] _document = PipelineBenchmarkInput.Document;

    /// <summary>Proves that the synchronous and the asynchronous load read the same document.</summary>
    [GlobalSetup]
    public void Setup()
    {
        var text = LoadSyncStream().Document.StringValue;
        if (!string.Equals(text, LoadStreamBlocking().Document.StringValue, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The synchronous and the asynchronous load disagree on the document.");
        }
    }

    /// <summary>Baseline: <c>XDocument.Load</c> reads the stream.</summary>
    /// <returns>The document.</returns>
    [Benchmark(Baseline = true)]
    public XDocument LoadSyncStreamSystemXml()
    {
        using var stream = new SyncOnlyStream(_document);
        return XDocument.Load(stream);
    }

    /// <summary>Loads the stream by blocking on the asynchronous load.</summary>
    /// <returns>The tree.</returns>
    [Benchmark]
    public XmlDocumentTree LoadStreamBlocking()
    {
        using var stream = new SyncOnlyStream(_document);
#pragma warning disable VSTHRD002 // The point of the benchmark is the blocking caller.
        return XmlDocumentLoader.LoadAsync(stream).AsTask().GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
    }

    /// <summary>Loads the stream with the synchronous entry point.</summary>
    /// <returns>The tree.</returns>
    [Benchmark]
    public XmlDocumentTree LoadSyncStream()
    {
        using var stream = new SyncOnlyStream(_document);
        return XmlDocumentLoader.Load(stream);
    }

    // Overrides only the synchronous read: ReadAsync is the base implementation that queues the read to the thread pool.
    private sealed class SyncOnlyStream(byte[] data) : Stream
    {
        private int _position;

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
            var take = Math.Min(count, data.Length - _position);
            Buffer.BlockCopy(data, _position, buffer, offset, take);
            _position += take;
            return take;
        }

        public override void Flush() { }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
