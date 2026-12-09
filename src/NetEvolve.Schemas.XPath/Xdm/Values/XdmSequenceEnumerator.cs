namespace NetEvolve.Schemas.XPath.Xdm.Values;

using System.Runtime.InteropServices;

/// <summary>Enumerates the items of a sequence without allocating.</summary>
[StructLayout(LayoutKind.Auto)]
public ref struct XdmSequenceEnumerator
{
    private readonly XdmItem[]? _array;
    private readonly XdmItem _single;
    private readonly int _count;
    private int _index;

    internal XdmSequenceEnumerator(XdmSequence sequence)
    {
        _count = sequence.Count;
        _single = default;
        _array = null;
        if (sequence.TryGetArray(out var array))
        {
            _array = array;
        }
        else if (_count == 1)
        {
            _single = sequence[0];
        }

        _index = -1;
    }

    /// <summary>Gets the current item.</summary>
    public readonly XdmItem Current => _array is null ? _single : _array[_index];

    /// <summary>Advances to the next item.</summary>
    /// <returns><see langword="true"/> when there is one.</returns>
    public bool MoveNext() => ++_index < _count;
}
