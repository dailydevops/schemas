namespace NetEvolve.Schemas.XPath.Collations.Uca;

using System;

/// <summary>
/// Walks a string and yields the nonzero weights of one level (primary, secondary, case, or tertiary) of its collation elements, in order: a code
/// point with an entry yields the weights of its elements, a code point without one yields its implicit weights (UTS #10, 10.1.3). A stack-only cursor, so a comparison
/// allocates nothing.
/// </summary>
internal ref struct UcaLevelReader
{
    private readonly ReadOnlySpan<char> _text;
    private readonly DucetTable _table;
    private readonly UcaLevel _level;
    private int _position;
    private int _element;
    private int _elementEnd;
    private int _pending;

    /// <summary>Initializes a new instance of the <see cref="UcaLevelReader"/> struct.</summary>
    /// <param name="text">The text.</param>
    /// <param name="table">The table.</param>
    /// <param name="level">The level to read.</param>
    public UcaLevelReader(ReadOnlySpan<char> text, DucetTable table, UcaLevel level)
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
                var value = ElementWeight(index);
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
                case UcaLevel.Primary:
                    _table.GetImplicit(codePoint, out weight, out _pending);
                    break;
                case UcaLevel.Secondary:
                    weight = DucetTable.ImplicitSecondary;
                    break;
                case UcaLevel.Case:
                case UcaLevel.CaseUpperFirst:
                    // Both implicit elements carry a primary weight, so both carry a (lowercase) case weight.
                    weight = Case(0);
                    _pending = weight;
                    break;
                default:
                    weight = Tertiary(DucetTable.ImplicitTertiary);
                    break;
            }

            return true;
        }
    }

    private readonly int ElementWeight(int index) =>
        _level switch
        {
            UcaLevel.Primary => _table.PrimaryAt(index),
            UcaLevel.Secondary => _table.SecondaryAt(index),
            UcaLevel.Case or UcaLevel.CaseUpperFirst => _table.PrimaryAt(index) == 0
                ? 0
                : Case(_table.TertiaryAt(index)),
            _ => Tertiary(_table.TertiaryAt(index)),
        };

    // The case weight of an element with a primary weight; the lowest is 1, because a level skips the weight 0. Only a tertiary weight
    // of the uppercase variants is uppercase; everything else is lowercase or uncased, and uncased sorts with lowercase.
    private readonly int Case(int tertiary)
    {
        var upper = IsUpper(tertiary);
        return (upper == (_level == UcaLevel.CaseUpperFirst)) ? 1 : 2;
    }

    // The tertiary weight as the level compares it: the case is removed after a case level, and moved above the variant when uppercase
    // sorts first (the variant keeps its order inside each case).
    private readonly int Tertiary(int weight)
    {
        if (weight == 0)
        {
            return 0;
        }

        var upper = IsUpper(weight);
        return _level switch
        {
            UcaLevel.TertiaryWithoutCase => upper ? weight - UpperOffset : weight,
            UcaLevel.TertiaryUpperFirst => upper ? weight - UpperOffset : weight + CaseStep,
            _ => weight,
        };
    }

    private const int CaseStep = 0x100;

    // The tertiary weights 0x02-0x06 are the lowercase variants (common, wide, compatibility, font, circled) and 0x08-0x0C the same
    // variants in uppercase (UTS #10, allkeys.txt); every other tertiary weight (kana, small forms, and so on) is uncased.
    private const int UpperOffset = 6;

    private static bool IsUpper(int tertiary) => tertiary is >= 0x08 and <= 0x0C;
}
