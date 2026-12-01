namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Entry;

using System;
using System.Buffers;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.General;
using NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.Loader;
using NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.Subset;
using NetEvolve.Schemas.Xml.Tests.Unit.Input.Sequence;
using static NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Entry.DtdEntryFixture;

/// <summary>
/// A stream and a sequence of several segments run through the streaming readers and give exactly the issues of the
/// buffered run over the same document: DOCTYPE, external entities, and error positions included.
/// </summary>
public class DtdValidatorStreamingTests
{
    private const string Main = LoaderHarness.DocumentUri;

    private const string InternalEntity =
        "<!DOCTYPE r [<!ENTITY e \"<a/>\"><!ELEMENT r (a)><!ELEMENT a EMPTY>]>\n<r>&e;&e;\n<b/></r>";

    private const string IdErrors =
        "<!DOCTYPE r [<!ELEMENT r (a*)><!ELEMENT a EMPTY><!ATTLIST a id ID #REQUIRED ref IDREF #IMPLIED>]>\n<r>\n<a id=\"x\"/>\n<a id=\"x\" ref=\"nope\"/>\n</r>";

    private const string NotWellFormed = "<!DOCTYPE r [<!ELEMENT r ANY>]>\n<r>\n  <x>\n</r>";

    private const string UndeclaredEntity = "<!DOCTYPE r [<!ELEMENT r ANY>]><r>&nope;</r>";

    private const string ExternalSubset = "<!DOCTYPE r SYSTEM \"ext.dtd\">\n<r>\n<a/>\n<b/>\n</r>";

    private const string ExternalEntity =
        "<!DOCTYPE doc [<!ENTITY e SYSTEM \"e.ent\"><!ELEMENT doc ANY><!ELEMENT a EMPTY>]>\n<doc>\n&e;\n</doc>";

    private static readonly string[] Documents =
    [
        ValidNote,
        TwoErrors,
        InternalEntity,
        IdErrors,
        NotWellFormed,
        UndeclaredEntity,
        ExternalSubset,
        ExternalEntity,
        "<r/>",
        "",
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!DOCTYPE r [<!ELEMENT r (#PCDATA)>]><r>é€</r>",
    ];

    private static IDtdValidator Open()
    {
        var resolver = new RecordingResolver()
            .Add(SubsetHarness.SubsetUri, LoaderHarness.Utf8("<!ELEMENT r (a)><!ELEMENT a EMPTY>"))
            .Add(GeneralHarness.EntityUri, LoaderHarness.Utf8("<a/><b/>"));

        return Build(b =>
            b.WithResolver(resolver)
                .WithAllowExternalSubset(true)
                .WithAllowExternalGeneralEntities(true)
                .WithAllowExternalParameterEntities(true)
        );
    }

    private static string[] Lines(ValidationResult result) => [.. Describe(result), $"truncated={result.IsTruncated}"];

    [Test]
    public async Task EveryDocument_ThroughAStreamOfAnyReadSize_GivesTheIssuesOfTheBufferedRun(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var validator = Open();
        foreach (var xml in Documents)
        {
            var bytes = Utf8(xml);
            var expected = Lines(
                await validator.ValidateAsync(new ReadOnlyMemory<byte>(bytes), Main, cancellationToken)
            );
            foreach (var chunk in new[] { 1, 3, 4096, 1 << 20 })
            {
                using var stream = new SlowStream(bytes, chunk);
                var actual = Lines(await validator.ValidateAsync(stream, Main, cancellationToken));

                await Assert.That(actual).IsEquivalentTo(expected).Because($"chunk {chunk}: {xml}");
            }
        }
    }

    [Test]
    public async Task EveryDocument_ThroughASequenceOfSeveralSegments_GivesTheIssuesOfTheBufferedRun(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var validator = Open();
        foreach (var xml in Documents)
        {
            var bytes = Utf8(xml);
            var chars = xml.ToCharArray();
            var expected = Lines(
                await validator.ValidateAsync(new ReadOnlyMemory<byte>(bytes), Main, cancellationToken)
            );
            foreach (var size in new[] { 1, 3, 17, 4097 })
            {
                var byteRun = await validator.ValidateAsync(
                    SequenceBuilder.Chunks(bytes, size),
                    Main,
                    cancellationToken
                );
                var charRun = await validator.ValidateAsync(
                    SequenceBuilder.Chunks(chars, size),
                    Main,
                    cancellationToken
                );

                await Assert.That(Lines(byteRun)).IsEquivalentTo(expected).Because($"bytes {size}: {xml}");
                await Assert.That(Lines(charRun)).IsEquivalentTo(expected).Because($"chars {size}: {xml}");
            }
        }
    }

    [Test]
    public async Task Sequence_WithExternalAccess_LoadsTheSubsetAndTheEntityRelativeToTheSystemId(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new RecordingResolver()
            .Add(
                SubsetHarness.SubsetUri,
                LoaderHarness.Utf8("<!ELEMENT r ANY><!ELEMENT a EMPTY><!ENTITY e SYSTEM \"e.ent\">")
            )
            .Add(GeneralHarness.EntityUri, LoaderHarness.Utf8("<a/>"));
        var validator = Build(b =>
            b.WithResolver(resolver).WithAllowExternalSubset(true).WithAllowExternalGeneralEntities(true)
        );
        var bytes = Utf8("<!DOCTYPE r SYSTEM \"ext.dtd\"><r>&e;</r>");

        var result = await validator.ValidateAsync(SequenceBuilder.Chunks(bytes, 5), Main, cancellationToken);

        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(resolver.Requests.Count).IsEqualTo(2);
        await Assert.That(resolver.Requests[0].ResolvedUri).IsEqualTo(SubsetHarness.SubsetUri);
        await Assert.That(resolver.Requests[1].ResolvedUri).IsEqualTo(GeneralHarness.EntityUri);
    }

    [Test]
    public async Task Stream_WithAFatalErrorEarly_IsNotReadToItsEnd(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var head = Utf8("<!DOCTYPE r [<!ELEMENT r ANY>]><r></x>");
        var bytes = new byte[2_000_000];
        head.CopyTo(bytes, 0);
        bytes.AsSpan(head.Length).Fill((byte)' ');
        using var stream = new SlowStream(bytes, int.MaxValue);

        var result = await Build().ValidateAsync(stream, Main, cancellationToken);

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(stream.BytesRead).IsLessThan(bytes.Length / 2);
    }

    [Test]
    public async Task Stream_ThatExceedsMaxInputSize_ReturnsNes0001Alone(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var validator = Build(b => b.WithLimits(ValidationLimits.Default.WithMaxInputSize(64)));
        var bytes = Utf8(ValidNote + new string(' ', 200));
        using var stream = new SlowStream(bytes, 7);

        var result = await validator.ValidateAsync(stream, Main, cancellationToken);

        await Assert.That(result.Issues.Count).IsEqualTo(1);
        await Assert.That(result.Issues[0].Code.ToString()).IsEqualTo("NES0001");
    }

    [Test]
    public async Task NonSeekableStream_ThatExceedsMaxInputSizeAfterAnEarlyFatalError_ReturnsNes0001Alone(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var validator = Build(b => b.WithLimits(ValidationLimits.Default.WithMaxInputSize(10_000)));
        var bytes = new byte[20_000];
        Utf8("<!DOCTYPE r [<!ELEMENT r ANY>]><r></x>").CopyTo(bytes, 0);
        bytes.AsSpan(40).Fill((byte)' ');
        using var stream = new NonSeekableStream(bytes);

        var result = await validator.ValidateAsync(stream, Main, cancellationToken);

        await Assert.That(result.Issues.Count).IsEqualTo(1);
        await Assert.That(result.Issues[0].Code.ToString()).IsEqualTo("NES0001");
    }

    private sealed class NonSeekableStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }

    [Test]
    public async Task Stream_WhoseTokenIsCanceledWhileReading_StopsReading()
    {
        using var source = new CancellationTokenSource();
        var bytes = Utf8(ValidNote + new string(' ', 100_000));
        using var stream = new SlowStream(bytes, 512)
        {
            OnRead = total =>
            {
                if (total >= 8192)
                {
                    source.Cancel();
                }
            },
        };

        await Assert
            .That(async () => await Build().ValidateAsync(stream, Main, source.Token))
            .Throws<OperationCanceledException>();
        await Assert.That(stream.BytesRead).IsLessThan(bytes.Length);
    }

    // Returns at most `chunk` bytes per read, like a slow network stream, and counts what it handed out.
    private sealed class SlowStream(byte[] bytes, int chunk) : MemoryStream(bytes)
    {
        public long BytesRead { get; private set; }

        public Action<long>? OnRead { get; set; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = base.Read(buffer, offset, Math.Min(count, chunk));
            BytesRead += read;
            OnRead?.Invoke(BytesRead);
            return read;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Read(buffer, offset, count));
        }

#if !NETFRAMEWORK && !NETSTANDARD2_0
        public override int Read(Span<byte> buffer)
        {
            var read = base.Read(buffer[..Math.Min(buffer.Length, chunk)]);
            BytesRead += read;
            OnRead?.Invoke(BytesRead);
            return read;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return new(Read(buffer.Span));
        }
#endif
    }
}
