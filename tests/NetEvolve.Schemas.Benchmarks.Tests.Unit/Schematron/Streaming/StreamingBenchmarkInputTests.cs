namespace NetEvolve.Schemas.Benchmarks.Tests.Unit.Schematron.Streaming;

using System.Text;
using NetEvolve.Schemas.Benchmarks.Schematron.Streaming;

/// <summary>The generator of the streaming benchmark: the same text for the same count, produced while it is read, never held.</summary>
public class StreamingBenchmarkInputTests
{
    private static string ReadAll(Stream stream, int chunk)
    {
        var bytes = new List<byte>();
        var buffer = new byte[chunk];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            bytes.AddRange(buffer.AsSpan(0, read).ToArray());
        }

        return Encoding.ASCII.GetString([.. bytes]);
    }

    [Test]
    public async Task Stream_ProducesTheListDocument_WhateverTheChunkSize(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var one = new GeneratedListStream(3);
        using var many = new GeneratedListStream(3);

        const string expected = "<list><i n=\"0\">1</i><i n=\"1\">1</i><i n=\"2\">1</i></list>";

        await Assert.That(ReadAll(one, 1)).IsEqualTo(expected);
        await Assert.That(ReadAll(many, 4096)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(0)]
    [Arguments(9)]
    [Arguments(10)]
    [Arguments(1234)]
    public async Task LengthOf_IsTheNumberOfBytesTheStreamProduces(int items)
    {
        using var stream = new GeneratedListStream(items);

        await Assert.That(ReadAll(stream, 512).Length).IsEqualTo((int)GeneratedListStream.LengthOf(items));
    }

    [Test]
    public async Task Stream_ReportsTheItemsProducedSoFar_AsItIsRead(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var seen = new List<int>();
        using var stream = new GeneratedListStream(1000, seen.Add);

        _ = ReadAll(stream, 64);

        await Assert.That(seen[0]).IsLessThan(100);
        await Assert.That(seen[^1]).IsEqualTo(1000);
        await Assert.That(seen).IsInOrder();
    }

    [Test]
    public async Task Stream_IsNotSeekable_SoItCannotBeBufferedByAccident()
    {
        using var stream = new GeneratedListStream(1);

        await Assert.That(stream.CanSeek).IsFalse();
        await Assert.That(stream.CanWrite).IsFalse();
    }

    [Test]
    public async Task Schema_NamesTheDocumentAndTheExpectedCount_AndTheInstanceIsSmall(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Encoding.UTF8.GetString(StreamingBenchmarkInput.Schema(12345));

        await Assert.That(schema).Contains(StreamingBenchmarkInput.DocumentUri);
        await Assert.That(schema).Contains("f:total() = 12345");
        await Assert.That(schema).Contains("streamable=\"yes\"");
        await Assert.That(StreamingBenchmarkInput.Instance.Length).IsLessThan(64);
    }
}
