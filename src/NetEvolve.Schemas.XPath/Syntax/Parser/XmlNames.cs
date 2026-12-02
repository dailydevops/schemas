namespace NetEvolve.Schemas.XPath.Syntax.Parser;

using System;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>
/// The NCName rules of Namespaces in XML, on the character classes of the XML package that the XPath lexer uses, so that the answer is
/// the same on every target and does not follow the Unicode data of the runtime.
/// </summary>
internal static class XmlNames
{
    /// <summary>Tests whether a UTF-16 code unit may start an NCName.</summary>
    /// <param name="c">The code unit; a surrogate is not a name character.</param>
    /// <returns><see langword="true"/> for a name start character other than the colon.</returns>
    internal static bool IsNCNameStart(char c) => c != ':' && XmlCharClass.IsNameStartChar(c);

    /// <summary>Tests whether a UTF-16 code unit may occur in an NCName.</summary>
    /// <param name="c">The code unit; a surrogate is not a name character.</param>
    /// <returns><see langword="true"/> for a name character other than the colon.</returns>
    internal static bool IsNCNameChar(char c) => c != ':' && XmlCharClass.IsNameChar(c);

    /// <summary>Tests whether a text is an NCName.</summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when the text is not empty, has no colon, and is a Name.</returns>
    internal static bool IsNCName(ReadOnlySpan<char> text) =>
        !text.IsEmpty && text.IndexOf(':') < 0 && XmlCharClass.NameLength(text) == text.Length;
}
