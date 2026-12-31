namespace NetEvolve.Schemas.XPath.Syntax.Lexer;

using System;
using NetEvolve.Schemas.Xml.Text.CharClasses;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// Turns an XPath 2.0 or 3.0 expression into tokens without allocating; tokens are ranges into the input.
/// </summary>
/// <remarks>
/// <para>
/// Terminals follow XPath 2.0 (Second Edition) A.2.1 and the delimiting rules of A.2.2. Comments nest and count as
/// whitespace. A reserved word is an operator or keyword only where the grammar allows it: after an operand
/// (name, literal, <c>)</c>, <c>]</c>, <c>.</c>, <c>..</c>, wildcard) it is an operator, elsewhere a name. The words
/// <see langword="if"/>, <see langword="for"/>, <c>some</c>, and <c>every</c> are keywords only when <c>(</c>
/// respectively <c>$</c> follows, and <c>of</c> and <see langword="as"/> only after <c>instance</c>, <c>treat</c>,
/// <c>cast</c>, and <c>castable</c>. After a <c>/</c> the next token is a step start, so <c>/ * 5</c> reads as
/// <c>/*</c> followed by <c>5</c>, as the leading-lone-slash constraint requires.
/// </para>
/// <para>
/// Limitation: the lexer stops at the first error and reports the end of the input afterwards. After
/// <c>instance of</c>, <c>treat as</c>, <c>cast as</c>, and <c>castable as</c> the characters <c>*</c>, <c>+</c>, and
/// <c>?</c> are occurrence indicators until a keyword or a comma outside the type ends the sequence type, as the
/// occurrence-indicators constraint requires. The terminals of XPath 3.0 (<see langword="let"/>, <c>:=</c>, <c>!</c>, <c>||</c>,
/// <c>#</c>, braces, <c>function</c>, <c>Q{uri}local</c>, and <c>Q{uri}*</c>) are recognized only when the version is XPath 3.0 or
/// later, so XPath 2.0 input is tokenized as before. The terminals of XPath 3.1 (<c>=&gt;</c>, <c>:</c>, <c>map</c> and <c>array</c> before a brace, and the
/// key specifier after a lookup <c>?</c>) are recognized only when the version is XPath 3.1. The numeric literals of
/// XPath 4.0 (<c>0xFF</c>, <c>0b101</c>, and underscores between digits) are recognized only when the version is
/// XPath 4.0.
/// </para>
/// </remarks>
internal ref struct XPathLexer
{
    private readonly ReadOnlySpan<char> _text;
    private readonly bool _v30;
    private readonly bool _v31;
    private readonly bool _v40;
    private int _position;
    private int _depth;
    private int _typeDepth;
    private bool _afterOperand;
    private bool _expectOfOrAs;
    private bool _inType;
    private bool _failed;
    private bool _lookupKey;
    private bool _variableName;

    /// <summary>Initializes a new instance of the <see cref="XPathLexer"/> struct.</summary>
    /// <param name="text">The expression; it must outlive the lexer.</param>
    /// <param name="version">The language version; the terminals of XPath 3.0 are recognized from <see cref="XPathVersion.V30"/> on.</param>
    /// <param name="startOffset">The offset in <paramref name="text"/> where lexing starts, for a host that switches the lexer mode.</param>
    /// <param name="afterOperand">Whether the text before <paramref name="startOffset"/> ended an operand, so that a reserved word is an operator.</param>
    public XPathLexer(
        ReadOnlySpan<char> text,
        XPathVersion version = XPathVersion.V20,
        int startOffset = 0,
        bool afterOperand = false
    )
    {
        _text = text;
        _v30 = version >= XPathVersion.V30;
        _v31 = version >= XPathVersion.V31;
        _v40 = version >= XPathVersion.V40;
        _position = startOffset;
        _depth = 0;
        _typeDepth = 0;
        _afterOperand = afterOperand;
        _expectOfOrAs = false;
        _inType = false;
        _failed = false;
        _lookupKey = false;
        _variableName = false;
    }

    /// <summary>Makes a following <c>of</c> or <see langword="as"/> a keyword that opens a sequence type, as after <c>cast</c>.</summary>
    public void ExpectTypeKeyword() => _expectOfOrAs = true;

    /// <summary>Reads the next token; at the end of the input and after an error it returns <see cref="XPathTokenKind.EndOfInput"/>.</summary>
    /// <returns>The token.</returns>
    public XPathToken Next()
    {
        if (_failed)
        {
            return Token(XPathTokenKind.EndOfInput, _text.Length, 0);
        }

        var start = SkipTrivia(_position, out var unterminated);
        if (unterminated)
        {
            return Fail(XPathLexicalError.UnterminatedComment, start, _text.Length);
        }

        _position = start;
        if (start >= _text.Length)
        {
            return Token(XPathTokenKind.EndOfInput, start, 0);
        }

        var c = _text[start];
        if (_lookupKey)
        {
            // The key specifier of a lookup: a name is never an operator keyword here, so "?div" is a lookup of "div".
            _lookupKey = false;
            if (c == '*')
            {
                return Emit(XPathTokenKind.Wildcard, start, 1, true);
            }

            var keyLength = IsDigit(c) ? 0 : NcNameLength(start);
            if (keyLength > 0)
            {
                return Emit(XPathTokenKind.Name, start, keyLength, true);
            }
        }

        if (IsDigit(c) || (c == '.' && IsDigit(Peek(start + 1))))
        {
            return Number(start);
        }

        if (c is '"' or '\'')
        {
            return StringLiteral(start, c);
        }

        var nameLength = NcNameLength(start);
        return nameLength > 0 ? Word(start, nameLength) : Symbol(start, c);
    }

    // Skips whitespace and nested comments. When a comment is not closed, returns the position of its outermost
    // opening delimiter and sets unterminated.
    private readonly int SkipTrivia(int position, out bool unterminated)
    {
        unterminated = false;
        while (position < _text.Length)
        {
            var c = _text[position];
            if (c is ' ' or '\t' or '\r' or '\n')
            {
                position++;
            }
            else if (c == '(' && Peek(position + 1) == ':')
            {
                var opening = position;
                var depth = 0;
                do
                {
                    if (position >= _text.Length)
                    {
                        unterminated = true;
                        return opening;
                    }

                    if (_text[position] == '(' && Peek(position + 1) == ':')
                    {
                        depth++;
                        position += 2;
                    }
                    else if (_text[position] == ':' && Peek(position + 1) == ')')
                    {
                        depth--;
                        position += 2;
                    }
                    else
                    {
                        position++;
                    }
                } while (depth > 0);
            }
            else
            {
                break;
            }
        }

        return position;
    }

    private XPathToken Number(int start)
    {
        if (_v40 && _text[start] == '0' && Peek(start + 1) is 'x' or 'b')
        {
            return RadixInteger(start);
        }

        var i = start;
        var kind = XPathTokenKind.IntegerLiteral;
        i = SkipDigits(i);

        if (Peek(i) == '.')
        {
            kind = XPathTokenKind.DecimalLiteral;
            i = SkipDigits(i + 1);
        }

        if (Peek(i) is 'e' or 'E')
        {
            var j = i + 1;
            if (Peek(j) is '+' or '-')
            {
                j++;
            }

            if (IsDigit(Peek(j)))
            {
                kind = XPathTokenKind.DoubleLiteral;
                i = SkipDigits(j);
            }
        }

        // A.2.2: a numeric literal must be delimited from a following name.
        return NcNameLength(i) > 0
            ? Fail(XPathLexicalError.InvalidNumber, start, i)
            : Emit(kind, start, i - start, true);
    }

    // XPath 4.0 HexIntegerLiteral ("0x" and HexDigits) and BinaryIntegerLiteral ("0b" and BinaryDigits): the digits
    // may hold underscores between digits, and the prefix is lowercase only.
    private XPathToken RadixInteger(int start)
    {
        var hex = _text[start + 1] == 'x';
        var i = start + 2;
        var digits = 0;
        while (true)
        {
            var c = Peek(i);
            if (hex ? IsHexDigit(c) : c is '0' or '1')
            {
                digits++;
                i++;
            }
            else if (c == '_' && digits > 0 && IsRadixDigit(Peek(SkipUnderscores(i)), hex))
            {
                i = SkipUnderscores(i);
            }
            else
            {
                break;
            }
        }

        // A.2.2: no digits ("0x"), a trailing underscore, or a following name or digit ("0b2") is not a literal.
        return digits == 0 || NcNameLength(i) > 0 || IsDigit(Peek(i))
            ? Fail(XPathLexicalError.InvalidNumber, start, Math.Max(i, start + 2))
            : Emit(XPathTokenKind.IntegerLiteral, start, i - start, true);
    }

    private XPathToken StringLiteral(int start, char quote)
    {
        var i = start + 1;
        while (i < _text.Length)
        {
            if (_text[i] == quote)
            {
                if (Peek(i + 1) != quote)
                {
                    return Emit(XPathTokenKind.StringLiteral, start, i + 1 - start, true);
                }

                i++;
            }

            i++;
        }

        return Fail(XPathLexicalError.UnterminatedString, start, _text.Length);
    }

    private XPathToken Word(int start, int length)
    {
        // The word behind a "$" is a variable name, never a keyword, so "$function(1)" is a dynamic call. The flag is
        // cleared for every word, so a prefixed or braced name does not leave it for the next one.
        var variableName = _variableName;
        _variableName = false;
        var end = start + length;
        if (Peek(end) == ':')
        {
            if (Peek(end + 1) == '*')
            {
                return Emit(XPathTokenKind.PrefixWildcard, start, length + 2, true);
            }

            var local = NcNameLength(end + 1);
            if (local > 0)
            {
                return Emit(XPathTokenKind.QName, start, length + 1 + local, true);
            }
        }

        if (_v30 && length == 1 && _text[start] == 'Q' && Peek(end) == '{')
        {
            return BracedName(start);
        }

        if (variableName)
        {
            return Emit(XPathTokenKind.Name, start, length, true);
        }

        var word = _text.Slice(start, length);
        if (_expectOfOrAs)
        {
            _expectOfOrAs = false;
            var typeKeyword = word switch
            {
                "of" => XPathTokenKind.Of,
                "as" => XPathTokenKind.As,
                _ => XPathTokenKind.Name,
            };
            if (typeKeyword != XPathTokenKind.Name)
            {
                _inType = true;
                _typeDepth = _depth;
                return Emit(typeKeyword, start, length, false);
            }
        }

        var kind = _afterOperand ? OperatorKeyword(word) : OperandKeyword(word, end);
        if (
            kind == XPathTokenKind.Name
            && _afterOperand
            && _v40
            && (word.SequenceEqual("for") || word.SequenceEqual("let"))
        )
        {
            // XPath 4.0 [ForLetReturn]: a for or let clause may follow the clause before it without "return".
            kind = OperandKeyword(word, end);
        }

        if (kind == XPathTokenKind.Name)
        {
            return Emit(kind, start, length, true);
        }

        if (kind == XPathTokenKind.As)
        {
            // The "as" of a parameter or return type of an inline function: a sequence type follows.
            _inType = true;
            _typeDepth = _depth;
            return Emit(kind, start, length, false);
        }

        if (kind == XPathTokenKind.Function)
        {
            // Inside a sequence type, "function" starts a function test and keeps the occurrence handling.
            return Emit(kind, start, length, false);
        }

        if (kind == XPathTokenKind.ButWith)
        {
            // XPath 4.0 [ButWithExpr]: "but" is an operator only when "with" follows; both words form one token.
            var next = SkipTrivia(end, out var unterminated);
            if (
                unterminated
                || NcNameLength(next) != 4
                || Peek(next + 4) == ':'
                || !_text.Slice(next, 4).SequenceEqual("with")
            )
            {
                return Emit(XPathTokenKind.Name, start, length, true);
            }

            _inType = false;
            return Emit(kind, start, next + 4 - start, false);
        }

        _inType = false;
        _expectOfOrAs =
            kind
                is XPathTokenKind.Instance
                    or XPathTokenKind.Treat
                    or XPathTokenKind.Coerce
                    or XPathTokenKind.Cast
                    or XPathTokenKind.Castable;
        return Emit(kind, start, length, false);
    }

    // Q{uri}local or Q{uri}*: the braces hold no braces, and an NCName or a star follows without whitespace.
    private XPathToken BracedName(int start)
    {
        var close = _text.Slice(start + 2).IndexOfAny('{', '}');
        if (close < 0)
        {
            return Fail(XPathLexicalError.InvalidBracedName, start, _text.Length);
        }

        var closeAt = start + 2 + close;
        if (_text[closeAt] == '{')
        {
            return Fail(XPathLexicalError.InvalidBracedName, start, closeAt + 1);
        }

        var localStart = closeAt + 1;
        if (Peek(localStart) == '*')
        {
            return Emit(XPathTokenKind.BracedWildcard, start, localStart + 1 - start, true);
        }

        var local = NcNameLength(localStart);
        if (local > 0 && _v40 && Peek(localStart + local) == ':')
        {
            // XPath 4.0: Q{uri}prefix:local; the parser accepts the prefix in a QName literal and a variable name only.
            var qualified = NcNameLength(localStart + local + 1);
            if (qualified > 0)
            {
                local += 1 + qualified;
            }
        }

        return local > 0
            ? Emit(XPathTokenKind.BracedName, start, localStart + local - start, true)
            : Fail(XPathLexicalError.InvalidBracedName, start, localStart);
    }

    private XPathToken Symbol(int start, char c)
    {
        switch (c)
        {
            case ',':
                if (_depth == _typeDepth)
                {
                    _inType = false;
                }

                return Emit(XPathTokenKind.Comma, start, 1, false);
            case '(':
                _depth++;
                return Emit(XPathTokenKind.LeftParen, start, 1, false);
            case ')':
                _depth--;
                if (_depth < _typeDepth)
                {
                    _inType = false;
                }

                return Emit(XPathTokenKind.RightParen, start, 1, true);
            case '[':
                return Emit(XPathTokenKind.LeftBracket, start, 1, false);
            case ']':
                // A sequence type never contains a bracket, so this closes the predicate that held the type.
                _inType = false;
                return Emit(XPathTokenKind.RightBracket, start, 1, true);
            case '.':
                return Peek(start + 1) == '.'
                    ? Emit(XPathTokenKind.DotDot, start, 2, true)
                    : Emit(XPathTokenKind.Dot, start, 1, true);
            case '/':
                return Peek(start + 1) == '/'
                    ? Emit(XPathTokenKind.SlashSlash, start, 2, false)
                    : Emit(XPathTokenKind.Slash, start, 1, false);
            case '@':
                return Emit(XPathTokenKind.At, start, 1, false);
            case '|':
                return _v30 && Peek(start + 1) == '|'
                    ? Emit(XPathTokenKind.Concat, start, 2, false)
                    : Emit(XPathTokenKind.Pipe, start, 1, false);
            case '-':
                return _v40 && !_inType && Peek(start + 1) == '>'
                    ? Emit(XPathTokenKind.Pipeline, start, 2, false)
                    : Emit(XPathTokenKind.Minus, start, 1, false);
            case '$':
                _variableName = true;
                return Emit(XPathTokenKind.Dollar, start, 1, false);
            case '?':
                if (_v40 && !_inType && Peek(start + 1) == '?')
                {
                    return Emit(XPathTokenKind.TernaryThen, start, 2, false);
                }

                // Outside a sequence type, a "?" of XPath 3.1 starts a lookup: the next token is its key specifier.
                _lookupKey = _v31 && !_inType;
                EndTypeAfterIndicator();
                return Emit(XPathTokenKind.Question, start, 1, true);
            case '=':
                if (_v40 && Peek(start + 1) == '!' && Peek(start + 2) == '>')
                {
                    return Emit(XPathTokenKind.MappingArrow, start, 3, false);
                }

                if (_v40 && Peek(start + 1) == '?' && Peek(start + 2) == '>')
                {
                    return Emit(XPathTokenKind.MethodArrow, start, 3, false);
                }

                return _v31 && Peek(start + 1) == '>'
                    ? Emit(XPathTokenKind.Arrow, start, 2, false)
                    : Emit(XPathTokenKind.Equal, start, 1, false);
            case '+':
                var indicator = _inType && _afterOperand;
                EndTypeAfterIndicator();
                return Emit(XPathTokenKind.Plus, start, 1, indicator);
            case '*':
                return Star(start);
            default:
                return Compound(start, c);
        }
    }

    private XPathToken Compound(int start, char c)
    {
        switch (c)
        {
            case '!' when Peek(start + 1) == '=':
                return Emit(XPathTokenKind.NotEqual, start, 2, false);
            case '<':
                return Peek(start + 1) switch
                {
                    '=' => Emit(XPathTokenKind.LessOrEqual, start, 2, false),
                    '<' => Emit(XPathTokenKind.Precedes, start, 2, false),
                    _ => Emit(XPathTokenKind.Less, start, 1, false),
                };
            case '>':
                return Peek(start + 1) switch
                {
                    '=' => Emit(XPathTokenKind.GreaterOrEqual, start, 2, false),
                    '>' => Emit(XPathTokenKind.Follows, start, 2, false),
                    _ => Emit(XPathTokenKind.Greater, start, 1, false),
                };
            // XPath 4.0: U+00D7 and U+00F7 are synonyms of "*" and "div".
            case '\u00D7' when _v40:
                return Emit(XPathTokenKind.Star, start, 1, false);
            case '\u00F7' when _v40:
                return Emit(XPathTokenKind.Div, start, 1, false);
            case ':' when Peek(start + 1) == ':':
                return Emit(XPathTokenKind.ColonColon, start, 2, false);
            case ':' when _v30 && Peek(start + 1) == '=':
                return Emit(XPathTokenKind.ColonEqual, start, 2, false);
            case ':' when _v31:
                return Emit(XPathTokenKind.Colon, start, 1, false);
            case '!' when _v40 && Peek(start + 1) == '!':
                return Emit(XPathTokenKind.TernaryElse, start, 2, false);
            case '!' when _v30:
                return Emit(XPathTokenKind.Bang, start, 1, false);
            case '#' when _v30:
                return Emit(XPathTokenKind.Hash, start, 1, false);
            case ';' when _v40:
                return Emit(XPathTokenKind.Semicolon, start, 1, false);
            case '`' when _v31:
                // The parser reads the template under 4.0, and a host language its own constructor from 3.1 on: fixed parts are not tokens of the expression language.
                return Emit(XPathTokenKind.Backtick, start, 1, false);
            case '{' when _v30:
                // A sequence type never contains a brace, so this ends the return type of an inline function.
                _inType = false;
                return Emit(XPathTokenKind.LeftBrace, start, 1, false);
            case '}' when _v30:
                // A sequence type never contains a brace, so this closes the constructor that held the type.
                _inType = false;
                return Emit(XPathTokenKind.RightBrace, start, 1, true);
            default:
                var width = char.IsHighSurrogate(c) && char.IsLowSurrogate(Peek(start + 1)) ? 2 : 1;
                return Fail(XPathLexicalError.IllegalCharacter, start, start + width);
        }
    }

    private XPathToken Star(int start)
    {
        if (_afterOperand)
        {
            // A multiplication, or an occurrence indicator while a sequence type is being read.
            var indicator = _inType;
            EndTypeAfterIndicator();
            return Emit(XPathTokenKind.Star, start, 1, indicator);
        }

        if (Peek(start + 1) == ':')
        {
            var local = NcNameLength(start + 2);
            if (local > 0)
            {
                return Emit(XPathTokenKind.LocalWildcard, start, 2 + local, true);
            }
        }

        return Emit(XPathTokenKind.Wildcard, start, 1, true);
    }

    // A sequence type takes at most one occurrence indicator, so one at the level of the type ends it: a following
    // "*" or "+" is an operator. Inside parentheses the type goes on.
    private void EndTypeAfterIndicator()
    {
        if (_depth == _typeDepth)
        {
            _inType = false;
        }
    }

    private readonly XPathTokenKind OperatorKeyword(ReadOnlySpan<char> word) =>
        word switch
        {
            "as" when _v30 => XPathTokenKind.As,
            "at" when _v40 => XPathTokenKind.AtKeyword,
            "and" => XPathTokenKind.And,
            "or" => XPathTokenKind.Or,
            "otherwise" when _v40 => XPathTokenKind.Otherwise,
            "div" => XPathTokenKind.Div,
            "idiv" => XPathTokenKind.IDiv,
            "mod" => XPathTokenKind.Mod,
            "union" => XPathTokenKind.Union,
            "intersect" => XPathTokenKind.Intersect,
            "except" => XPathTokenKind.Except,
            "to" => XPathTokenKind.To,
            "in" => XPathTokenKind.In,
            "return" => XPathTokenKind.Return,
            "satisfies" => XPathTokenKind.Satisfies,
            "then" => XPathTokenKind.Then,
            "else" => XPathTokenKind.Else,
            "instance" => XPathTokenKind.Instance,
            "treat" => XPathTokenKind.Treat,
            "coerce" when _v40 => XPathTokenKind.Coerce,
            "but" when _v40 => XPathTokenKind.ButWith,
            "castable" => XPathTokenKind.Castable,
            "cast" => XPathTokenKind.Cast,
            "eq" => XPathTokenKind.Eq,
            "ne" => XPathTokenKind.Ne,
            "lt" => XPathTokenKind.Lt,
            "le" => XPathTokenKind.Le,
            "gt" => XPathTokenKind.Gt,
            "ge" => XPathTokenKind.Ge,
            "is" => XPathTokenKind.Is,
            // XPath 4.0: synonyms of "<<" and ">>".
            "precedes" when _v40 => XPathTokenKind.Precedes,
            "follows" when _v40 => XPathTokenKind.Follows,
            // XPath 4.0: the inclusive node comparisons.
            "is-not" when _v40 => XPathTokenKind.IsNot,
            "precedes-or-is" when _v40 => XPathTokenKind.PrecedesOrIs,
            "follows-or-is" when _v40 => XPathTokenKind.FollowsOrIs,
            _ => XPathTokenKind.Name,
        };

    // Keywords that start an expression need the next significant character to be a keyword and not a name.
    private readonly XPathTokenKind OperandKeyword(ReadOnlySpan<char> word, int end)
    {
        var next = SkipTrivia(end, out var unterminated);
        var following = unterminated ? '\0' : Peek(next);
        return word switch
        {
            "if" when following == '(' => XPathTokenKind.If,
            "for" when following == '$' || (_v40 && FollowsBindingKeyword(next)) => XPathTokenKind.For,
            "some" when following == '$' => XPathTokenKind.Some,
            "every" when following == '$' => XPathTokenKind.Every,
            "let" when _v30 && following == '$' => XPathTokenKind.Let,
            "function" when _v30 && following == '(' => XPathTokenKind.Function,
            // XPath 4.0 (InlineFunctionExpr, focus function): function { E } and fn { E }.
            "function" or "fn" when _v40 && following == '{' => XPathTokenKind.Function,
            // XPath 4.0: fn is a synonym of function, so fn($x) { E } is an inline function expression.
            "fn" when _v40 && following == '(' => XPathTokenKind.Function,
            "map" when _v31 && following == '{' => XPathTokenKind.Map,
            "array" when _v31 && following == '{' => XPathTokenKind.Array,
            _ => XPathTokenKind.Name,
        };
    }

    // XPath 4.0: "for member $m", "for key $k", and "for value $v" put a keyword between "for" and the variable.
    private readonly bool FollowsBindingKeyword(int start)
    {
        var end = start;
        while (end < _text.Length && (uint)((_text[end] | 0x20) - 'a') <= 'z' - 'a')
        {
            end++;
        }

        var word = _text.Slice(start, end - start);
        if (!word.SequenceEqual("member") && !word.SequenceEqual("key") && !word.SequenceEqual("value"))
        {
            return false;
        }

        var after = SkipTrivia(end, out var unterminated);
        return !unterminated && Peek(after) == '$';
    }

    private readonly char Peek(int index) => (uint)index < (uint)_text.Length ? _text[index] : '\0';

    private static bool IsDigit(char c) => (uint)(c - '0') <= 9;

    // Digits of XPath 4.0: a digit, then digits and underscores that end in a digit. An underscore that no digit
    // follows is left in place, so the name check of the caller reports it.
    private readonly int SkipDigits(int index)
    {
        while (true)
        {
            if (IsDigit(Peek(index)))
            {
                index++;
                continue;
            }

            if (!_v40 || Peek(index) != '_' || !IsDigit(Peek(index - 1)))
            {
                return index;
            }

            var next = SkipUnderscores(index);
            if (!IsDigit(Peek(next)))
            {
                return index;
            }

            index = next;
        }
    }

    private readonly int SkipUnderscores(int index)
    {
        while (Peek(index) == '_')
        {
            index++;
        }

        return index;
    }

    private static bool IsHexDigit(char c) => IsDigit(c) || (uint)((c | 0x20) - 'a') <= 5;

    private static bool IsRadixDigit(char c, bool hex) => hex ? IsHexDigit(c) : c is '0' or '1';

    // NCName is a Name without colons: the first colon, itself a name character, ends it.
    private readonly int NcNameLength(int index)
    {
        if (index >= _text.Length)
        {
            return 0;
        }

        var rest = _text.Slice(index);
        var length = XmlCharClass.NameLength(rest);
        var colon = rest.Slice(0, length).IndexOf(':');
        return colon >= 0 ? colon : length;
    }

    private XPathToken Emit(XPathTokenKind kind, int start, int length, bool afterOperand)
    {
        _position = start + length;
        _afterOperand = afterOperand;
        return Token(kind, start, length);
    }

    private XPathToken Fail(XPathLexicalError error, int start, int end)
    {
        _failed = true;
        _position = end;
        return new XPathToken(XPathTokenKind.Error, new SourceSpan(start, end - start), error);
    }

    private static XPathToken Token(XPathTokenKind kind, int start, int length) =>
        new(kind, new SourceSpan(start, length));
}
