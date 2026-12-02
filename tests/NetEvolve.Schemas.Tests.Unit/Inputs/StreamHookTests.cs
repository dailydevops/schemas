namespace NetEvolve.Schemas.Tests.Unit.Inputs;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Resources;

/// <summary>The protected hook that lets a format read a stream asynchronously instead of buffering it.</summary>
public class StreamHookTests
{
    private sealed class HookValidator(ValidationLimits? limits = null)
        : SchemaValidatorBase(limits ?? ValidationLimits.Default, DenyAllResourceResolver.Instance)
    {
        internal int HookCalls { get; private set; }

        internal int CoreCalls { get; private set; }

        internal string? SystemId { get; private set; }

        internal CancellationToken Token { get; private set; }

        internal long Consumed { get; private set; }

        protected override ValidationResult ValidateCore(in DocumentSource source, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CoreCalls++;
            return ValidationResult.Valid;
        }

        protected override async ValueTask<ValidationResult> ValidateStreamAsync(
            Stream stream,
            string? systemId,
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            HookCalls++;
            SystemId = systemId;
            Token = cancellationToken;
            var buffer = new byte[1024];
            int read;
            while ((read = await stream.ReadAsync(buffer.AsMemory(), cancellationToken)) > 0)
            {
                Consumed += read;
            }

            return ValidationResult.Valid;
        }
    }

    private static ValidationResult SyncStream(HookValidator validator, Stream stream) =>
        validator.Validate(stream, "urn:doc");

    [Test]
    public async Task ValidateAsync_Stream_RunsTheHookWithTheSystemIdAndTheToken(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var validator = new HookValidator();
        using var stream = new MemoryStream(new byte[100]);

        var result = await validator.ValidateAsync(stream, "urn:doc", cancellationToken);

        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(validator.HookCalls).IsEqualTo(1);
        await Assert.That(validator.CoreCalls).IsEqualTo(0);
        await Assert.That(validator.SystemId).IsEqualTo("urn:doc");
        await Assert.That(validator.Token).IsEqualTo(cancellationToken);
        await Assert.That(validator.Consumed).IsEqualTo(100);
    }

    [Test]
    public async Task Validate_Stream_StaysBufferedAndSkipsTheHook()
    {
        var validator = new HookValidator();
        using var stream = new MemoryStream(new byte[100]);

        var result = SyncStream(validator, stream);

        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(validator.HookCalls).IsEqualTo(0);
        await Assert.That(validator.CoreCalls).IsEqualTo(1);
    }

    [Test]
    public async Task ValidateAsync_Stream_ABreachOfMaxInputSizeInsideTheHook_ReturnsNes0001(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var validator = new HookValidator(ValidationLimits.Default.WithMaxInputSize(50));
        using var stream = new TrackingStream(new byte[100], canSeek: false);

        var result = await validator.ValidateAsync(stream, "urn:doc", cancellationToken);

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[0].Code.ToString()).IsEqualTo("NES0001");
        await Assert.That(stream.BytesRead).IsLessThanOrEqualTo(51);
    }
}
