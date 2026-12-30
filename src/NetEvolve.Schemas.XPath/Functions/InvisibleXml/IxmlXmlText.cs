namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System;
using System.Text;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>Writes names and text into XML markup, and refuses what XML cannot hold instead of replacing it.</summary>
internal static class IxmlXmlText
{
    /// <summary>The namespace of the state attribute and the failure element.</summary>
    internal const string Namespace = "http://invisiblexml.org/NS";

    /// <summary>Appends text with the escapes of content or of a double-quoted attribute value; carriage return, tab, and line feed survive a reparse.</summary>
    /// <exception cref="IxmlOutputException">The text holds a character that XML 1.0 does not allow.</exception>
    internal static void Escape(StringBuilder xml, string text, bool attribute)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                _ = xml.Append(c).Append(text[i + 1]);
                i++;
                continue;
            }

            if (!CodePoints.IsXmlChar(c))
            {
                throw new IxmlOutputException(
                    "U+"
                        + ((int)c).ToString("X4", System.Globalization.CultureInfo.InvariantCulture)
                        + " is not a character of XML"
                );
            }

            _ = c switch
            {
                '&' => xml.Append("&amp;"),
                '<' => xml.Append("&lt;"),
                '>' => xml.Append("&gt;"),
                '\r' => xml.Append("&#13;"),
                '"' when attribute => xml.Append("&quot;"),
                '\t' when attribute => xml.Append("&#9;"),
                '\n' when attribute => xml.Append("&#10;"),
                _ => xml.Append(c),
            };
        }
    }

    /// <summary>Checks a name for use as an element or attribute name.</summary>
    /// <exception cref="IxmlOutputException">The name is not an NCName.</exception>
    internal static string CheckName(string name)
    {
        if (
            name.Length == 0
            || XmlNameClass.NameLength(NameEdition.Xml10FifthEdition, name.AsSpan()) != name.Length
            || Array.IndexOf(name.ToCharArray(), ':') >= 0
        )
        {
            throw new IxmlOutputException("'" + name + "' is not a name of XML");
        }

        return name;
    }
}
