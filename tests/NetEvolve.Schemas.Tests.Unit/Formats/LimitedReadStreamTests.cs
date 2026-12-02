#pragma warning disable CA1849, CA1835, VSTHRD103 // The sync and array overloads are the members under test.
namespace NetEvolve.Schemas.Tests.Unit.Formats;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Formats;

public sealed class LimitedReadStreamTests
{
    private static LimitedReadStream Create(int length, long limit, bool seekable = false)
    {
        var bytes = new byte[length];
        Stream inner = seekable ? new MemoryStream(bytes) : new ForwardOnlyStream(bytes);
        return new LimitedReadStream(inner, limit);
    }

    [Test]
    public async Task Read_Array_StopsOneByteAfterTheLimit(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var stream = Create(100, 10);
        var buffer = new byte[50];

        var read = stream.Read(buffer, 0, buffer.Length);

        await Assert.That(read).IsEqualTo(11);
        await Assert.That(stream.IsExceeded).IsTrue();
        await Assert.That(stream.Read(buffer, 0, buffer.Length)).IsEqualTo(0);
    }

    [Test]
    public async Task Read_Span_StopsOneByteAfterTheLimit(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var stream = Create(100, 10);
        var read = stream.Read(new byte[50].AsSpan());

        await Assert.That(read).IsEqualTo(11);
        await Assert.That(stream.IsExceeded).IsTrue();
    }

    [Test]
    public async Task ReadAsync_Array_WithinLimit_IsNotExceeded(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var stream = Create(5, 10);
        var read = await stream.ReadAsync(new byte[50], 0, 50, cancellationToken);

        await Assert.That(read).IsEqualTo(5);
        await Assert.That(stream.IsExceeded).IsFalse();
    }

    [Test]
    public async Task ReadAsync_Memory_StopsOneByteAfterTheLimit(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var stream = Create(100, 10);
        var read = await stream.ReadAsync(new byte[50].AsMemory(), cancellationToken);

        await Assert.That(read).IsEqualTo(11);
        await Assert.That(stream.IsExceeded).IsTrue();
    }

    [Test]
    public async Task ReadAsync_Canceled_Throws(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var stream = Create(5, 10);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert
            .That(async () => await stream.ReadAsync(new byte[5], 0, 5, cts.Token))
            .Throws<OperationCanceledException>();
        await Assert
            .That(async () => await stream.ReadAsync(new byte[5].AsMemory(), cts.Token))
            .Throws<OperationCanceledException>();
        await Assert.That(async () => await stream.DrainAsync(cts.Token)).Throws<OperationCanceledException>();
    }

    [Test]
    public async Task DrainAsync_NonSeekable_ReadsUpToTheByteAfterTheLimit(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var stream = Create(10_000, 5000);

        await stream.DrainAsync(cancellationToken);

        await Assert.That(stream.IsExceeded).IsTrue();
    }

    [Test]
    public async Task DrainAsync_Seekable_ReadsNothing(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var stream = Create(100, 10, seekable: true);

        await stream.DrainAsync(cancellationToken);

        await Assert.That(stream.IsExceeded).IsFalse();
    }

    [Test]
    public async Task DrainAsync_AlreadyExceeded_ReturnsImmediately(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var stream = Create(100, 10);
        _ = stream.Read(new byte[50], 0, 50);

        await stream.DrainAsync(cancellationToken);

        await Assert.That(stream.IsExceeded).IsTrue();
    }

    [Test]
    public async Task Properties_DescribeAForwardOnlyReadStream(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var stream = Create(1, 1);

        await Assert.That(stream.CanRead).IsTrue();
        await Assert.That(stream.CanSeek).IsFalse();
        await Assert.That(stream.CanWrite).IsFalse();
        await Assert.That(() => stream.Length).Throws<NotSupportedException>();
        await Assert.That(() => stream.Position).Throws<NotSupportedException>();
        await Assert.That(() => stream.Position = 0).Throws<NotSupportedException>();
        await Assert.That(() => stream.Seek(0, SeekOrigin.Begin)).Throws<NotSupportedException>();
        await Assert.That(() => stream.SetLength(0)).Throws<NotSupportedException>();
        await Assert.That(() => stream.Write(new byte[1], 0, 1)).Throws<NotSupportedException>();
        stream.Flush();
    }

    private sealed class ForwardOnlyStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }
}
