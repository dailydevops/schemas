namespace NetEvolve.Schemas.XPath.Collations.Uca;

using System;

/// <summary>
/// Walks a string and yields the nonzero weights of one level (primary, secondary, or tertiary) of its collation elements, in order: a code
/// point with an entry yields the weights of its elements, a code point without one yields its implicit weights (UTS #10, 10.1.3). A stack-only cursor, so a comparison
/// allocates nothing.
/// </summary>
internal ref struct UcaLevelReader
{
    private readonly ReadOnlySpan<char> _text;
    private readonly DucetTable _table;
    private readonly UcaStrength _level;
    private int _position;
    private int _element;
    private int _elementEnd;
    private int _pending;

    /// <summary>Initializes a new instance of the <see cref="UcaLevelReader"/> struct.</summary>
    /// <param name="text">The text.</param>
    /// <param name="table">The table.</param>
    /// <param name="level">The level to read: <see cref="UcaStrength.Primary"/>, <see cref="UcaStrength.Secondary"/>, or <see cref="UcaStrength.Tertiary"/>.</param>
    public UcaLevelReader(ReadOnlySpan<char> text, DucetTable table, UcaStrength level)
    {
        _text = text;
        _table = table;
        _level = level;
        _position = 0;
        _element = 0;
        _elementEnd = 0;
        _pending = 0;
    }

    /// <summary>Reads the next nonzero weight of the level.</summary>
    /// <param name="weight">The weight, zero at the end.</param>
    /// <returns><see langword="false"/> at the end of the text.</returns>
    public bool TryNext(out int weight)
    {
        while (true)
        {
            if (_pending != 0)
            {
                weight = _pending;
                _pending = 0;
                return true;
            }

            if (_element < _elementEnd)
            {
                var index = _element++;
                var value = _level switch
                {
                    UcaStrength.Primary => _table.PrimaryAt(index),
                    UcaStrength.Secondary => _table.SecondaryAt(index),
                    _ => _table.TertiaryAt(index),
                };
                if (value != 0)
                {
                    weight = value;
                    return true;
                }

                continue;
            }

            if (_position >= _text.Length)
            {
                weight = 0;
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

            // The first implicit element carries the primary weight and the common secondary and tertiary weights, the second only a primary weight.
            switch (_level)
            {
                case UcaStrength.Primary:
                    _table.GetImplicit(codePoint, out weight, out _pending);
                    break;
                case UcaStrength.Secondary:
                    weight = DucetTable.ImplicitSecondary;
                    break;
                default:
                    weight = DucetTable.ImplicitTertiary;
                    break;
            }

            return true;
        }
    }
}
