namespace NetEvolve.Schemas.XPath.Syntax.Lexer;

using System;
using System.Globalization;
using System.Numerics;
using System.Text;

/// <summary>
/// Turns the text of a numeric literal token into the lexeme of its syntax node: the underscores of XPath 4.0 are
/// removed, and a hexadecimal or binary integer becomes its decimal digits.
/// </summary>
internal static class NumericLiteralText
{
    /// <summary>Gets the lexeme of an integer literal token.</summary>
    /// <param name="text">The token text.</param>
    /// <returns>The lexeme, a string of decimal digits.</returns>
    public static string Integer(ReadOnlySpan<char> text)
    {
        if (text.Length > 2 && text[0] == '0' && text[1] is 'x' or 'b')
        {
            var hex = text[1] == 'x';
            return FromRadix(text.Slice(2), hex);
        }

        return Plain(text);
    }

    /// <summary>Gets the lexeme of a decimal or double literal token.</summary>
    /// <param name="text">The token text.</param>
    /// <returns>The lexeme without underscores.</returns>
    public static string Plain(ReadOnlySpan<char> text)
    {
        if (text.IndexOf('_') < 0)
        {
            return text.ToString();
        }

        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            _ = c == '_' ? builder : builder.Append(c);
        }

        return builder.ToString();
    }

    private static string FromRadix(ReadOnlySpan<char> digits, bool hex)
    {
        // "0" first keeps the value non-negative whatever the leading digit is.
        var builder = new StringBuilder("0", digits.Length + 1);
        if (hex)
        {
            foreach (var c in digits)
            {
                _ = c == '_' ? builder : builder.Append(c);
            }
        }
        else
        {
            // Binary digits become hexadecimal digits in groups of four, counted from the right.
            var bits = new StringBuilder(digits.Length);
            foreach (var c in digits)
            {
                _ = c == '_' ? bits : bits.Append(c);
            }

            var padding = (4 - (bits.Length % 4)) % 4;
            _ = bits.Insert(0, "0", padding);
            for (var i = 0; i < bits.Length; i += 4)
            {
                var nibble =
                    ((bits[i] - '0') << 3)
                    | ((bits[i + 1] - '0') << 2)
                    | ((bits[i + 2] - '0') << 1)
                    | (bits[i + 3] - '0');
                _ = builder.Append("0123456789ABCDEF"[nibble]);
            }
        }

        return BigInteger
            .Parse(builder.ToString(), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture)
            .ToString(CultureInfo.InvariantCulture);
    }
}
