namespace NetEvolve.Schemas.Xml.Model;

using System;
using System.Buffers;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// The working columns that <see cref="XmlTreeBuilder"/> writes for every node: parallel pooled arrays with one length
/// and one capacity, so a row costs one capacity check instead of one per column.
/// </summary>
/// <remarks>Not thread-safe. <see cref="Count"/> and <see cref="Add"/> throw <see cref="ObjectDisposedException"/> after dispose.</remarks>
internal sealed class XmlTreeRows : IDisposable
{
    private const int InitialCapacity = 256;

    private int _capacity = InitialCapacity;
    private int _count;
    private bool _disposed;

    internal byte[] Kinds = ArrayPool<byte>.Shared.Rent(InitialCapacity);
    internal int[] Parents = ArrayPool<int>.Shared.Rent(InitialCapacity);
    internal XmlName[] Names = ArrayPool<XmlName>.Shared.Rent(InitialCapacity);
    internal int[] TextStarts = ArrayPool<int>.Shared.Rent(InitialCapacity);
    internal int[] OtherStarts = ArrayPool<int>.Shared.Rent(InitialCapacity);

    internal int Count
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _count;
        }
    }

    internal void Add(XmlNodeKind kind, int parent, XmlName name, int textStart, int otherStart)
    {
        var index = Count;
        if (index == _capacity)
        {
            Grow();
        }

        Kinds[index] = (byte)kind;
        Parents[index] = parent;
        Names[index] = name;
        TextStarts[index] = textStart;
        OtherStarts[index] = otherStart;
        _count = index + 1;
    }

    internal void Clear() => _count = 0;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ArrayPool<byte>.Shared.Return(Kinds);
        ArrayPool<int>.Shared.Return(Parents);
        ArrayPool<XmlName>.Shared.Return(Names);
        ArrayPool<int>.Shared.Return(TextStarts);
        ArrayPool<int>.Shared.Return(OtherStarts);
        (Kinds, Parents, Names, TextStarts, OtherStarts) = ([], [], [], [], []);
    }

    private void Grow()
    {
        var capacity = checked(_capacity * 2);
        Grow(ref Kinds, capacity);
        Grow(ref Parents, capacity);
        Grow(ref Names, capacity);
        Grow(ref TextStarts, capacity);
        Grow(ref OtherStarts, capacity);
        _capacity = capacity;
    }

    private void Grow<T>(ref T[] column, int capacity)
    {
        var grown = ArrayPool<T>.Shared.Rent(capacity);
        column.AsSpan(0, _count).CopyTo(grown);
        ArrayPool<T>.Shared.Return(column);
        column = grown;
    }
}
