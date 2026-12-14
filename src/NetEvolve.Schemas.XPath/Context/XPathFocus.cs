namespace NetEvolve.Schemas.XPath.Context;

using System.Runtime.InteropServices;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The focus of an evaluation (XPath 2.0, 2.1.2): context item, position, and size. A value, so a child focus costs no allocation.</summary>
[StructLayout(LayoutKind.Auto)]
internal readonly struct XPathFocus
{
    private readonly int _size;
    private readonly LazyFocusSize? _lazySize;

    private XPathFocus(XdmSequence value)
    {
        Value = value;
        Position = 1;
        _size = 1;
    }

    /// <summary>Creates a fixed focus (XPath 4.0, 2.2.2): the context value is the whole sequence, the position and the size are one.</summary>
    /// <param name="value">The context value.</param>
    /// <returns>The focus; a single item is the context item as usual.</returns>
    internal static XPathFocus Fixed(XdmSequence value) =>
        value.Count == 1 ? new XPathFocus(value[0], 1, 1) : new XPathFocus(value);

    internal XPathFocus(XdmItem? item, int position, int size, LazyFocusSize? lazySize = null)
    {
        Item = item;
        Position = position;
        _size = size;
        _lazySize = lazySize;
    }

    /// <summary>Gets the context item; <see langword="null"/> when the focus is absent.</summary>
    internal XdmItem? Item { get; }

    /// <summary>Gets the context value of a fixed focus that is not a single item (empty or longer); <see langword="null"/> otherwise.</summary>
    internal XdmSequence? Value { get; }

    /// <summary>Gets the one-based position; zero when the focus is absent.</summary>
    internal int Position { get; }

    /// <summary>Gets the size of the sequence the item came from; zero when the focus is absent; a lazy size is asked from the host once, on first use.</summary>
    internal int Size => _lazySize?.Get(Position) ?? _size;
}
