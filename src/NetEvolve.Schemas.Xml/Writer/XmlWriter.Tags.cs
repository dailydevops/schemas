namespace NetEvolve.Schemas.Xml.Writer;

using System;
using System.Buffers;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.Xml.Contracts;

public sealed partial class XmlWriter
{
    private const int MaxCachedNameLength = 256;

    // The tags of the element names written before, one slot per local name symbol: the first prefix and namespace seen
    // keep the slot. Both arrays are pooled, so a writer allocates nothing for them.
    private Tag[] _tags = [];
    private char[] _markup = [];
    private int _markupLength;

    /// <summary>One element name, stored in the markup buffer as <c>&lt;q&lt;/q&gt;</c> for the qualified name q.</summary>
    [StructLayout(LayoutKind.Auto)]
    private struct Tag
    {
        public int Prefix;
        public int Uri;
        public int Start;

        /// <summary>The length of the qualified name, zero for a free slot.</summary>
        public int Length;
    }

    // A cached name has been written before, so it is known to be valid.
    private bool TryGetTag(XmlName name, out Tag tag)
    {
        var index = name.Local.Value;
        if ((uint)index < (uint)_tags.Length)
        {
            tag = _tags[index];
            return tag.Length != 0 && tag.Prefix == name.Prefix.Value && tag.Uri == name.NamespaceUri.Value;
        }

        tag = default;
        return false;
    }

    private void PutOpenTag(XmlName name)
    {
        if (TryGetTag(name, out var tag) || TryAddTag(name, out tag))
        {
            Put(new ReadOnlySpan<char>(_markup, tag.Start, tag.Length + 1));
            return;
        }

        PutMarkup("<", Str(name.Prefix), Str(name.Local), default);
    }

    private void PutEndTag(XmlName name)
    {
        if (TryGetTag(name, out var tag))
        {
            Put(new ReadOnlySpan<char>(_markup, tag.Start + tag.Length + 1, tag.Length + 3));
            return;
        }

        PutMarkup("</", Str(name.Prefix), Str(name.Local), ">");
    }

    private bool TryAddTag(XmlName name, out Tag tag)
    {
        tag = default;
        var index = name.Local.Value;
        if (index >= MaxCachedSymbols || ((uint)index < (uint)_tags.Length && _tags[index].Length != 0))
        {
            return false;
        }

        var prefix = Str(name.Prefix);
        var local = Str(name.Local);
        var length = prefix.Length == 0 ? local.Length : prefix.Length + 1 + local.Length;
        if (length > MaxCachedNameLength)
        {
            return false;
        }

        if (index >= _tags.Length)
        {
            Grow(ref _tags, _tags.Length, Math.Max(index + 1, 64));
        }

        var total = (2 * length) + 4;
        if (_markupLength + total > _markup.Length)
        {
            Grow(ref _markup, _markupLength, Math.Max(_markupLength + total, 256));
        }

        var span = _markup.AsSpan(_markupLength, total);
        span[0] = '<';
        var qualified = span.Slice(1, length);
        if (prefix.Length > 0)
        {
            prefix.AsSpan().CopyTo(qualified);
            qualified[prefix.Length] = ':';
        }

        local.AsSpan().CopyTo(qualified.Slice(length - local.Length));
        span[length + 1] = '<';
        span[length + 2] = '/';
        qualified.CopyTo(span.Slice(length + 3));
        span[total - 1] = '>';

        tag = new Tag
        {
            Prefix = name.Prefix.Value,
            Uri = name.NamespaceUri.Value,
            Start = _markupLength,
            Length = length,
        };
        _tags[index] = tag;
        _markupLength += total;

        return true;
    }

    private static void Grow<T>(ref T[] array, int used, int required)
    {
        var grown = ArrayPool<T>.Shared.Rent(Math.Max(array.Length * 2, required));
        Array.Clear(grown, 0, grown.Length);
        Array.Copy(array, grown, used);
        Return(ref array);
        array = grown;
    }

    private static void Return<T>(ref T[] array)
    {
        if (array.Length > 0)
        {
            ArrayPool<T>.Shared.Return(array);
            array = [];
        }
    }
}
