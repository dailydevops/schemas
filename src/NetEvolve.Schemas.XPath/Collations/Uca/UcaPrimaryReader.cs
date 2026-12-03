namespace NetEvolve.Schemas.XPath.Collations.Uca;

using System;

/// <summary>
/// Walks a string and yields the nonzero primary weights of its collation elements, in order: a code point with an entry yields the
/// primary weights of its elements, a code point without one yields its two implicit weights. A stack-only cursor, so a comparison
/// allocates nothing.
/// </summary>
internal ref struct UcaPrimaryReader
{
    private readonly ReadOnlySpan<char> _text;
    private readonly DucetTable _table;
    private int _position;
    private int _element;
    private int _elementEnd;
    private int _pending;

    /// <summary>Initializes a new instance of the <see cref="UcaPrimaryReader"/> struct.</summary>
    /// <param name="text">The text.</param>
    /// <param name="table">The table.</param>
    public UcaPrimaryReader(ReadOnlySpan<char> text, DucetTable table)
    {
        _text = text;
        _table = table;
        _position = 0;
        _element = 0;
        _elementEnd = 0;
        _pending = 0;
    }

    /// <summary>Reads the next nonzero primary weight.</summary>
    /// <param name="primary">The weight, zero at the end.</param>
    /// <returns><see langword="false"/> at the end of the text.</returns>
    public bool TryNext(out int primary)
    {
        while (true)
        {
            if (_pending != 0)
            {
                primary = _pending;
                _pending = 0;
                return true;
            }

            if (_element < _elementEnd)
            {
                var weight = _table.PrimaryAt(_element++);
                if (weight != 0)
                {
                    primary = weight;
                    return true;
                }

                continue;
            }

            if (_position >= _text.Length)
            {
                primary = 0;
                return false;
            }

            int codePoint = _text[_position++];
            if (
                char.IsHighSurrogate((char)codePoint)
                && _position < _text.Length
                && char.IsLowSurrogate(_text[_position])
            )
            {
                codePoint = char.ConvertToUtf32((char)codePoint, _text[_position++]);
            }

            if (_table.TryGetElements(codePoint, out _element, out _elementEnd))
            {
                continue;
            }

            _table.GetImplicit(codePoint, out primary, out _pending);
            return true;
        }
    }
}
