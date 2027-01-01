namespace NetEvolve.Schemas.XPath.Functions.Json;

using System.Globalization;
using System.Text;

/// <summary>The XML representation of JSON (Functions and Operators 3.1, 17.1): the namespace and the escaping of text for the XML that <c>fn:json-to-xml</c> builds.</summary>
internal static class JsonXml
{
    /// <summary>The namespace of the elements of the XML representation of JSON.</summary>
    internal const string Namespace = "http://www.w3.org/2005/xpath-functions";

    /// <summary>
    /// Appends text as XML character data or as the value of an attribute; a character that XML cannot hold becomes U+FFFD. With
    /// <paramref name="restricted"/> a C0 control character is written as a character reference instead (XML 1.1, which permits it), and the
    /// next line separators of XML 1.1 (U+0085, U+2028) are written as references too, so that XML 1.1 does not normalize them.
    /// </summary>
    /// <param name="builder">The target.</param>
    /// <param name="text">The text.</param>
    /// <param name="attribute"><see langword="true"/> for an attribute value, which also escapes the quote and the white space characters.</param>
    /// <param name="restricted"><see langword="null"/> for XML 1.0; otherwise the flag that this call sets when it wrote a reference that only XML 1.1 accepts.</param>
    internal static void Escape(
        StringBuilder builder,
        string text,
        bool attribute,
        RestrictedCharacters? restricted = null
    )
    {
        foreach (var c in text)
        {
            _ = c switch
            {
                '&' => builder.Append("&amp;"),
                '<' => builder.Append("&lt;"),
                '>' => builder.Append("&gt;"),
                '\r' => builder.Append("&#13;"),
                '"' when attribute => builder.Append("&quot;"),
                '\t' when attribute => builder.Append("&#9;"),
                '\n' when attribute => builder.Append("&#10;"),
                '\u0085' or '\u2028' when restricted is not null => builder
                    .Append("&#x")
                    .Append(((int)c).ToString("X", CultureInfo.InvariantCulture))
                    .Append(';'),
                (< ' ' and not ('\t' or '\n' or '\r')) when restricted is not null => restricted.Write(builder, c),
                (< ' ' and not ('\t' or '\n' or '\r')) or '￾' or '￿' => builder.Append('�'),
                _ => builder.Append(c),
            };
        }
    }

    /// <summary>Records whether the XML text holds a reference to a C0 control character, which only XML 1.1 accepts.</summary>
    internal sealed class RestrictedCharacters
    {
        /// <summary>Gets a value indicating whether a reference was written.</summary>
        internal bool Written { get; private set; }

        /// <summary>Appends the reference to a control character.</summary>
        /// <param name="builder">The target.</param>
        /// <param name="c">The control character.</param>
        /// <returns>The target.</returns>
        internal StringBuilder Write(StringBuilder builder, char c)
        {
            Written = true;
            return builder.Append("&#x").Append(((int)c).ToString("X", CultureInfo.InvariantCulture)).Append(';');
        }
    }
}
