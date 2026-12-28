namespace NetEvolve.Schemas.Xml.Datatypes.DateTime;

using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;

/// <summary>
/// A value of <c>xs:dateTime</c>, <c>xs:date</c>, or <c>xs:time</c> on the seven-property model: year, month, day, hour, minute,
/// second (a decimal), and an optional timezone offset. The properties are exact, so the year range, the fraction precision,
/// and the missing timezone of the value space are all kept.
/// </summary>
/// <remarks>
/// Limitations: a year has at most 17 digits (DT0011); a fraction is capped by the digit cap of <see cref="XsdDecimal"/> (DT0010);
/// leap days are decided by the year number, so in version 1.0 the year <c>-0001</c> follows the same rule as in version 1.1.
/// The timeline order, equality across timezones, and duration arithmetic live in the ordering namespace (DT-54).
/// The value of <c>date</c> has a zero time of day and the value of <c>time</c> has zero year, month, and day.
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public readonly struct XsdDateTime : IEquatable<XsdDateTime>
{
    private const int MaxYearDigits = 17;
    private const int MaxOffsetMinutes = 14 * 60;

    private readonly int _offset;
    private readonly bool _hasOffset;

    private XsdDateTime(
        XsdDateTimeKind kind,
        long year,
        int month,
        int day,
        int hour,
        int minute,
        XsdDecimal second,
        bool hasOffset,
        int offset
    )
    {
        Kind = kind;
        Year = year;
        Month = month;
        Day = day;
        Hour = hour;
        Minute = minute;
        Second = second;
        _hasOffset = hasOffset;
        _offset = offset;
    }

    /// <summary>Creates a value from already validated properties; the caller keeps the properties in range.</summary>
    internal static XsdDateTime Create(
        XsdDateTimeKind kind,
        long year,
        int month,
        int day,
        int hour,
        int minute,
        XsdDecimal second,
        int? offset
    ) => new(kind, year, month, day, hour, minute, second, offset.HasValue, offset.GetValueOrDefault());

    /// <summary>Gets the type the value belongs to.</summary>
    public XsdDateTimeKind Kind { get; }

    /// <summary>Gets the year; negative before the common era, and zero for a <c>time</c>.</summary>
    public long Year { get; }

    /// <summary>Gets the month, 1 to 12; zero for a <c>time</c>.</summary>
    public int Month { get; }

    /// <summary>Gets the day of the month; zero for a <c>time</c>.</summary>
    public int Day { get; }

    /// <summary>Gets the hour, 0 to 23; <c>24:00:00</c> is already mapped to the next day.</summary>
    public int Hour { get; }

    /// <summary>Gets the minute, 0 to 59.</summary>
    public int Minute { get; }

    /// <summary>Gets the second, at least 0 and less than 60, with the fraction kept exactly.</summary>
    public XsdDecimal Second { get; }

    /// <summary>Gets the timezone offset in minutes, <see langword="null"/> when the value has no timezone.</summary>
    public int? TimezoneOffsetMinutes => _hasOffset ? _offset : null;

    /// <summary>
    /// Parses a lexical form of one of the three types; the form must already be whitespace-collapsed. A year or a seconds
    /// fraction beyond the cap is reported only when the rest of the form is valid, the year first.
    /// </summary>
    /// <param name="lexical">The lexical form.</param>
    /// <param name="kind">The type whose lexical space applies.</param>
    /// <param name="version">The XSD version; year 0 exists only in <see cref="XsdVersion.V11"/>.</param>
    /// <returns>The value, or the error with the offset.</returns>
    public static ParseResult<XsdDateTime> Parse(ReadOnlySpan<char> lexical, XsdDateTimeKind kind, XsdVersion version)
    {
        if (kind == XsdDateTimeKind.DateTime && TryParseFixedDateTime(lexical, out var fixedValue))
        {
            return new(fixedValue);
        }

        return ParseFractionOrGeneral(lexical, kind, version);
    }

    // The fraction fast path sits behind the fixed-width one, not beside it: a second call site would stop the JIT from inlining
    // TryParseFixedDateTime into Parse, which slows the fixed forms.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static ParseResult<XsdDateTime> ParseFractionOrGeneral(
        ReadOnlySpan<char> lexical,
        XsdDateTimeKind kind,
        XsdVersion version
    )
    {
        if (
            kind == XsdDateTimeKind.DateTime
            && lexical.Length > 19
            && lexical[19] == '.'
            && TryParseFixedFractionDateTime(lexical, out var fractionValue)
        )
        {
            return new(fractionValue);
        }

        return ParseGeneral(lexical, kind, version);
    }

    // The general scanner; also the reference of the fixed-width fast path.
    internal static ParseResult<XsdDateTime> ParseGeneral(
        ReadOnlySpan<char> lexical,
        XsdDateTimeKind kind,
        XsdVersion version
    )
    {
        var pos = 0;
        var leading = ScanLeading(
            lexical,
            kind,
            version,
            ref pos,
            out var year,
            out var month,
            out var day,
            out var at,
            out var capAt
        );
        if (leading != DatatypeError.None)
        {
            return new(leading, at);
        }

        var hour = 0;
        var minute = 0;
        var second = XsdDecimal.Zero;
        var fractionCapAt = -1;
        if (kind is XsdDateTimeKind.DateTime or XsdDateTimeKind.Time)
        {
            var error = ScanTime(
                lexical,
                ref pos,
                out hour,
                out minute,
                out second,
                out fractionCapAt,
                out var errorOffset
            );
            if (error != DatatypeError.None)
            {
                return new(error, errorOffset);
            }
        }

        var offset = 0;
        var hasOffset = pos < lexical.Length;
        if (hasOffset && (!ScanOffset(lexical, ref pos, out offset) || pos != lexical.Length))
        {
            return new(DatatypeError.InvalidLexicalForm, pos);
        }

        if (capAt >= 0 || fractionCapAt >= 0)
        {
            return capAt >= 0
                ? new(DatatypeError.YearOrComponentCap, capAt)
                : new(DatatypeError.DigitCap, fractionCapAt);
        }

        if (hour == 24)
        {
            hour = 0;
            NextDay(kind, version, ref year, ref month, ref day);
        }

        return new(new XsdDateTime(kind, year, month, day, hour, minute, second, hasOffset, offset));
    }

    // Fast path for the fixed-width dateTime YYYY-MM-DDThh:mm:ss with no offset, Z, or +hh:mm. It accepts only forms whose value
    // does not depend on the version or on a cap, and whose result is certain; everything else (a fraction, hour 24, year 0000,
    // an invalid field, a longer year) is left to the general scanner, which also reports every error.
    private static bool TryParseFixedDateTime(ReadOnlySpan<char> text, out XsdDateTime value)
    {
        value = default;
        if (text.Length < 19)
        {
            return false;
        }

        var offsetStart = text.Length;
        if (text.Length != 19)
        {
            if (text.Length is not (20 or 25))
            {
                return false;
            }

            offsetStart = 19;
        }

        // One bounds check for the whole fixed part.
        var t = text.Slice(0, 19);
        if (t[4] != '-' || t[7] != '-' || t[10] != 'T' || t[13] != ':' || t[16] != ':')
        {
            return false;
        }

        var y0 = (uint)(t[0] - '0');
        var y1 = (uint)(t[1] - '0');
        var y2 = (uint)(t[2] - '0');
        var y3 = (uint)(t[3] - '0');
        var mo = ((uint)(t[5] - '0') * 10) + (uint)(t[6] - '0');
        var d = ((uint)(t[8] - '0') * 10) + (uint)(t[9] - '0');
        var h = ((uint)(t[11] - '0') * 10) + (uint)(t[12] - '0');
        var mi = ((uint)(t[14] - '0') * 10) + (uint)(t[15] - '0');
        var s = ((uint)(t[17] - '0') * 10) + (uint)(t[18] - '0');

        // A non-digit wraps to a large unsigned value, so the range checks reject it too.
        if (
            (y0 | y1 | y2 | y3) > 9
            || (uint)(t[5] - '0') > 9
            || (uint)(t[6] - '0') > 9
            || (uint)(t[8] - '0') > 9
            || (uint)(t[9] - '0') > 9
            || (uint)(t[11] - '0') > 9
            || (uint)(t[12] - '0') > 9
            || (uint)(t[14] - '0') > 9
            || (uint)(t[15] - '0') > 9
            || (uint)(t[17] - '0') > 9
            || (uint)(t[18] - '0') > 9
        )
        {
            return false;
        }

        var year = (long)((y0 * 1000) + (y1 * 100) + (y2 * 10) + y3);
        if (year == 0 || mo is < 1 or > 12 || d < 1 || h > 23 || mi > 59 || s > 59 || d > DaysInMonth(year, (int)mo))
        {
            return false;
        }

        var hasOffset = false;
        var offset = 0;
        if (offsetStart != text.Length)
        {
            hasOffset = true;
            if (text.Length == 20)
            {
                if (text[19] != 'Z')
                {
                    return false;
                }
            }
            else
            {
                var sign = text[19];
                if (
                    (sign != '+' && sign != '-')
                    || text[22] != ':'
                    || (uint)(text[20] - '0') > 9
                    || (uint)(text[21] - '0') > 9
                    || (uint)(text[23] - '0') > 9
                    || (uint)(text[24] - '0') > 9
                )
                {
                    return false;
                }

                var oh = ((text[20] - '0') * 10) + (text[21] - '0');
                var om = ((text[23] - '0') * 10) + (text[24] - '0');
                var total = (oh * 60) + om;
                if (om > 59 || total > MaxOffsetMinutes)
                {
                    return false;
                }

                offset = sign == '-' ? -total : total;
            }
        }

        value = new XsdDateTime(
            XsdDateTimeKind.DateTime,
            year,
            (int)mo,
            (int)d,
            (int)h,
            (int)mi,
            XsdDecimal.FromInline(false, s, 0),
            hasOffset,
            offset
        );
        return true;
    }

    // Fast path for the dateTime YYYY-MM-DDThh:mm:ss.f with a fraction of 1 to 16 digits and no offset, Z, or +hh:mm. As the fixed
    // path, it accepts only forms whose value does not depend on the version or on a cap; everything else (a longer fraction,
    // hour 24, year 0000, an invalid field, a longer year) is left to the general scanner, which also reports every error.
    // The two second digits and 16 fraction digits are 18 digits, which fit the inline mantissa of XsdDecimal.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool TryParseFixedFractionDateTime(ReadOnlySpan<char> text, out XsdDateTime value)
    {
        value = default;
        if (text.Length is < 21 or > 51 || text[19] != '.')
        {
            return false;
        }

        var t = text.Slice(0, 19);
        if (t[4] != '-' || t[7] != '-' || t[10] != 'T' || t[13] != ':' || t[16] != ':')
        {
            return false;
        }

        var y0 = (uint)(t[0] - '0');
        var y1 = (uint)(t[1] - '0');
        var y2 = (uint)(t[2] - '0');
        var y3 = (uint)(t[3] - '0');
        var mo = ((uint)(t[5] - '0') * 10) + (uint)(t[6] - '0');
        var d = ((uint)(t[8] - '0') * 10) + (uint)(t[9] - '0');
        var h = ((uint)(t[11] - '0') * 10) + (uint)(t[12] - '0');
        var mi = ((uint)(t[14] - '0') * 10) + (uint)(t[15] - '0');
        var s = ((uint)(t[17] - '0') * 10) + (uint)(t[18] - '0');

        // A non-digit wraps to a large unsigned value, so the range checks reject it too.
        if (
            (y0 | y1 | y2 | y3) > 9
            || (uint)(t[5] - '0') > 9
            || (uint)(t[6] - '0') > 9
            || (uint)(t[8] - '0') > 9
            || (uint)(t[9] - '0') > 9
            || (uint)(t[11] - '0') > 9
            || (uint)(t[12] - '0') > 9
            || (uint)(t[14] - '0') > 9
            || (uint)(t[15] - '0') > 9
            || (uint)(t[17] - '0') > 9
            || (uint)(t[18] - '0') > 9
        )
        {
            return false;
        }

        var year = (long)((y0 * 1000) + (y1 * 100) + (y2 * 10) + y3);
        if (year == 0 || mo is < 1 or > 12 || d < 1 || h > 23 || mi > 59 || s > 59 || d > DaysInMonth(year, (int)mo))
        {
            return false;
        }

        var magnitude = (ulong)s;
        var end = 20;
        var limit = Math.Min(text.Length, 36);
        while (end < limit)
        {
            var digit = (uint)(text[end] - '0');
            if (digit > 9)
            {
                break;
            }

            magnitude = (magnitude * 10) + digit;
            end++;
        }

        var scale = end - 20;
        var tailLength = text.Length - end;
        if (scale == 0 || tailLength > 6 || (tailLength != 0 && (uint)(text[end] - '0') <= 9 && end == 36))
        {
            return false;
        }

        var hasOffset = false;
        var offset = 0;
        if (tailLength != 0)
        {
            hasOffset = true;
            if (tailLength == 1)
            {
                if (text[end] != 'Z')
                {
                    return false;
                }
            }
            else if (tailLength == 6)
            {
                var sign = text[end];
                if (
                    (sign != '+' && sign != '-')
                    || text[end + 3] != ':'
                    || (uint)(text[end + 1] - '0') > 9
                    || (uint)(text[end + 2] - '0') > 9
                    || (uint)(text[end + 4] - '0') > 9
                    || (uint)(text[end + 5] - '0') > 9
                )
                {
                    return false;
                }

                var total = (((text[end + 1] - '0') * 10) + (text[end + 2] - '0')) * 60;
                var om = ((text[end + 4] - '0') * 10) + (text[end + 5] - '0');
                total += om;
                if (om > 59 || total > MaxOffsetMinutes)
                {
                    return false;
                }

                offset = sign == '-' ? -total : total;
            }
            else
            {
                return false;
            }
        }

        value = new XsdDateTime(
            XsdDateTimeKind.DateTime,
            year,
            (int)mo,
            (int)d,
            (int)h,
            (int)mi,
            XsdDecimal.FromInline(false, magnitude, scale),
            hasOffset,
            offset
        );
        return true;
    }

    /// <summary>Gets the canonical lexical form: the year with at least four digits, the shortest fraction, and <c>Z</c> for a zero offset.</summary>
    /// <returns>The canonical form.</returns>
    public override string ToString()
    {
        Span<char> buffer = stackalloc char[64];
        if (TryWrite(buffer, out var written))
        {
            return buffer.Slice(0, written).ToString();
        }

        // A long seconds fraction or year does not fit the stack buffer.
        return ToStringBuilder();
    }

    private bool TryWrite(Span<char> destination, out int written)
    {
        written = 0;
        var position = 0;
        var kind = Kind;
        if (kind >= XsdDateTimeKind.GMonth)
        {
            if (destination.Length < 7)
            {
                return false;
            }

            destination[position++] = '-';
            destination[position++] = '-';
            if (kind == XsdDateTimeKind.GDay)
            {
                destination[position++] = '-';
            }
            else
            {
                position = WriteTwo(destination, position, Month);
            }

            if (kind == XsdDateTimeKind.GMonthDay)
            {
                destination[position++] = '-';
            }

            if (kind != XsdDateTimeKind.GMonth)
            {
                position = WriteTwo(destination, position, Day);
            }
        }
        else if (kind != XsdDateTimeKind.Time)
        {
            // The sign, up to 20 year digits, and the four fixed fields need at most 38 characters.
            if (destination.Length < 40)
            {
                return false;
            }

            if (Year < 0)
            {
                destination[position++] = '-';
            }

            position = WriteYear(destination, position, Year);
            if (kind != XsdDateTimeKind.GYear)
            {
                destination[position++] = '-';
                position = WriteTwo(destination, position, Month);
            }

            if (kind is XsdDateTimeKind.DateTime or XsdDateTimeKind.Date)
            {
                destination[position++] = '-';
                position = WriteTwo(destination, position, Day);
            }

            if (kind == XsdDateTimeKind.DateTime)
            {
                destination[position++] = 'T';
            }
        }

        if (kind is XsdDateTimeKind.DateTime or XsdDateTimeKind.Time)
        {
            if (destination.Length - position < 7)
            {
                return false;
            }

            position = WriteTwo(destination, position, Hour);
            destination[position++] = ':';
            position = WriteTwo(destination, position, Minute);
            destination[position++] = ':';

            // The seconds are below 60: the whole part has one or two digits, and one digit gets a leading zero.
            if (!Second.TryFormat(destination.Slice(position + 1), out var secondChars))
            {
                return false;
            }

            var wholeDigits = secondChars >= 2 && destination[position + 2] is >= '0' and <= '9' ? 2 : 1;
            if (wholeDigits == 2)
            {
                destination.Slice(position + 1, secondChars).CopyTo(destination.Slice(position));
                position += secondChars;
            }
            else
            {
                destination[position] = '0';
                position += secondChars + 1;
            }
        }

        if (_hasOffset)
        {
            if (destination.Length - position < 6)
            {
                return false;
            }

            if (_offset == 0)
            {
                destination[position++] = 'Z';
            }
            else
            {
                var magnitude = Math.Abs(_offset);
                destination[position++] = _offset < 0 ? '-' : '+';
                position = WriteTwo(destination, position, magnitude / 60);
                destination[position++] = ':';
                position = WriteTwo(destination, position, magnitude % 60);
            }
        }

        written = position;
        return true;
    }

    private static int WriteTwo(Span<char> destination, int position, int value)
    {
        destination[position] = (char)('0' + (value / 10));
        destination[position + 1] = (char)('0' + (value % 10));
        return position + 2;
    }

    // The magnitude of the year with at least four digits.
    private static int WriteYear(Span<char> destination, int position, long year)
    {
        Span<char> digits = stackalloc char[20];
        var start = digits.Length;
        var rest = year < 0 ? unchecked((ulong)-(year + 1)) + 1UL : (ulong)year;
        do
        {
            digits[--start] = (char)('0' + (int)(rest % 10));
            rest /= 10;
        } while (rest != 0);

        for (var pad = 4 - (digits.Length - start); pad > 0; pad--)
        {
            destination[position++] = '0';
        }

        digits.Slice(start).CopyTo(destination.Slice(position));
        return position + (digits.Length - start);
    }

    private string ToStringBuilder()
    {
        var builder = new StringBuilder(32);
        AppendDate(builder);
        if (Kind is XsdDateTimeKind.DateTime or XsdDateTimeKind.Time)
        {
            _ = AppendTwo(builder, Hour).Append(':');
            _ = AppendTwo(builder, Minute).Append(':');
            var second = Second.ToString();
            var fraction = Second.FractionDigits;
            var wholeDigits = second.Length - (fraction > 0 ? fraction + 1 : 0);
            _ = builder.Append('0', wholeDigits == 1 ? 1 : 0).Append(second);
        }

        AppendOffset(builder);
        return builder.ToString();
    }

    private void AppendDate(StringBuilder builder)
    {
        if (Kind >= XsdDateTimeKind.GMonth)
        {
            _ = builder.Append(Kind == XsdDateTimeKind.GDay ? "---" : "--");
            if (Kind != XsdDateTimeKind.GDay)
            {
                _ = AppendTwo(builder, Month);
            }

            if (Kind == XsdDateTimeKind.GMonthDay)
            {
                _ = builder.Append('-');
            }

            if (Kind != XsdDateTimeKind.GMonth)
            {
                _ = AppendTwo(builder, Day);
            }
        }
        else if (Kind != XsdDateTimeKind.Time)
        {
            if (Year < 0)
            {
                _ = builder.Append('-');
            }

            var year = Math.Abs(Year).ToString(CultureInfo.InvariantCulture);
            _ = builder.Append('0', Math.Max(0, 4 - year.Length)).Append(year);
            if (Kind != XsdDateTimeKind.GYear)
            {
                _ = AppendTwo(builder.Append('-'), Month);
            }

            if (Kind is XsdDateTimeKind.DateTime or XsdDateTimeKind.Date)
            {
                _ = AppendTwo(builder.Append('-'), Day);
            }

            if (Kind == XsdDateTimeKind.DateTime)
            {
                _ = builder.Append('T');
            }
        }
    }

    private void AppendOffset(StringBuilder builder)
    {
        if (_hasOffset)
        {
            if (_offset == 0)
            {
                _ = builder.Append('Z');
            }
            else
            {
                var magnitude = Math.Abs(_offset);
                _ = builder.Append(_offset < 0 ? '-' : '+');
                _ = AppendTwo(builder, magnitude / 60).Append(':');
                _ = AppendTwo(builder, magnitude % 60);
            }
        }
    }

    /// <inheritdoc />
    public bool Equals(XsdDateTime other) =>
        Kind == other.Kind
        && Year == other.Year
        && Month == other.Month
        && Day == other.Day
        && Hour == other.Hour
        && Minute == other.Minute
        && Second.Equals(other.Second)
        && _hasOffset == other._hasOffset
        && _offset == other._offset;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is XsdDateTime other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = ((int)Kind * 397) ^ Year.GetHashCode();
        hash = unchecked((hash * 397) ^ ((Month * 31) + Day));
        hash = unchecked((hash * 397) ^ ((Hour * 60) + Minute));
        hash = unchecked((hash * 397) ^ Second.GetHashCode());
        return unchecked((hash * 397) ^ (_hasOffset ? _offset : int.MinValue));
    }

    /// <summary>Determines whether two values are identical.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns><see langword="true"/> when identical.</returns>
    public static bool operator ==(XsdDateTime left, XsdDateTime right) => left.Equals(right);

    /// <summary>Determines whether two values differ.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns><see langword="true"/> when different.</returns>
    public static bool operator !=(XsdDateTime left, XsdDateTime right) => !left.Equals(right);

    private static StringBuilder AppendTwo(StringBuilder builder, int value) =>
        builder.Append((char)('0' + (value / 10))).Append((char)('0' + (value % 10)));

    private static bool IsDigit(ReadOnlySpan<char> text, int pos) =>
        pos < text.Length && text[pos] is >= '0' and <= '9';

    private static bool TwoDigits(ReadOnlySpan<char> text, ref int pos, out int value)
    {
        if (IsDigit(text, pos) && IsDigit(text, pos + 1))
        {
            value = ((text[pos] - '0') * 10) + (text[pos + 1] - '0');
            pos += 2;
            return true;
        }

        value = 0;
        return false;
    }

    private static bool Expect(ReadOnlySpan<char> text, ref int pos, char c)
    {
        if (pos < text.Length && text[pos] == c)
        {
            pos++;
            return true;
        }

        return false;
    }

    internal static bool IsLeapYear(long year) => year % 4 == 0 && (year % 100 != 0 || year % 400 == 0);

    internal static int DaysInMonth(long year, int month) =>
        month switch
        {
            2 => IsLeapYear(year) ? 29 : 28,
            4 or 6 or 9 or 11 => 30,
            _ => 31,
        };

    private static DatatypeError ScanLeading(
        ReadOnlySpan<char> text,
        XsdDateTimeKind kind,
        XsdVersion version,
        ref int pos,
        out long year,
        out int month,
        out int day,
        out int errorOffset,
        out int capAt
    )
    {
        year = 0;
        month = 0;
        day = 0;
        errorOffset = 0;
        capAt = -1;
        if (kind >= XsdDateTimeKind.GYear)
        {
            return ScanPartial(text, kind, version, ref pos, out year, out month, out day, out errorOffset, out capAt);
        }

        if (kind == XsdDateTimeKind.Time)
        {
            return DatatypeError.None;
        }

        var error = ScanDate(text, version, ref pos, out year, out month, out day, out errorOffset, out capAt);
        if (error == DatatypeError.None && kind == XsdDateTimeKind.DateTime && !Expect(text, ref pos, 'T'))
        {
            errorOffset = pos;
            return DatatypeError.InvalidLexicalForm;
        }

        return error;
    }

    private static DatatypeError ScanPartial(
        ReadOnlySpan<char> text,
        XsdDateTimeKind kind,
        XsdVersion version,
        ref int pos,
        out long year,
        out int month,
        out int day,
        out int errorOffset,
        out int capAt
    )
    {
        year = 0;
        month = 0;
        day = 0;
        errorOffset = 0;
        capAt = -1;
        bool valid;
        if (kind is XsdDateTimeKind.GYear or XsdDateTimeKind.GYearMonth)
        {
            var error = ScanYear(text, version, ref pos, out year, out errorOffset, out capAt);
            if (error != DatatypeError.None)
            {
                return error;
            }

            valid =
                kind == XsdDateTimeKind.GYear
                || (Expect(text, ref pos, '-') && TwoDigits(text, ref pos, out month) && month is >= 1 and <= 12);
        }
        else if (kind == XsdDateTimeKind.GDay)
        {
            valid =
                Expect(text, ref pos, '-')
                && Expect(text, ref pos, '-')
                && Expect(text, ref pos, '-')
                && TwoDigits(text, ref pos, out day)
                && day is >= 1 and <= 31;
        }
        else
        {
            valid =
                Expect(text, ref pos, '-')
                && Expect(text, ref pos, '-')
                && TwoDigits(text, ref pos, out month)
                && month is >= 1 and <= 12;
            if (valid && kind == XsdDateTimeKind.GMonthDay)
            {
                // Year 2000 is a leap year, so --02-29 is accepted and --02-30 is not.
                valid =
                    Expect(text, ref pos, '-')
                    && TwoDigits(text, ref pos, out day)
                    && day >= 1
                    && day <= DaysInMonth(2000, month);
            }
        }

        if (valid)
        {
            return DatatypeError.None;
        }

        errorOffset = pos;
        return DatatypeError.InvalidLexicalForm;
    }

    private static DatatypeError ScanYear(
        ReadOnlySpan<char> text,
        XsdVersion version,
        ref int pos,
        out long year,
        out int errorOffset,
        out int capAt
    )
    {
        year = 0;
        errorOffset = 0;
        capAt = -1;
        var negative = Expect(text, ref pos, '-');
        var start = pos;
        while (IsDigit(text, pos))
        {
            if (pos - start == MaxYearDigits)
            {
                // The year is beyond the cap: keep scanning so the rest of the form is checked first, and keep the year
                // modulo 400, which is all the leap-day rule needs.
                capAt = pos;
                year %= 400;
            }

            year = capAt < 0 ? (year * 10) + (text[pos] - '0') : ((year * 10) + (text[pos] - '0')) % 400;
            pos++;
        }

        var digits = pos - start;
        if (digits < 4 || (digits > 4 && text[start] == '0') || (year == 0 && capAt < 0 && version == XsdVersion.V10))
        {
            errorOffset = start;
            return DatatypeError.InvalidLexicalForm;
        }

        if (negative)
        {
            year = -year;
        }

        return DatatypeError.None;
    }

    private static DatatypeError ScanDate(
        ReadOnlySpan<char> text,
        XsdVersion version,
        ref int pos,
        out long year,
        out int month,
        out int day,
        out int errorOffset,
        out int capAt
    )
    {
        month = 0;
        day = 0;
        var yearError = ScanYear(text, version, ref pos, out year, out errorOffset, out capAt);
        if (yearError != DatatypeError.None)
        {
            return yearError;
        }

        if (!Expect(text, ref pos, '-') || !TwoDigits(text, ref pos, out month) || month is < 1 or > 12)
        {
            errorOffset = pos;
            return DatatypeError.InvalidLexicalForm;
        }

        if (
            !Expect(text, ref pos, '-')
            || !TwoDigits(text, ref pos, out day)
            || day < 1
            || day > DaysInMonth(year, month)
        )
        {
            errorOffset = pos;
            return DatatypeError.InvalidLexicalForm;
        }

        return DatatypeError.None;
    }

    private static DatatypeError ScanTime(
        ReadOnlySpan<char> text,
        ref int pos,
        out int hour,
        out int minute,
        out XsdDecimal second,
        out int fractionCapAt,
        out int errorOffset
    )
    {
        second = XsdDecimal.Zero;
        minute = 0;
        fractionCapAt = -1;
        errorOffset = 0;
        if (
            !TwoDigits(text, ref pos, out hour)
            || !Expect(text, ref pos, ':')
            || !TwoDigits(text, ref pos, out minute)
            || !Expect(text, ref pos, ':')
        )
        {
            errorOffset = pos;
            return DatatypeError.InvalidLexicalForm;
        }

        var start = pos;
        if (!TwoDigits(text, ref pos, out var whole))
        {
            errorOffset = pos;
            return DatatypeError.InvalidLexicalForm;
        }

        // Only a fraction may extend the two whole-second digits; any further digit without a decimal point is left
        // for the caller to reject at its offset.
        if (Expect(text, ref pos, '.'))
        {
            if (!IsDigit(text, pos))
            {
                errorOffset = pos;
                return DatatypeError.InvalidLexicalForm;
            }

            while (IsDigit(text, pos))
            {
                pos++;
            }
        }

        ParseSeconds(text, start, pos, out second, out fractionCapAt, out var nonZero);
        if (minute > 59 || whole > 59 || hour > 24 || (hour == 24 && (minute != 0 || nonZero)))
        {
            errorOffset = start;
            return DatatypeError.InvalidLexicalForm;
        }

        return DatatypeError.None;
    }

    // The scanned form is two digits and an optional decimal point with digits, which XsdDecimal accepts unless the digit
    // cap is exceeded.
    private static void ParseSeconds(
        ReadOnlySpan<char> text,
        int start,
        int end,
        out XsdDecimal second,
        out int fractionCapAt,
        out bool nonZero
    )
    {
        second = XsdDecimal.Zero;
        fractionCapAt = -1;
        var seconds = text.Slice(start, end - start);

        // Up to 18 digits plus the point fit a ulong: the common form is built without the decimal parser.
        if (seconds.Length <= 19)
        {
            ulong magnitude = 0;
            foreach (var c in seconds)
            {
                if (c != '.')
                {
                    magnitude = (magnitude * 10) + (ulong)(c - '0');
                }
            }

            second = XsdDecimal.FromInline(false, magnitude, seconds.Length > 2 ? seconds.Length - 3 : 0);
            nonZero = magnitude != 0;
            return;
        }

        var parsed = XsdDecimal.Parse(seconds);
        if (parsed.Success)
        {
            second = parsed.Value;
            nonZero = second.Sign != 0;
            return;
        }

        // The fraction is beyond the cap: the rest of the form is checked first, and the 24:00:00 rule needs only to know
        // whether the seconds are zero.
        fractionCapAt = start + parsed.ErrorOffset;
        nonZero = HasNonZeroDigit(seconds);
    }

    private static bool HasNonZeroDigit(ReadOnlySpan<char> text)
    {
        foreach (var c in text)
        {
            if (c is >= '1' and <= '9')
            {
                return true;
            }
        }

        return false;
    }

    private static bool ScanOffset(ReadOnlySpan<char> text, ref int pos, out int offset)
    {
        offset = 0;
        if (Expect(text, ref pos, 'Z'))
        {
            return true;
        }

        var negative = text[pos] == '-';
        if (!negative && text[pos] != '+')
        {
            return false;
        }

        pos++;
        if (
            !TwoDigits(text, ref pos, out var hours)
            || !Expect(text, ref pos, ':')
            || !TwoDigits(text, ref pos, out var minutes)
        )
        {
            return false;
        }

        var total = (hours * 60) + minutes;
        if (minutes > 59 || total > MaxOffsetMinutes)
        {
            return false;
        }

        offset = negative ? -total : total;
        return true;
    }

    private static void NextDay(XsdDateTimeKind kind, XsdVersion version, ref long year, ref int month, ref int day)
    {
        // Only a dateTime has a date to roll over; 24:00:00 of a time is 00:00:00.
        if (kind != XsdDateTimeKind.DateTime || ++day <= DaysInMonth(year, month))
        {
            return;
        }

        day = 1;
        if (++month <= 12)
        {
            return;
        }

        month = 1;

        // Version 1.0 has no year 0: the year after -0001 is 0001.
        year = year == -1 && version == XsdVersion.V10 ? 1 : year + 1;
    }
}
