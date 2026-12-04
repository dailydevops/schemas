namespace NetEvolve.Schemas.XPath.Casting.Core;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;

/// <summary>
/// The canonical lexical form of an <c>xs:decimal</c> (the one of <see cref="XsdDecimal.ToString"/>) written into a caller's buffer, so
/// that a decimal that is read once as text (the seconds of a date and time, the step of a promotion to <c>xs:float</c>) needs no string.
/// </summary>
internal static class DecimalText
{
    // The digits of an unsigned 64-bit magnitude.
    private const int MaxMagnitudeDigits = 20;

    /// <summary>Writes the canonical form of a decimal into a buffer; the string of <see cref="XsdDecimal.ToString"/> is the fallback.</summary>
    /// <param name="value">The decimal.</param>
    /// <param name="buffer">The buffer; a form that is longer, or a magnitude beyond 64 bits, is formatted as a string instead.</param>
    /// <returns>The canonical form, in <paramref name="buffer"/> or in a string.</returns>
    public static ReadOnlySpan<char> Format(XsdDecimal value, Span<char> buffer) =>
        TryFormat(value, buffer, out var written) ? buffer.Slice(0, written) : value.ToString().AsSpan();

    private static bool TryFormat(XsdDecimal value, Span<char> buffer, out int written)
    {
        written = 0;
        if (value.Sign == 0)
        {
            if (buffer.Length == 0)
            {
                return false;
            }

            buffer[0] = '0';
            written = 1;
            return true;
        }

        if (!value.TryGetInlineMagnitude(out var magnitude))
        {
            return false;
        }

        Span<char> digits = stackalloc char[MaxMagnitudeDigits];
        var start = MaxMagnitudeDigits;
        do
        {
            digits[--start] = (char)('0' + (int)(magnitude % 10));
            magnitude /= 10;
        } while (magnitude != 0);

        var count = MaxMagnitudeDigits - start;
        var scale = value.Scale;
        var sign = value.Sign < 0 ? 1 : 0;
        var length =
            (long)sign + (scale <= 0 ? (long)count - scale : Math.Max(count, scale) + (scale < count ? 1L : 2L));
        if (length > buffer.Length)
        {
            return false;
        }

        var position = 0;
        if (sign == 1)
        {
            buffer[position++] = '-';
        }

        var text = digits.Slice(start, count);
        if (scale <= 0)
        {
            text.CopyTo(buffer.Slice(position));
            buffer.Slice(position + count, -scale).Fill('0');
        }
        else if (scale < count)
        {
            text.Slice(0, count - scale).CopyTo(buffer.Slice(position));
            position += count - scale;
            buffer[position++] = '.';
            text.Slice(count - scale).CopyTo(buffer.Slice(position));
        }
        else
        {
            buffer[position++] = '0';
            buffer[position++] = '.';
            buffer.Slice(position, scale - count).Fill('0');
            text.CopyTo(buffer.Slice(position + scale - count));
        }

        written = (int)length;
        return true;
    }
}
