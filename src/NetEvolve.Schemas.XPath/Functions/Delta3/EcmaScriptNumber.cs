namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.Floating;

/// <summary>The text of a finite double as ECMAScript writes it (<c>Number::toString</c>), which is the number format of RFC 8785.</summary>
internal static class EcmaScriptNumber
{
    /// <summary>Formats a finite double with the shortest digits that identify it.</summary>
    /// <param name="value">The value, which is neither NaN nor an infinity.</param>
    /// <returns>The text; negative zero is <c>0</c>.</returns>
    public static string Format(double value)
    {
        if (value == 0)
        {
            return "0";
        }

        // The canonical form of the schema datatype is [-]d.dddE[-]n with the shortest digits.
        var canonical = XsdFloatingPoint.ToCanonicalString(value).AsSpan();
        var negative = canonical[0] == '-';
        if (negative)
        {
            canonical = canonical.Slice(1);
        }

        var e = canonical.IndexOf('E');
        var exponent = int.Parse(
            canonical.Slice(e + 1).ToString(),
            NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture
        );
        var digits = new StringBuilder(canonical.Length);
        for (var i = 0; i < e; i++)
        {
            if (canonical[i] != '.')
            {
                _ = digits.Append(canonical[i]);
            }
        }

        while (digits.Length > 1 && digits[digits.Length - 1] == '0')
        {
            digits.Length--;
        }

        var k = digits.Length;
        var n = exponent + 1;
        var text = new StringBuilder(32);
        if (negative)
        {
            _ = text.Append('-');
        }

        if (k <= n && n <= 21)
        {
            _ = text.Append(digits).Append('0', n - k);
        }
        else if (0 < n && n <= 21)
        {
            _ = text.Append(digits.ToString(0, n)).Append('.').Append(digits.ToString(n, k - n));
        }
        else if (-6 < n && n <= 0)
        {
            _ = text.Append("0.").Append('0', -n).Append(digits);
        }
        else
        {
            var power = n - 1;
            _ = text.Append(digits[0]);
            if (k > 1)
            {
                _ = text.Append('.').Append(digits.ToString(1, k - 1));
            }

            _ = text.Append('e')
                .Append(power < 0 ? '-' : '+')
                .Append(Math.Abs(power).ToString(CultureInfo.InvariantCulture));
        }

        return text.ToString();
    }
}
