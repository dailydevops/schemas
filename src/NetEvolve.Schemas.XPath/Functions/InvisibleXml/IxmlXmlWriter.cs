namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System.Collections.Generic;
using System.Globalization;
using System.Text;

/// <summary>Writes an <see cref="IxmlGrammar"/> as the XML representation of Invisible XML 1.0, the result of the grammar parser.</summary>
internal static class IxmlXmlWriter
{
    /// <summary>Writes a grammar.</summary>
    /// <param name="grammar">The grammar.</param>
    /// <returns>The <c>ixml</c> element as text.</returns>
    /// <exception cref="IxmlOutputException">A string of the grammar holds a character that XML cannot hold.</exception>
    internal static string Write(IxmlGrammar grammar)
    {
        var xml = new StringBuilder("<ixml>");
        foreach (var rule in grammar.Rules)
        {
            _ = xml.Append("<rule");
            Attr(xml, "name", IxmlXmlText.CheckName(rule.Name));
            Mark(xml, "mark", rule.Mark);
            _ = xml.Append('>');
            foreach (var alt in rule.Alts)
            {
                WriteAlt(xml, alt);
            }

            _ = xml.Append("</rule>");
        }

        return xml.Append("</ixml>").ToString();
    }

    private static void WriteAlt(StringBuilder xml, List<IxmlTerm> alt)
    {
        if (alt.Count == 0)
        {
            _ = xml.Append("<alt/>");
            return;
        }

        _ = xml.Append("<alt>");
        foreach (var term in alt)
        {
            WriteTerm(xml, term);
        }

        _ = xml.Append("</alt>");
    }

    private static void WriteTerm(StringBuilder xml, IxmlTerm term)
    {
        switch (term)
        {
            case IxmlNonterminal nonterminal:
                _ = xml.Append("<nonterminal");
                Attr(xml, "name", nonterminal.Name);
                Mark(xml, "mark", nonterminal.Mark);
                _ = xml.Append("/>");
                break;
            case IxmlLiteral literal:
                _ = xml.Append("<literal");
                Mark(xml, "tmark", literal.Mark);
                Text(xml, literal.Text, literal.IsHex);
                _ = xml.Append("/>");
                break;
            case IxmlInsertion insertion:
                _ = xml.Append("<insertion");
                Text(xml, insertion.Text, insertion.IsHex);
                _ = xml.Append("/>");
                break;
            case IxmlCharSet set:
                var name = set.IsExclusion ? "exclusion" : "inclusion";
                _ = xml.Append('<').Append(name);
                Mark(xml, "tmark", set.Mark);
                _ = xml.Append('>');
                foreach (var member in set.Members)
                {
                    WriteMember(xml, member);
                }

                _ = xml.Append("</").Append(name).Append('>');
                break;
            case IxmlGroup group:
                _ = xml.Append("<alts>");
                foreach (var alt in group.Alts)
                {
                    WriteAlt(xml, alt);
                }

                _ = xml.Append("</alts>");
                break;
            case IxmlOption option:
                _ = xml.Append("<option>");
                WriteTerm(xml, option.Factor);
                _ = xml.Append("</option>");
                break;
            case IxmlRepeat repeat:
                var tag = repeat.AtLeastOne ? "repeat1" : "repeat0";
                _ = xml.Append('<').Append(tag).Append('>');
                WriteTerm(xml, repeat.Factor);
                if (repeat.Separator is { } separator)
                {
                    _ = xml.Append("<sep>");
                    WriteTerm(xml, separator);
                    _ = xml.Append("</sep>");
                }

                _ = xml.Append("</").Append(tag).Append('>');
                break;
        }
    }

    private static void WriteMember(StringBuilder xml, IxmlMember member)
    {
        _ = xml.Append("<member");
        switch (member.Kind)
        {
            case IxmlMemberKind.String:
                Attr(xml, "string", member.Text);
                break;
            case IxmlMemberKind.Hex:
                Attr(xml, "hex", member.From.ToString("x", CultureInfo.InvariantCulture));
                break;
            case IxmlMemberKind.Range:
                Attr(xml, "from", Character(member.From, member.FromIsHex));
                Attr(xml, "to", Character(member.To, member.ToIsHex));
                break;
            default:
                Attr(xml, "code", member.Text);
                break;
        }

        _ = xml.Append("/>");
    }

    // A character that is awkward in an attribute is spelled in hexadecimal; the reader accepts the form.
    private static string Character(int point, bool isHex) =>
        isHex || point is < 0x21 or 0x7F or > 0x10FFFF || !CodePoints.IsXmlChar(point) || point is '"' or '&' or '<'
            ? "#" + point.ToString("x", CultureInfo.InvariantCulture)
            : char.ConvertFromUtf32(point);

    private static void Text(StringBuilder xml, string text, bool isHex)
    {
        if (isHex)
        {
            Attr(xml, "hex", char.ConvertToUtf32(text, 0).ToString("x", CultureInfo.InvariantCulture));
        }
        else
        {
            Attr(xml, "string", text);
        }
    }

    private static void Mark(StringBuilder xml, string name, char mark)
    {
        if (mark != '\0')
        {
            Attr(xml, name, mark.ToString());
        }
    }

    private static void Attr(StringBuilder xml, string name, string value)
    {
        _ = xml.Append(' ').Append(name).Append("=\"");
        IxmlXmlText.Escape(xml, value, attribute: true);
        _ = xml.Append('"');
    }
}
