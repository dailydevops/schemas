namespace NetEvolve.Schemas.Xml.Writer;

using System;
using System.Buffers;
using System.Globalization;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Text.CharClasses;

public sealed partial class XmlWriter
{
    private const int ChunkHint = 512;
    private const int MaxCachedSymbols = 4096;
    private const byte NCNameFlag = 1;
    private const byte CharsFlag = 2;
    private const byte StrictFlag = 4;
    private const byte XmlNamespaceFlag = 8;
    private const byte OtherNamespaceFlag = 16;

    private string Str(XmlSymbol symbol) =>
        _names.TryGetString(symbol, out var text) && text is not null ? text : throw Error(XmlErrorCodes.XML3004);

    private static bool IsNCName(string name) =>
        name.Length > 0 && XmlCharClass.NameLength(name.AsSpan()) == name.Length && name.AsSpan().IndexOf(':') < 0;

    // Text outside content (comments, instructions, the document type declaration, URIs) cannot carry a reference.
    private void CheckChars(ReadOnlySpan<char> text)
    {
        if (!IsStrict(text, _xml11))
        {
            throw Error(XmlErrorCodes.XML0002);
        }
    }

    // Character data and attribute values: in a 1.1 document restricted characters are legal, they are written as references.
    private void CheckContent(ReadOnlySpan<char> text)
    {
        if ((_xml11 ? XmlCharClass.IndexOfNonChar11(text) : XmlCharClass.IndexOfNonChar(text)) >= 0)
        {
            throw Error(XmlErrorCodes.XML0002);
        }
    }

    private static bool IsStrict(ReadOnlySpan<char> text, bool xml11) =>
        xml11
            ? XmlCharClass.IndexOfRestrictedOrNonChar(text) < 0 && !HasLineEnd(text, xml11: true)
            : XmlCharClass.IndexOfNonChar(text) < 0;

    private bool HasLineEnd(ReadOnlySpan<char> text) => HasLineEnd(text, _xml11);

    private static bool HasLineEnd(ReadOnlySpan<char> text, bool xml11) =>
        xml11 ? text.IndexOfAny((char)13, (char)0x85, (char)0x2028) >= 0 : text.IndexOf((char)13) >= 0;

    // Validation results are kept per symbol: a symbol always resolves to the same text, and documents repeat few names.
    private bool IsValidNCName(XmlSymbol symbol) => IsValid(symbol, NCNameFlag, static text => IsNCName(text));

    private bool HasOnlyChars(XmlSymbol symbol) =>
        _xml11
            ? IsValid(symbol, StrictFlag, static text => IsStrict(text.AsSpan(), xml11: true))
            : IsValid(symbol, CharsFlag, static text => XmlCharClass.IndexOfNonChar(text.AsSpan()) < 0);

    private bool IsValid(XmlSymbol symbol, byte flag, Func<string, bool> check)
    {
        var index = symbol.Value;
        if ((uint)index < (uint)_symbolFlags.Length && (_symbolFlags[index] & flag) != 0)
        {
            return true;
        }

        if (!check(Str(symbol)))
        {
            return false;
        }

        Remember(index, flag);

        return true;
    }

    private void Remember(int index, byte flag)
    {
        if (index < MaxCachedSymbols)
        {
            if (index >= _symbolFlags.Length)
            {
                GrowFlags(index + 1);
            }

            _symbolFlags[index] |= flag;
        }
    }

    // The xml namespace is compared once per symbol instead of once per name.
    private bool IsXmlNamespaceUri(XmlSymbol uri)
    {
        var index = uri.Value;
        if ((uint)index < (uint)_symbolFlags.Length)
        {
            var flags = _symbolFlags[index];
            if ((flags & XmlNamespaceFlag) != 0)
            {
                return true;
            }

            if ((flags & OtherNamespaceFlag) != 0)
            {
                return false;
            }
        }

        var isXml = string.Equals(Str(uri), XmlNamespace, StringComparison.Ordinal);
        Remember(index, isXml ? XmlNamespaceFlag : OtherNamespaceFlag);

        return isXml;
    }

    private void GrowFlags(int required)
    {
        var old = _symbolFlags;
        var grown = ArrayPool<byte>.Shared.Rent(Math.Max(old.Length * 2, required));
        Array.Clear(grown, 0, grown.Length);
        old.AsSpan().CopyTo(grown);
        _symbolFlags = grown;
        if (old.Length > 0)
        {
            ArrayPool<byte>.Shared.Return(old);
        }
    }

    private void ValidateName(XmlName name, bool attribute = false)
    {
        if (!IsValidNCName(name.Local) || (!name.Prefix.IsEmpty && !IsValidNCName(name.Prefix)))
        {
            throw Error(XmlErrorCodes.XML3004);
        }

        // Namespaces in XML 1.0, 3: the prefix xmlns must not be used, and xmlns is not an attribute name.
        if (
            (!name.Prefix.IsEmpty && string.Equals(Str(name.Prefix), "xmlns", StringComparison.Ordinal))
            || (attribute && name.Prefix.IsEmpty && string.Equals(Str(name.Local), "xmlns", StringComparison.Ordinal))
        )
        {
            throw Error(XmlErrorCodes.XML3002);
        }

        if (!HasOnlyChars(name.NamespaceUri))
        {
            throw Error(XmlErrorCodes.XML0002);
        }

        if (!name.Prefix.IsEmpty && name.NamespaceUri.IsEmpty)
        {
            throw Error(XmlErrorCodes.XML3001);
        }
    }

    private void Put(ReadOnlySpan<char> text)
    {
        if (_adapter is not null)
        {
            _adapter.Write(text);
            return;
        }

        while (!text.IsEmpty)
        {
            var span = _output.GetSpan(Math.Min(text.Length, ChunkHint));
            var count = Math.Min(span.Length, text.Length);
            if (count == 0)
            {
                throw new InvalidOperationException("The output returned an empty buffer.");
            }

            text.Slice(0, count).CopyTo(span);
            _output.Advance(count);
            text = text.Slice(count);
        }
    }

    private void Put(char c)
    {
        if (_adapter is not null)
        {
            _adapter.Write(c);
            return;
        }

        var span = _output.GetSpan(1);
        span[0] = c;
        _output.Advance(1);
    }

    // Writes head, the qualified name and tail. The byte path copies them as one unit.
    private void PutMarkup(ReadOnlySpan<char> head, string prefix, string local, ReadOnlySpan<char> tail)
    {
        var colon = prefix.Length > 0 ? 1 : 0;
        var length = head.Length + prefix.Length + colon + local.Length + tail.Length;
        if (_adapter is not null && _adapter.TryReserve(length, out var span))
        {
            head.CopyTo(span);
            span = span.Slice(head.Length);
            if (colon != 0)
            {
                prefix.AsSpan().CopyTo(span);
                span[prefix.Length] = ':';
                span = span.Slice(prefix.Length + 1);
            }

            local.AsSpan().CopyTo(span);
            tail.CopyTo(span.Slice(local.Length));
            return;
        }

        Put(head);
        if (colon != 0)
        {
            Put(prefix.AsSpan());
            Put(':');
        }

        Put(local.AsSpan());
        Put(tail);
    }

    private void PutQuoted(ReadOnlySpan<char> literal)
    {
        var quote = literal.IndexOf('"') >= 0 ? '\'' : '"';
        Put(quote);
        Put(literal);
        Put(quote);
    }

    private void PutCData(ReadOnlySpan<char> text)
    {
        Put("<![CDATA[");
        int index;
        while ((index = text.IndexOf("]]>".AsSpan())) >= 0)
        {
            Put(text.Slice(0, index + 2));
            Put("]]><![CDATA[");
            text = text.Slice(index + 2);
        }

        Put(text);
        Put("]]>");
    }

    // Bit c is set for each character below U+0040 that needs a reference: & < > and carriage return in text, plus quote, tab and line feed in attribute values.
    private const ulong TextMask = (1UL << 0x0D) | (1UL << '&') | (1UL << '<') | (1UL << '>');
    private const ulong AttributeMask = TextMask | (1UL << '"') | (1UL << 0x09) | (1UL << 0x0A);

    // Canonical XML does not escape the greater-than sign in attribute values.
    private const ulong C14nAttributeMask = AttributeMask & ~(1UL << '>');

    private void PutEscaped(ReadOnlySpan<char> text, bool attribute)
    {
        var mask = attribute ? (_c14n ? C14nAttributeMask : AttributeMask) : TextMask;
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            var listed = c < 0x40 && ((mask >> c) & 1) != 0;
            if (!listed && !(_xml11 && NeedsReference11(c)))
            {
                continue;
            }

            Put(text.Slice(start, i - start));
            if (listed && !(_xml11 && c == (char)13))
            {
                Put(Replacement(c, _c14n).AsSpan());
            }
            else
            {
                PutReference(c);
            }

            start = i + 1;
        }

        Put(text.Slice(start));
    }

    // Restricted controls (tab and line feed are not restricted), the C1 controls including U+0085, and U+2028: a reader would reject or change them.
    private static bool NeedsReference11(char c) =>
        c is (< (char)0x20 and not (char)9 and not (char)10) or (>= (char)0x7F and <= (char)0x9F) or (char)0x2028;

    private void PutReference(char c)
    {
        Put("&#x");
        Put(((int)c).ToString("X", CultureInfo.InvariantCulture).AsSpan());
        Put(';');
    }

    private static string Replacement(char c, bool c14n) =>
        c switch
        {
            '&' => "&amp;",
            '<' => "&lt;",
            '>' => "&gt;",
            '\r' => c14n ? "&#xD;" : "&#13;",
            '"' => "&quot;",
            '\t' => c14n ? "&#x9;" : "&#9;",
            _ => c14n ? "&#xA;" : "&#10;",
        };
}
