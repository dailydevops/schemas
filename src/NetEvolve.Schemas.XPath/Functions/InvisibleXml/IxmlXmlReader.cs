namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System;
using System.Globalization;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>Reads the XML representation of an Invisible XML grammar (the <c>ixml</c> element of Invisible XML 1.0) into <see cref="IxmlGrammar"/>.</summary>
internal static class IxmlXmlReader
{
    /// <summary>Reads a grammar.</summary>
    /// <param name="root">The <c>ixml</c> element.</param>
    /// <returns>The grammar.</returns>
    /// <exception cref="IxmlGrammarException">The element is not a grammar of the representation.</exception>
    /// <exception cref="Errors.XPathException">Elements are nested deeper than <see cref="IxmlTextReader.MaxNesting"/>.</exception>
    internal static IxmlGrammar Read(XmlNode root)
    {
        if (!IsElement(root, "ixml"))
        {
            throw new IxmlGrammarException("The root element of a grammar is ixml");
        }

        var grammar = new IxmlGrammar();
        for (var child = root.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (Skip(child))
            {
                continue;
            }

            if (!IsElement(child, "rule"))
            {
                throw new IxmlGrammarException("An ixml element holds rules");
            }

            grammar.Rules.Add(ReadRule(child));
        }

        return grammar;
    }

    private static IxmlRule ReadRule(XmlNode node)
    {
        var name = Attribute(node, "name");
        if (string.IsNullOrEmpty(name))
        {
            throw new IxmlGrammarException("A rule needs a name");
        }

        var rule = new IxmlRule(name!, Mark(Attribute(node, "mark"), allowAttribute: true));
        for (var child = node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (Skip(child))
            {
                continue;
            }

            if (!IsElement(child, "alt"))
            {
                throw new IxmlGrammarException("A rule holds alternatives");
            }

            rule.Alts.Add(ReadAlt(child, 0));
        }

        return rule;
    }

    private static System.Collections.Generic.List<IxmlTerm> ReadAlt(XmlNode node, int depth)
    {
        var terms = new System.Collections.Generic.List<IxmlTerm>();
        for (var child = node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (!Skip(child))
            {
                terms.Add(ReadTerm(child, depth + 1));
            }
        }

        return terms;
    }

    private static IxmlTerm ReadTerm(XmlNode node, int depth)
    {
        if (depth > IxmlTextReader.MaxNesting)
        {
            throw IxmlErrors.Limit(
                "grammar nesting depth of " + IxmlTextReader.MaxNesting.ToString(CultureInfo.InvariantCulture)
            );
        }

        if (node.Kind != XmlNodeKind.Element || !IsNoNamespace(node))
        {
            throw new IxmlGrammarException("An alternative holds terms");
        }

        switch (LocalName(node))
        {
            case "nonterminal":
                return new IxmlNonterminal(
                    Attribute(node, "name") ?? throw new IxmlGrammarException("A nonterminal needs a name"),
                    Mark(Attribute(node, "mark"), allowAttribute: true)
                );
            case "literal":
                var (text, isHex) = Text(node);
                return new IxmlLiteral(text, Mark(Attribute(node, "tmark"), allowAttribute: false), isHex);
            case "insertion":
                var (inserted, insertedHex) = Text(node);
                return new IxmlInsertion(inserted, insertedHex);
            case "inclusion":
            case "exclusion":
                return ReadSet(node);
            case "alts":
                var group = new IxmlGroup();
                for (var child = node.FirstChild; !child.IsEmpty; child = child.NextSibling)
                {
                    if (Skip(child))
                    {
                        continue;
                    }

                    group.Alts.Add(
                        IsElement(child, "alt")
                            ? ReadAlt(child, depth)
                            : throw new IxmlGrammarException("A group holds alternatives")
                    );
                }

                return group;
            case "option":
                return new IxmlOption(ReadFactor(node, depth, out _));
            case "repeat0":
            case "repeat1":
                var factor = ReadFactor(node, depth, out var separator);
                return new IxmlRepeat(factor, separator, LocalName(node) == "repeat1");
            default:
                throw new IxmlGrammarException("'" + LocalName(node) + "' is not a term of a grammar");
        }
    }

    private static IxmlTerm ReadFactor(XmlNode node, int depth, out IxmlTerm? separator)
    {
        separator = null;
        IxmlTerm? factor = null;
        for (var child = node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (Skip(child))
            {
                continue;
            }

            if (IsElement(child, "sep"))
            {
                for (var inner = child.FirstChild; !inner.IsEmpty; inner = inner.NextSibling)
                {
                    if (!Skip(inner))
                    {
                        separator = separator is null
                            ? ReadTerm(inner, depth + 1)
                            : throw new IxmlGrammarException("A separator holds one factor");
                    }
                }

                continue;
            }

            factor = factor is null
                ? ReadTerm(child, depth + 1)
                : throw new IxmlGrammarException("A repetition holds one factor");
        }

        return factor ?? throw new IxmlGrammarException("A repetition or an option needs a factor");
    }

    private static IxmlCharSet ReadSet(XmlNode node)
    {
        var set = new IxmlCharSet(
            LocalName(node) == "exclusion",
            Mark(Attribute(node, "tmark"), allowAttribute: false)
        );
        for (var child = node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (Skip(child))
            {
                continue;
            }

            if (!IsElement(child, "member"))
            {
                throw new IxmlGrammarException("A character set holds members");
            }

            var from = Attribute(child, "from");
            var to = Attribute(child, "to");
            var hex = Attribute(child, "hex");
            var @class = Attribute(child, "code") ?? Attribute(child, "class");
            if (from is not null && to is not null)
            {
                set.Members.Add(
                    new IxmlMember(
                        IxmlMemberKind.Range,
                        string.Empty,
                        Character(from),
                        Character(to),
                        IsHexSpelling(from),
                        IsHexSpelling(to)
                    )
                );
            }
            else if (hex is not null)
            {
                var value = HexValue(hex);
                set.Members.Add(new IxmlMember(IxmlMemberKind.Hex, char.ConvertFromUtf32(value), value, value));
            }
            else if (@class is not null)
            {
                set.Members.Add(new IxmlMember(IxmlMemberKind.Class, @class, 0, 0));
            }
            else if (Attribute(child, "string") is { } text)
            {
                set.Members.Add(new IxmlMember(IxmlMemberKind.String, text, 0, 0));
            }
            else
            {
                throw new IxmlGrammarException("A member needs a string, a hex, a range, or a class");
            }
        }

        return set;
    }

    private static (string Text, bool IsHex) Text(XmlNode node)
    {
        if (Attribute(node, "string") is { } text)
        {
            return (text, false);
        }

        return Attribute(node, "hex") is { } hex
            ? (char.ConvertFromUtf32(HexValue(hex)), true)
            : throw new IxmlGrammarException("A literal or an insertion needs a string or a hex");
    }

    private static bool IsHexSpelling(string text) => text.Length > 1 && text[0] == '#';

    private static int Character(string text)
    {
        if (text.Length > 1 && text[0] == '#')
        {
            return HexValue(text.Substring(1));
        }

        var points = CodePoints.Decode(text);
        return points.Length == 1 ? points[0] : throw new IxmlGrammarException("A range needs single characters");
    }

    private static int HexValue(string text)
    {
        if (
            text.Length == 0
            || !int.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value)
            || value is < 0 or > 0x10FFFF
            || CodePoints.IsSurrogateOrNonCharacter(value)
        )
        {
            throw new IxmlGrammarException("'" + text + "' is not a hexadecimal character");
        }

        return value;
    }

    private static char Mark(string? value, bool allowAttribute)
    {
        if (string.IsNullOrEmpty(value))
        {
            return '\0';
        }

        return value!.Length == 1 && (value[0] is '^' or '-' || (allowAttribute && value[0] == '@'))
            ? value[0]
            : throw new IxmlGrammarException("'" + value + "' is not a mark here");
    }

    // Comments and whitespace between elements carry no grammar.
    private static bool Skip(XmlNode node)
    {
        switch (node.Kind)
        {
            case XmlNodeKind.Comment:
            case XmlNodeKind.ProcessingInstruction:
                return true;
            case XmlNodeKind.Text:
                return node.StringValue.Trim().Length == 0
                    ? true
                    : throw new IxmlGrammarException("A grammar element holds no text");
            case XmlNodeKind.Element when IsElement(node, "comment"):
                return true;
            default:
                return false;
        }
    }

    private static bool IsNoNamespace(XmlNode node) => node.Tree!.Names.GetString(node.Name.NamespaceUri).Length == 0;

    private static string LocalName(XmlNode node) => node.Tree!.Names.GetString(node.Name.Local);

    private static bool IsElement(XmlNode node, string name) =>
        node.Kind == XmlNodeKind.Element
        && IsNoNamespace(node)
        && string.Equals(LocalName(node), name, StringComparison.Ordinal);

    private static string? Attribute(XmlNode node, string name)
    {
        for (var attribute = node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            if (IsNoNamespace(attribute) && string.Equals(LocalName(attribute), name, StringComparison.Ordinal))
            {
                return attribute.StringValue;
            }
        }

        return null;
    }
}
