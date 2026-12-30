namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

/// <summary>
/// Reads the textual notation of an Invisible XML 1.0 grammar into <see cref="IxmlGrammar"/>. The reader works on code points and
/// checks syntax only; <see cref="IxmlValidator"/> applies the static rules. Nesting of groups is bounded by <see cref="MaxNesting"/>.
/// </summary>
internal sealed class IxmlTextReader
{
    /// <summary>The deepest nesting of parenthesized groups that a grammar may have.</summary>
    internal const int MaxNesting = 100;

    private readonly int[] _text;
    private int _position;
    private int _depth;

    private IxmlTextReader(int[] text) => _text = text;

    /// <summary>Reads a grammar.</summary>
    /// <param name="text">The grammar text.</param>
    /// <returns>The grammar.</returns>
    /// <exception cref="IxmlGrammarException">The text is not a grammar of the notation.</exception>
    /// <exception cref="Errors.XPathException">Groups are nested deeper than <see cref="MaxNesting"/>.</exception>
    internal static IxmlGrammar Read(string text) =>
        new IxmlTextReader(CodePoints.Decode(CodePoints.NormalizeLineEnds(text))).ReadGrammar();

    private bool AtEnd => _position >= _text.Length;

    private int Peek => AtEnd ? -1 : _text[_position];

    private int PeekAt(int offset) => _position + offset < _text.Length ? _text[_position + offset] : -1;

    private IxmlGrammarException Error(string message) =>
        new(message + " at offset " + _position.ToString(CultureInfo.InvariantCulture), _position);

    private IxmlGrammar ReadGrammar()
    {
        var grammar = new IxmlGrammar();
        SkipSpace();
        ReadProlog();
        var separated = true;
        while (!AtEnd)
        {
            if (!separated)
            {
                throw Error("Rules are separated by spacing or a comment");
            }

            grammar.Rules.Add(ReadRule(out separated));
        }

        return grammar;
    }

    // prolog: "ixml", RS, "version", RS, string, s, ".". A rule may be named ixml, so the prolog is told by the keyword that follows.
    private void ReadProlog()
    {
        var start = _position;
        if (ReadName() == "ixml" && Peek is ' ' or '\t' or '\n' or '{')
        {
            SkipSpace();
            if (ReadName() == "version" && Peek is ' ' or '\t' or '\n' or '{' or '\'' or '"')
            {
                SkipSpace();
                if (Peek is '\'' or '"')
                {
                    _ = ReadString();
                    SkipSpace();
                    if (Peek == '.')
                    {
                        _position++;
                        SkipSpace();
                        return;
                    }

                    throw Error("Expected '.' at the end of the prolog");
                }
            }
        }

        _position = start;
    }

    private IxmlRule ReadRule(out bool separated)
    {
        var mark = ReadMark();
        var name = ReadName() ?? throw Error("A rule must start with a name");
        SkipSpace();
        if (Peek is not ('=' or ':'))
        {
            throw Error("Expected '=' or ':' after the name of a rule");
        }

        _position++;
        SkipSpace();
        var rule = new IxmlRule(name, mark);
        ReadAlts(rule.Alts);
        if (Peek != '.')
        {
            throw Error("Expected '.' at the end of a rule");
        }

        _position++;
        var end = _position;
        SkipSpace();
        separated = _position > end;
        return rule;
    }

    private char ReadMark()
    {
        if (Peek is '^' or '-' or '@')
        {
            var mark = (char)Peek;
            _position++;
            SkipSpace();
            return mark;
        }

        return '\0';
    }

    private void ReadAlts(List<List<IxmlTerm>> alts)
    {
        while (true)
        {
            alts.Add(ReadAlt());
            if (Peek is ';' or '|')
            {
                _position++;
                SkipSpace();
                continue;
            }

            return;
        }
    }

    private List<IxmlTerm> ReadAlt()
    {
        var terms = new List<IxmlTerm>();
        if (Peek is '.' or ';' or '|' or ')' or -1)
        {
            return terms;
        }

        while (true)
        {
            terms.Add(ReadTerm());
            if (Peek == ',')
            {
                _position++;
                SkipSpace();
                continue;
            }

            return terms;
        }
    }

    private IxmlTerm ReadTerm()
    {
        var factor = ReadFactor();
        switch (Peek)
        {
            case '?':
                _position++;
                SkipSpace();
                return new IxmlOption(factor);
            case '*':
                _position++;
                return ReadRepeat(factor, atLeastOne: false, '*');
            case '+':
                _position++;
                return ReadRepeat(factor, atLeastOne: true, '+');
            default:
                return factor;
        }
    }

    private IxmlRepeat ReadRepeat(IxmlTerm factor, bool atLeastOne, char symbol)
    {
        if (Peek == symbol)
        {
            _position++;
            SkipSpace();
            return new IxmlRepeat(factor, ReadFactor(), atLeastOne);
        }

        SkipSpace();
        return new IxmlRepeat(factor, null, atLeastOne);
    }

    private IxmlTerm ReadFactor()
    {
        var c = Peek;
        if (c == '(')
        {
            return ReadGroup();
        }

        if (c == '+')
        {
            _position++;
            SkipSpace();
            return ReadInsertion();
        }

        var mark = ReadMark();
        c = Peek;
        if (mark == '@' || IsNameStart(c))
        {
            var name = ReadName() ?? throw Error("An attribute mark needs a nonterminal");
            SkipSpace();
            return new IxmlNonterminal(name, mark);
        }

        if (c is '\'' or '"')
        {
            var text = ReadString();
            SkipSpace();
            return new IxmlLiteral(text, mark, isHex: false);
        }

        if (c == '#')
        {
            var value = ReadHex();
            SkipSpace();
            return new IxmlLiteral(char.ConvertFromUtf32(value), mark, isHex: true);
        }

        if (c is '[' or '~')
        {
            return ReadSet(mark);
        }

        throw Error("Expected a term");
    }

    private IxmlGroup ReadGroup()
    {
        if (++_depth > MaxNesting)
        {
            throw IxmlErrors.Limit("grammar nesting depth of " + MaxNesting.ToString(CultureInfo.InvariantCulture));
        }

        _position++;
        SkipSpace();
        var group = new IxmlGroup();
        ReadAlts(group.Alts);
        if (Peek != ')')
        {
            throw Error("Expected ')'");
        }

        _position++;
        SkipSpace();
        _depth--;
        return group;
    }

    private IxmlInsertion ReadInsertion()
    {
        if (Peek is '\'' or '"')
        {
            var text = ReadString();
            SkipSpace();
            return new IxmlInsertion(text, isHex: false);
        }

        if (Peek == '#')
        {
            var value = ReadHex();
            SkipSpace();
            return new IxmlInsertion(char.ConvertFromUtf32(value), isHex: true);
        }

        throw Error("An insertion needs a string or a hexadecimal character");
    }

    private IxmlCharSet ReadSet(char mark)
    {
        var exclusion = false;
        if (Peek == '~')
        {
            exclusion = true;
            _position++;
            SkipSpace();
        }

        if (Peek != '[')
        {
            throw Error("Expected '['");
        }

        _position++;
        SkipSpace();
        var set = new IxmlCharSet(exclusion, mark);
        while (Peek != ']')
        {
            set.Members.Add(ReadMember());
            SkipSpace();
            if (Peek is ';' or '|')
            {
                _position++;
                SkipSpace();
                if (Peek == ']')
                {
                    throw Error("A character set does not end with a separator");
                }
            }
            else if (Peek != ']')
            {
                throw Error("Expected ';', '|', or ']' in a character set");
            }
        }

        _position++;
        SkipSpace();
        return set;
    }

    private IxmlMember ReadMember()
    {
        var c = Peek;
        if (c is '\'' or '"')
        {
            var text = ReadString();
            SkipSpace();
            if (Peek == '-')
            {
                return ReadRange(SingleCharacter(text), fromIsHex: false);
            }

            return new IxmlMember(IxmlMemberKind.String, text, 0, 0);
        }

        if (c == '#')
        {
            var value = ReadHex();
            SkipSpace();
            return Peek == '-'
                ? ReadRange(value, fromIsHex: true)
                : new IxmlMember(IxmlMemberKind.Hex, char.ConvertFromUtf32(value), value, value);
        }

        if (c is >= 'A' and <= 'Z')
        {
            var code = new StringBuilder();
            _ = code.Append((char)c);
            _position++;
            if (Peek is >= 'a' and <= 'z')
            {
                _ = code.Append((char)Peek);
                _position++;
            }

            return new IxmlMember(IxmlMemberKind.Class, code.ToString(), 0, 0);
        }

        throw Error("Expected a character, a string, a range, or a class in a character set");
    }

    private IxmlMember ReadRange(int from, bool fromIsHex)
    {
        _position++;
        SkipSpace();
        int to;
        var toIsHex = false;
        if (Peek is '\'' or '"')
        {
            to = SingleCharacter(ReadString());
        }
        else if (Peek == '#')
        {
            to = ReadHex();
            toIsHex = true;
        }
        else
        {
            throw Error("Expected the end of a range");
        }

        SkipSpace();
        return new IxmlMember(IxmlMemberKind.Range, string.Empty, from, to, fromIsHex, toIsHex);
    }

    private int SingleCharacter(string text)
    {
        var points = CodePoints.Decode(text);
        return points.Length == 1 ? points[0] : throw Error("A range needs single characters");
    }

    private string ReadString()
    {
        var quote = _text[_position++];
        var text = new StringBuilder();
        while (true)
        {
            if (AtEnd)
            {
                throw Error("A string is not closed");
            }

            var c = _text[_position++];
            if (c == quote)
            {
                if (Peek == quote)
                {
                    _position++;
                    _ = text.Append((char)quote);
                    continue;
                }

                return text.ToString();
            }

            if (c is '\n' or '\r')
            {
                throw Error("A string holds no line break");
            }

            CodePoints.Append(text, c);
        }
    }

    private int ReadHex()
    {
        _position++;
        long value = 0;
        var digits = 0;
        while (Peek is >= 0 and var c && Uri.IsHexDigit((char)c))
        {
            value = (value * 16) + HexValue((char)c);
            _position++;
            digits++;
            if (value > 0x10FFFF)
            {
                throw Error("A hexadecimal character is beyond U+10FFFF");
            }
        }

        if (digits == 0 || CodePoints.IsSurrogateOrNonCharacter((int)value))
        {
            throw Error("A hexadecimal character is not a character");
        }

        return (int)value;
    }

    private static int HexValue(char c) => c <= '9' ? c - '0' : (c | 0x20) - 'a' + 10;

    private string? ReadName()
    {
        if (!IsNameStart(Peek))
        {
            return null;
        }

        var name = new StringBuilder();
        // The notation is context free: a '.' that is followed by no name character is the end of the rule, not part of the name.
        while (IsNameFollower(Peek) || (Peek == '.' && IsNameFollower(PeekAt(1))))
        {
            CodePoints.Append(name, _text[_position++]);
        }

        return name.ToString();
    }

    private static bool IsNameStart(int c)
    {
        if (c < 0)
        {
            return false;
        }

        if (c == '_')
        {
            return true;
        }

        var category = CodePoints.Category(c);
        return IsLetter(category) || category == UnicodeCategory.LetterNumber;
    }

    private static bool IsNameFollower(int c)
    {
        if (c < 0)
        {
            return false;
        }

        if (IsNameStart(c) || c is '-' or 0xB7 or 0x203F or 0x2040)
        {
            return true;
        }

        var category = CodePoints.Category(c);
        return category is UnicodeCategory.DecimalDigitNumber or UnicodeCategory.NonSpacingMark;
    }

    private static bool IsLetter(UnicodeCategory category) =>
        category
            is UnicodeCategory.UppercaseLetter
                or UnicodeCategory.LowercaseLetter
                or UnicodeCategory.TitlecaseLetter
                or UnicodeCategory.ModifierLetter
                or UnicodeCategory.OtherLetter;

    private void SkipSpace()
    {
        while (!AtEnd)
        {
            var c = _text[_position];
            if (c is ' ' or '\t' or '\n' or '\r' || CodePoints.Category(c) == UnicodeCategory.SpaceSeparator)
            {
                _position++;
            }
            else if (c == '{')
            {
                SkipComment();
            }
            else
            {
                return;
            }
        }
    }

    private void SkipComment()
    {
        var nesting = 0;
        while (!AtEnd)
        {
            var c = _text[_position++];
            if (c == '{')
            {
                nesting++;
            }
            else if (c == '}' && --nesting == 0)
            {
                return;
            }
        }

        throw Error("A comment is not closed");
    }
}
