namespace NetEvolve.Schemas.XPath.Evaluation.Construction;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Syntax.Parser;

/// <summary>
/// The string form <c>Q{uri}local</c> of a name that a computed element or attribute constructor receives (XQuery 3.0, section 3.9.3.1; XPath 4.0,
/// section 4.12.3): the braces hold the namespace URI, which is whitespace normalized like <c>xs:anyURI</c>, and a local name follows them. XPath 4.0 also
/// accepts a prefix before the local name (<c>Q{uri}prefix:local</c>), which the constructed name keeps. The text of the string is not read for references: a string literal
/// has expanded them already.
/// </summary>
internal static class BracedQualifiedName
{
    /// <summary>Reads a name in the form <c>Q{uri}local</c>.</summary>
    /// <param name="text">The text without leading and trailing white space.</param>
    /// <param name="allowPrefix">Whether a prefix may stand before the local name (XPath 4.0).</param>
    /// <param name="namespaceUri">The namespace URI, without a leading and trailing white space and with inner runs collapsed.</param>
    /// <param name="prefix">The prefix, or <see langword="null"/>.</param>
    /// <param name="localName">The local name.</param>
    /// <returns>
    /// <see langword="null"/> when the text does not start with <c>Q{</c> and so is no braced name; <see langword="true"/> when it is a well-formed braced name;
    /// <see langword="false"/> when it starts like one but is not, because a brace is missing or stands inside the braces, or the name after the braces is no NCName.
    /// </returns>
    public static bool? TryParse(
        string text,
        bool allowPrefix,
        out string namespaceUri,
        out string? prefix,
        out string localName
    )
    {
        ArgumentNullException.ThrowIfNull(text);

        namespaceUri = string.Empty;
        prefix = null;
        localName = string.Empty;
        if (text.Length < 2 || text[0] != 'Q' || text[1] != '{')
        {
            return null;
        }

        var span = text.AsSpan();
        var close = span.Slice(2).IndexOfAny('{', '}');
        if (close < 0 || span[2 + close] == '{')
        {
            return false;
        }

        var name = span.Slice(close + 3);
        var colon = name.IndexOf(':');
        if (colon >= 0)
        {
            var qualifier = name.Slice(0, colon);
            var rest = name.Slice(colon + 1);
            if (!allowPrefix || !XmlNames.IsNCName(qualifier) || !XmlNames.IsNCName(rest))
            {
                return false;
            }

            prefix = qualifier.ToString();
            name = rest;
        }
        else if (!XmlNames.IsNCName(name))
        {
            return false;
        }

        namespaceUri = ExpressionParser.NormalizeBracedUri(span.Slice(2, close));
        localName = name.ToString();
        return true;
    }
}
