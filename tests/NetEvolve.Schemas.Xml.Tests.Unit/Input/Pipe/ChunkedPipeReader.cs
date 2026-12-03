#if NET10_0_OR_GREATER
namespace NetEvolve.Schemas.Xml.Tests.Unit.Input.Pipe;

using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO.Pipelines;
using System.Threading;
using System.Threading.Tasks;

/// <summary>A pipe reader that hands out its chunks one per read, so a document is split at a chosen byte boundary; it can end with an error.</summary>
internal sealed class ChunkedPipeReader(IReadOnlyList<byte[]> chunks, Exception? failure = null) : PipeReader
{
    private int _chunk;
    private int _offset;
    private ReadOnlySequence<byte> _last;

    public bool Completed { get; private set; }

    public override bool TryRead(out ReadResult result)
    {
        result = default;
        return false;
    }

    public override ValueTask<ReadResult> ReadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        while (_chunk < chunks.Count && _offset >= chunks[_chunk].Length)
        {
            _chunk++;
            _offset = 0;
        }

        if (_chunk >= chunks.Count)
        {
            _last = default;
            return failure is null
                ? new(new ReadResult(default, false, true))
                : ValueTask.FromException<ReadResult>(failure);
        }

        _last = new ReadOnlySequence<byte>(chunks[_chunk], _offset, chunks[_chunk].Length - _offset);
        return new(new ReadResult(_last, false, false));
    }

    public override void AdvanceTo(SequencePosition consumed) => AdvanceTo(consumed, consumed);

    public override void AdvanceTo(SequencePosition consumed, SequencePosition examined) =>
        _offset += _last.IsEmpty ? 0 : (int)_last.Slice(_last.Start, consumed).Length;

    public override void CancelPendingRead() { }

    public override void Complete(Exception? exception = null) => Completed = true;
}
#endif
