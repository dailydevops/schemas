namespace NetEvolve.Schemas.XPath.Functions.Json;

using System.Text;

/// <summary>The XML representation of JSON (Functions and Operators 3.1, 17.1): the namespace and the escaping of text for the XML that <c>fn:json-to-xml</c> builds.</summary>
internal static class JsonXml
{
    /// <summary>The namespace of the elements of the XML representation of JSON.</summary>
    internal const string Namespace = "http://www.w3.org/2005/xpath-functions";

    /// <summary>Appends text as XML character data or as the value of an attribute; a character that XML cannot hold becomes U+FFFD.</summary>
    /// <param name="builder">The target.</param>
    /// <param name="text">The text.</param>
    /// <param name="attribute"><see langword="true"/> for an attribute value, which also escapes the quote and the white space characters.</param>
    internal static void Escape(StringBuilder builder, string text, bool attribute)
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
                (< ' ' and not ('\t' or '\n' or '\r')) or '￾' or '￿' => builder.Append('�'),
                _ => builder.Append(c),
            };
        }
    }
}
