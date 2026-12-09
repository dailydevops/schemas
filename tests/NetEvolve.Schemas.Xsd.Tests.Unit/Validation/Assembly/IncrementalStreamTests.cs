namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Assembly;

using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

public class IncrementalStreamTests
{
    private const int ChunkCeiling = 64 * 1024;

    [Test]
    public async Task ValidateAsync_Stream_ReadsInBoundedChunksInsteadOfBufferingTheDocument(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var document = Document(40_000, "1");
        using var stream = new RecordingStream(Encoding.UTF8.GetBytes(document));
        var validator = AssemblyFixture.Build(AssemblyFixture.Schema);

        var result = await validator.ValidateAsync(stream, AssemblyFixture.InstanceId, cancellationToken);

        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(stream.Length).IsGreaterThan(ChunkCeiling * 4);
        await Assert.That(stream.LargestRequest).IsLessThanOrEqualTo(ChunkCeiling);
    }

    [Test]
    public async Task ValidateAsync_Stream_GivesTheIssuesOfTheBufferedRun(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var bytes = Encoding.UTF8.GetBytes(Document(2_000, "x"));
        var validator = AssemblyFixture.Build(AssemblyFixture.Schema);
        using var stream = new RecordingStream(bytes);

        var streamed = await validator.ValidateAsync(stream, AssemblyFixture.InstanceId, cancellationToken);
        var buffered = validator.Validate(bytes.AsSpan(), AssemblyFixture.InstanceId, cancellationToken);

        await Assert.That(streamed.IsValid).IsFalse();
        await Assert.That(AssemblyFixture.Same(streamed, buffered)).IsTrue();
    }

    private static string Document(int items, string value)
    {
        var text = new StringBuilder("<root xmlns=\"urn:t\">");
        for (var i = 0; i < items; i++)
        {
            _ = text.Append("<item>").Append(value).Append("</item>");
        }

        return text.Append("</root>").ToString();
    }

    private sealed class RecordingStream(byte[] content) : MemoryStream(content)
    {
        public int LargestRequest { get; private set; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            LargestRequest = Math.Max(LargestRequest, count);
            return base.Read(buffer, offset, count);
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LargestRequest = Math.Max(LargestRequest, buffer.Length);
            return base.ReadAsync(buffer, cancellationToken);
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LargestRequest = Math.Max(LargestRequest, count);
            return base.ReadAsync(buffer, offset, count, cancellationToken);
        }
    }
}
