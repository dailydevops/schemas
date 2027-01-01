namespace NetEvolve.Schemas.XPath.Collations.Uca;

using System;

/// <summary>
/// Walks a string and yields the nonzero weights of one level (primary, secondary, case, tertiary, or quaternary) of its collation elements, in order: a code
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
    private readonly bool _numeric;
    private readonly UcaReorder? _reorder;
    private readonly int _firstVariable;
    private readonly int _endVariable;
    private bool _afterVariable;
    private bool _inNumber;
    private int _digitsLeft;
    private ulong _consumed;
    private int _consumedBase;

    // A mark further than this many UTF-16 units from the start of a contraction never joins it: the scan for a discontiguous contraction is bounded,
    // so a long run of marks costs a constant per starter, not a quadratic scan.
    private const int ContractionWindow = 64;

    /// <summary>Initializes a new instance of the <see cref="UcaLevelReader"/> struct.</summary>
    /// <param name="text">The text.</param>
    /// <param name="table">The table.</param>
    /// <param name="level">The level to read.</param>
    /// <param name="options">The parameters that change the weights.</param>
    public UcaLevelReader(ReadOnlySpan<char> text, DucetTable table, UcaLevel level, UcaOptions options = default)
    {
        _numeric = options.Numeric;
        _reorder = options.Reorder;
        (_firstVariable, _endVariable) =
            options.Alternate == UcaAlternate.NonIgnorable ? (0, 0) : table.VariableRange(options.MaxVariable);
        _afterVariable = false;
        _inNumber = false;
        _digitsLeft = 0;
        _consumed = 0;
        _consumedBase = 0;
        Source = 0;
        _text = text;
        _table = table;
        _level = level;
        _position = 0;
        _element = 0;
        _elementEnd = 0;
        _pending = 0;
    }

    /// <summary>Gets the index in the text of the code point that gave the last weight.</summary>
    public int Source { get; private set; }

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

            if (_digitsLeft > 0)
            {
                _digitsLeft--;
                Source = _position;
                weight = DigitValue(ReadCodePoint()) + 1;
                return true;
            }

            if (_consumed != 0)
            {
                SkipConsumed();
            }

            if (_position >= _text.Length)
            {
                weight = 0;
                return false;
            }

            var start = _position;
            Source = start;
            var codePoint = ReadCodePoint();
            if (_numeric && TryStartNumber(codePoint, start, out weight))
            {
                if (weight != 0)
                {
                    return true;
                }

                continue;
            }

            if (_table.StartsContraction(codePoint) && TryContraction(codePoint, start))
            {
                continue;
            }

            if (_table.TryGetElements(codePoint, out _element, out _elementEnd))
            {
                continue;
            }

            _afterVariable = false;

            // The first implicit element carries the primary weight and the common secondary and tertiary weights, the second only a primary weight.
            switch (_level)
            {
                case UcaLevel.Primary:
                    _table.GetImplicit(codePoint, out weight, out _pending);
                    weight = Primary(weight);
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
                case UcaLevel.Quaternary:
                    weight = HighestQuaternary;
                    _pending = weight;
                    break;
                default:
                    weight = Tertiary(DucetTable.ImplicitTertiary);
                    break;
            }

            return true;
        }
    }

    // UTS #10, S2.1: the longest contraction whose code points are next to each other, then, while a longer contraction could still follow, the
    // nonstarters after it that are not blocked from it (no starter, and no mark of the same or a higher combining class between them), each
    // added when the extended sequence has an entry of its own. An added mark is consumed: it is not read again, while the marks skipped
    // before it are. Returns false when the code point starts no contraction here; _position is just behind the first code point then.
    private bool TryContraction(int first, int start)
    {
        var limit = NextConsumed(start);
        var found = _table.TryMatchContiguous(
            _text.Slice(0, limit),
            start,
            first,
            out var length,
            out var elementFrom,
            out var elementTo
        );
        Span<int> sequence = stackalloc int[_table.MaxContractionLength];
        var count = 0;
        if (found)
        {
            var at = start;
            while (at < start + length)
            {
                sequence[count++] = ReadCodePointAt(ref at);
            }
        }
        else
        {
            sequence[count++] = first;
            length = _position - start;
        }

        var end = start + length;
        var scan = end;
        var reach = Math.Min(_text.Length, start + ContractionWindow);
        var blocked = 0;
        while (scan < reach && count < sequence.Length && _table.HasLongerContraction(sequence.Slice(0, count)))
        {
            if (IsConsumed(scan))
            {
                scan++;
                continue;
            }

            var next = scan;
            var codePoint = ReadCodePointAt(ref next);
            var combining = CanonicalDecomposition.CombiningClass(codePoint);
            if (combining == 0 || next > reach)
            {
                break;
            }

            if (combining > blocked)
            {
                sequence[count] = codePoint;
                if (_table.TryGetContraction(sequence.Slice(0, count + 1), out var extendedFrom, out var extendedTo))
                {
                    count++;
                    (elementFrom, elementTo) = (extendedFrom, extendedTo);
                    found = true;
                    Consume(start, scan, next);
                    scan = next;
                    continue;
                }
            }

            blocked = Math.Max(blocked, combining);
            scan = next;
        }

        if (!found)
        {
            return false;
        }

        _position = end;
        _element = elementFrom;
        _elementEnd = elementTo;
        return true;
    }

    private int ReadCodePointAt(ref int index)
    {
        int codePoint = _text[index++];
        if (char.IsHighSurrogate((char)codePoint) && index < _text.Length && char.IsLowSurrogate(_text[index]))
        {
            codePoint = char.ConvertToUtf32((char)codePoint, _text[index++]);
        }

        return codePoint;
    }

    // Marks the units first up to last as consumed, in a window that starts at the units of the current contraction.
    private void Consume(int windowStart, int first, int last)
    {
        if (_consumed != 0)
        {
            var shift = windowStart - _consumedBase;
            _consumed = shift >= ContractionWindow ? 0 : _consumed >> shift;
        }

        _consumedBase = windowStart;
        for (var i = first; i < last; i++)
        {
            _consumed |= 1UL << (i - windowStart);
        }
    }

    private readonly bool IsConsumed(int index)
    {
        var offset = index - _consumedBase;
        return (uint)offset < ContractionWindow && ((_consumed >> offset) & 1) != 0;
    }

    // The index of the first consumed unit after a position, or the length of the text.
    private readonly int NextConsumed(int position)
    {
        if (_consumed != 0)
        {
            for (var i = position + 1; i < _text.Length && i - _consumedBase < ContractionWindow; i++)
            {
                if (IsConsumed(i))
                {
                    return i;
                }
            }
        }

        return _text.Length;
    }

    private void SkipConsumed()
    {
        while (_position < _text.Length && IsConsumed(_position))
        {
            _position++;
        }

        if (_position - _consumedBase >= ContractionWindow)
        {
            _consumed = 0;
        }
    }

    private int ReadCodePoint()
    {
        int codePoint = _text[_position++];
        if (char.IsHighSurrogate((char)codePoint) && _position < _text.Length && char.IsLowSurrogate(_text[_position]))
        {
            codePoint = char.ConvertToUtf32((char)codePoint, _text[_position++]);
        }

        return codePoint;
    }

    // numeric=yes. At the start of a run of decimal digits the leading zeros are skipped on every level. At the primary level the run is
    // then the primary weight of the digit zero, the number of digits, and the digit values, so a longer number is greater; the other
    // levels read the elements of the remaining digits as usual. Returns false when the code point needs no special handling.
    private bool TryStartNumber(int codePoint, int start, out int weight)
    {
        weight = 0;
        var value = DigitValue(codePoint);
        var atStart = !_inNumber;
        _inNumber = value >= 0;
        if (value < 0 || !atStart)
        {
            return false;
        }

        var first = start;
        var after = _position;
        while (value == 0 && after < _text.Length)
        {
            _position = after;
            var next = DigitValue(ReadCodePoint());
            if (next < 0)
            {
                break;
            }

            first = after;
            after = _position;
            value = next;
        }

        _position = first;
        if (_level != UcaLevel.Primary)
        {
            // The first significant digit is read again as an ordinary character.
            return true;
        }

        var count = 0;
        while (_position < _text.Length && DigitValue(ReadCodePoint()) >= 0)
        {
            count++;
        }

        _position = first;
        Source = first;
        _digitsLeft = count;
        _pending = count;
        _inNumber = false;
        _afterVariable = false;
        weight = _table.FirstPrimary('0');
        return true;
    }

    // The zero of every run of ten decimal digits (general category Nd) of UnicodeData.txt 18.0.0, pinned by
    // tests/conformance/suites/ucd.json; the platform's character data differs between the target frameworks and is not used.
    private static readonly int[] DigitZeros =
    [
        0x0030,
        0x0660,
        0x06F0,
        0x07C0,
        0x0966,
        0x09E6,
        0x0A66,
        0x0AE6,
        0x0B66,
        0x0BE6,
        0x0C66,
        0x0CE6,
        0x0D66,
        0x0DE6,
        0x0E50,
        0x0ED0,
        0x0F20,
        0x1040,
        0x1090,
        0x17E0,
        0x1810,
        0x1946,
        0x19D0,
        0x1A80,
        0x1A90,
        0x1B50,
        0x1BB0,
        0x1C40,
        0x1C50,
        0xA620,
        0xA8D0,
        0xA900,
        0xA9D0,
        0xA9F0,
        0xAA50,
        0xABF0,
        0xFF10,
        0x104A0,
        0x10D30,
        0x10D40,
        0x11066,
        0x110F0,
        0x11136,
        0x111D0,
        0x112F0,
        0x11450,
        0x114D0,
        0x11650,
        0x116C0,
        0x116D0,
        0x116DA,
        0x11730,
        0x118E0,
        0x11950,
        0x11BF0,
        0x11C50,
        0x11D50,
        0x11DA0,
        0x11DE0,
        0x11F50,
        0x16130,
        0x16A60,
        0x16AC0,
        0x16B50,
        0x16D70,
        0x1CCF0,
        0x1D7CE,
        0x1D7D8,
        0x1D7E2,
        0x1D7EC,
        0x1D7F6,
        0x1E140,
        0x1E2F0,
        0x1E4F0,
        0x1E5F1,
        0x1E950,
        0x1FBF0,
    ];

    // The value of a decimal digit, -1 for every other code point.
    private static int DigitValue(int codePoint)
    {
        var index = Array.BinarySearch(DigitZeros, codePoint);
        if (index < 0)
        {
            index = ~index - 1;
        }

        var value = index < 0 ? -1 : codePoint - DigitZeros[index];
        return value <= 9 ? value : -1;
    }

    // UTS #10, 4: a variable element is ignored up to the tertiary level (shifted: its primary weight moves to the quaternary level),
    // and so is every primary-ignorable element that follows it.
    private int ElementWeight(int index)
    {
        if (_endVariable != 0)
        {
            var primary = _table.PrimaryAt(index);
            if (primary >= _firstVariable && primary < _endVariable)
            {
                _afterVariable = true;
                return _level == UcaLevel.Quaternary ? primary : 0;
            }

            if (primary != 0)
            {
                _afterVariable = false;
            }
            else if (_afterVariable)
            {
                return 0;
            }
        }

        return _level switch
        {
            UcaLevel.Primary => Primary(_table.PrimaryAt(index)),
            UcaLevel.Secondary => _table.SecondaryAt(index),
            UcaLevel.Case or UcaLevel.CaseUpperFirst => _table.PrimaryAt(index) == 0
                ? 0
                : Case(_table.TertiaryAt(index)),
            UcaLevel.Quaternary => _table.TertiaryAt(index) == 0 ? 0 : HighestQuaternary,
            _ => Tertiary(_table.TertiaryAt(index)),
        };
    }

    // The primary weight after the reordering (reorder), which leaves a weight of a variable element or a digit as it is.
    private readonly int Primary(int weight) => _reorder is null || weight == 0 ? weight : _reorder.Map(weight);

    private const int HighestQuaternary = 0xFFFF;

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
