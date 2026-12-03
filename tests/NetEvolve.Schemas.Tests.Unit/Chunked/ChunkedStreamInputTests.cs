namespace NetEvolve.Schemas.Tests.Unit.Chunked;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Tests.Unit.Formats;
using NetEvolve.Schemas.Tests.Unit.Inputs;

public class ChunkedStreamInputTests
{
    private static byte[] Pattern(int length)
    {
        var bytes = new byte[length];
        new Random(length).NextBytes(bytes);
        return bytes;
    }

    private static RecordingValidator Validator(long limit = 10_000_000, long threshold = 100) =>
        new(ValidationLimits.Default.WithMaxInputSize(limit)) { ChunkedStreamThreshold = threshold };

    private static ValidationResult Sync(
        RecordingValidator validator,
        System.IO.Stream stream,
        string? systemId = null
    ) => validator.Validate(stream, systemId);

    private static ValidationResult SyncCancel(
        RecordingValidator validator,
        System.IO.Stream stream,
        CancellationToken token
    ) => validator.Validate(stream, null, token);

    [Test]
    [Arguments(100_000, true)]
    [Arguments(200_000, true)]
    [Arguments(1_000_000, false)]
    public async Task Validate_Stream_AboveTheThreshold_ReachesTheCoreAsSegmentsWithTheSameBytes(
        int length,
        bool seekable,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var content = Pattern(length);
        using var stream = new TrackingStream(content, seekable);
        var validator = Validator();

        _ = Sync(validator, stream, "urn:doc");

        await Assert.That(validator.Calls).IsEqualTo(1);
        await Assert.That(validator.IsSingleSegment).IsFalse();
        await Assert.That(validator.Length).IsEqualTo((long)length);
        await Assert.That(validator.SystemId).IsEqualTo("urn:doc");
        await Assert.That((byte[])validator.Content!).IsEquivalentTo(content);
        await Assert.That(stream.IsDisposed).IsFalse();
        await Assert.That(stream.Position).IsEqualTo((long)length);
    }

    [Test]
    [Arguments(100_000)]
    [Arguments(300_000)]
    public async Task ValidateAsync_Stream_AboveTheThreshold_ReachesTheCoreAsSegmentsWithTheSameBytes(
        int length,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var content = Pattern(length);
        using var stream = new TrackingStream(content, canSeek: false);
        var validator = Validator();

        _ = await validator.ValidateAsync(stream, null, cancellationToken).ConfigureAwait(false);

        await Assert.That(validator.IsSingleSegment).IsFalse();
        await Assert.That((byte[])validator.Content!).IsEquivalentTo(content);
        await Assert.That(stream.IsDisposed).IsFalse();
    }

    [Test]
    public async Task Validate_Stream_BelowTheThreshold_StaysContiguous(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var content = Pattern(1_000);
        using var stream = new TrackingStream(content);
        var validator = Validator(threshold: 1_000);

        _ = Sync(validator, stream);

        await Assert.That(validator.IsSingleSegment).IsTrue();
        await Assert.That((byte[])validator.Content!).IsEquivalentTo(content);
    }

    [Test]
    public async Task Validate_Stream_DefaultThreshold_IsNotChunkedForTheDefaultLimit(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var stream = new TrackingStream(Pattern(300_000), canSeek: false);
        var validator = new RecordingValidator();

        _ = Sync(validator, stream);

        await Assert.That(validator.IsSingleSegment).IsTrue();
    }

    [Test]
    [Arguments(1)]
    [Arguments(7)]
    [Arguments(100)]
    [Arguments(4_093)]
    public async Task Validate_Stream_VariousReadSizes_YieldTheSameBytes(int chunk, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var content = Pattern(70_001);
        using var stream = new ProbeStream(content, canSeek: false, chunk: chunk);
        var validator = Validator();

        _ = Sync(validator, stream);

        await Assert.That((byte[])validator.Content!).IsEquivalentTo(content);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Validate_Stream_AboveTheLimit_ReportsTheLimitWithoutCallingTheCore(
        bool seekable,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var stream = new TrackingStream(Pattern(5_000), seekable);
        var validator = Validator(limit: 4_999);

        var result = Sync(validator, stream);

        await Assert.That(validator.Calls).IsEqualTo(0);
        await Assert.That(result.Issues[0].Code).IsEqualTo(CoreDiagnosticCodes.InputSizeLimitExceeded);
    }

    [Test]
    public async Task ValidateAsync_Stream_AboveTheLimit_ReportsTheLimitWithoutCallingTheCore(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var stream = new TrackingStream(Pattern(5_000), canSeek: false);
        var validator = Validator(limit: 4_999);

        var result = await validator.ValidateAsync(stream, null, cancellationToken).ConfigureAwait(false);

        await Assert.That(validator.Calls).IsEqualTo(0);
        await Assert.That(result.Issues[0].Code).IsEqualTo(CoreDiagnosticCodes.InputSizeLimitExceeded);
    }

    [Test]
    public async Task Validate_Stream_AtTheLimit_IsAccepted(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var stream = new TrackingStream(Pattern(5_000), canSeek: false);
        var validator = Validator(limit: 5_000);

        _ = Sync(validator, stream);

        await Assert.That(validator.Calls).IsEqualTo(1);
        await Assert.That(validator.Length).IsEqualTo(5_000L);
    }

    [Test]
    public async Task Validate_Stream_CanceledWhileReading_Throws(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var source = new CancellationTokenSource();
        using var stream = new TrackingStream(Pattern(50_000), canSeek: false) { OnRead = source.Cancel };
        var validator = Validator();

        await Assert.That(() => SyncCancel(validator, stream, source.Token)).Throws<OperationCanceledException>();
        await Assert.That(validator.Calls).IsEqualTo(0);
    }
}
