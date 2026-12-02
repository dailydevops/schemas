namespace NetEvolve.Schemas.Xml.Tests.Unit.Input.Stream;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

/// <summary>A read-only stream whose first read waits for <see cref="Release"/>, like a read that awaits the network.</summary>
internal sealed class GatedReadStream : System.IO.Stream
{
    private readonly byte[] _data;
    private readonly TaskCompletionSource<bool> _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<bool> _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _position;

    internal GatedReadStream(byte[] data) => _data = data;

    /// <summary>Gets a task that completes when the first read has started and waits at the gate.</summary>
#pragma warning disable VSTHRD003 // the gate is a TaskCompletionSource that the test owns
    internal Task FirstReadStarted => _started.Task;
#pragma warning restore VSTHRD003

    internal bool IsDisposed { get; private set; }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>Lets the waiting read return its bytes.</summary>
    internal void Release() => _gate.TrySetResult(true);

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadCoreAsync(buffer.AsMemory(offset, count)).AsTask();

    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        ReadCoreAsync(buffer);

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override void Flush() { }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        base.Dispose(disposing);
    }

    private async ValueTask<int> ReadCoreAsync(Memory<byte> buffer)
    {
        _ = _started.TrySetResult(true);
#pragma warning disable VSTHRD003 // the gate is a TaskCompletionSource that the test owns
        _ = await _gate.Task.ConfigureAwait(false);
#pragma warning restore VSTHRD003
        var take = Math.Min(buffer.Length, _data.Length - _position);
        _data.AsSpan(_position, take).CopyTo(buffer.Span);
        _position += take;

        return take;
    }
}
