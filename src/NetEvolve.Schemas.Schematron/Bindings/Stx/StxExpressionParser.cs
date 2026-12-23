namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.Schematron.Seams;
using Eval = System.Func<StxEvaluationContext, object?>;

/// <summary>
/// Parses the streamable subset of the STX expression language (an XPath 2.0 subset): literals, <c>.</c>, <c>@name</c>, the operators
/// <c>or and = != &lt; &lt;= &gt; &gt;= + - * div idiv mod</c>, parentheses, and a fixed set of functions (including <c>translate</c>, <c>abs</c>, <c>ceiling</c>, <c>floor</c>, and <c>round</c>). Everything that needs the tree
/// (child, descendant, and reverse steps, predicates inside an expression, <c>last()</c>, aggregates, variables) is a dedicated error.
/// </summary>
internal sealed class StxExpressionParser
{
    private static readonly char[] WhiteChars = [' ', '\t', '\r', '\n'];

    private static readonly HashSet<string> NotStreamable =
    [
        "last",
        "count",
        "sum",
        "avg",
        "min",
        "max",
        "id",
        "idref",
        "key",
        "document",
        "doc",
        "root",
        "collection",
    ];

    // Name to minimum and maximum number of arguments.
    private static readonly Dictionary<string, int[]> Arity = new(StringComparer.Ordinal)
    {
        ["position"] = [0, 0],
        ["string"] = [0, 1],
        ["string-length"] = [0, 1],
        ["normalize-space"] = [0, 1],
        ["number"] = [0, 1],
        ["concat"] = [2, int.MaxValue],
        ["contains"] = [2, 2],
        ["starts-with"] = [2, 2],
        ["ends-with"] = [2, 2],
        ["substring-before"] = [2, 2],
        ["substring-after"] = [2, 2],
        ["substring"] = [2, 3],
        ["translate"] = [3, 3],
        ["abs"] = [1, 1],
        ["ceiling"] = [1, 1],
        ["floor"] = [1, 1],
        ["round"] = [1, 1],
        ["upper-case"] = [1, 1],
        ["lower-case"] = [1, 1],
        ["not"] = [1, 1],
        ["boolean"] = [1, 1],
        ["true"] = [0, 0],
        ["false"] = [0, 0],
    };

    private readonly string _text;
    private readonly IReadOnlyDictionary<string, string> _namespaces;
    private readonly bool _positionFree;
    private readonly bool _allowContextItem;
    private int _pos;

    private StxExpressionParser(
        string text,
        IReadOnlyDictionary<string, string> namespaces,
        bool positionFree,
        bool allowContextItem
    )
    {
        _text = text;
        _namespaces = namespaces;
        _positionFree = positionFree;
        _allowContextItem = allowContextItem;
    }

    /// <summary>Parses an expression.</summary>
    /// <param name="text">The expression text.</param>
    /// <param name="location">The location of the first character of <paramref name="text"/>.</param>
    /// <param name="namespaces">The namespace declarations of the schema by prefix; the prefix <c>xml</c> needs none.</param>
    /// <param name="expression">The expression, or an empty one on failure.</param>
    /// <param name="problem">The first problem on failure.</param>
    /// <returns><see langword="true"/> when the text is a supported expression.</returns>
    internal static bool TryParse(
        string text,
        DocumentLocation location,
        IReadOnlyDictionary<string, string> namespaces,
        out StxExpression expression,
        out SchematronProblem problem
    ) => TryParse(text, location, namespaces, positionFree: false, allowContextItem: true, out expression, out problem);

    /// <summary>Parses an expression, optionally restricted to what a pattern predicate may use.</summary>
    /// <param name="text">The expression text.</param>
    /// <param name="location">The location of the first character of <paramref name="text"/>.</param>
    /// <param name="namespaces">The namespace declarations of the schema by prefix; the prefix <c>xml</c> needs none.</param>
    /// <param name="positionFree">Whether <c>position()</c> is rejected.</param>
    /// <param name="allowContextItem">Whether <c>.</c> (and the functions defaulting to it) are allowed.</param>
    /// <param name="expression">The expression, or an empty one on failure.</param>
    /// <param name="problem">The first problem on failure.</param>
    /// <returns><see langword="true"/> when the text is a supported expression.</returns>
    internal static bool TryParse(
        string text,
        DocumentLocation location,
        IReadOnlyDictionary<string, string> namespaces,
        bool positionFree,
        bool allowContextItem,
        out StxExpression expression,
        out SchematronProblem problem
    )
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(namespaces);

        var parser = new StxExpressionParser(text, namespaces, positionFree, allowContextItem);
        try
        {
            var evaluate = parser.ParseOr();
            parser.SkipWhite();
            if (parser._pos < text.Length)
            {
                throw parser.UnexpectedAfterOperand();
            }

            expression = new StxExpression(evaluate);
            problem = default;
            return true;
        }
        catch (SyntaxError error)
        {
            expression = new StxExpression(_ => null);
            problem = StxProblems.At(text, location, error.Offset, error.Message);
            return false;
        }
    }

    private Eval ParseOr()
    {
        var left = ParseAnd();
        while (TryKeyword("or"))
        {
            var (l, r) = (left, ParseAnd());
            left = c => StxExpression.ToBoolean(l(c)) || StxExpression.ToBoolean(r(c));
        }

        return left;
    }

    private Eval ParseAnd()
    {
        var left = ParseComparison();
        while (TryKeyword("and"))
        {
            var (l, r) = (left, ParseComparison());
            left = c => StxExpression.ToBoolean(l(c)) && StxExpression.ToBoolean(r(c));
        }

        return left;
    }

    private Eval ParseComparison()
    {
        var left = ParseAdditive();
        var op = ReadComparator();
        if (op is null)
        {
            return left;
        }

        var right = ParseAdditive();
        return c => StxExpression.Compare(op, left(c), right(c));
    }

    private string? ReadComparator()
    {
        SkipWhite();
        if (_pos >= _text.Length)
        {
            return null;
        }

        var c = _text[_pos];
        var op = c switch
        {
            '=' => "=",
            '!' when PeekAt(_pos + 1, '=') => "!=",
            '<' => PeekAt(_pos + 1, '=') ? "<=" : "<",
            '>' => PeekAt(_pos + 1, '=') ? ">=" : ">",
            _ => null,
        };
        _pos += op?.Length ?? 0;
        return op;
    }

    private Eval ParseAdditive()
    {
        var left = ParseMultiplicative();
        while (true)
        {
            SkipWhite();
            var subtract = Peek('-');
            if (!subtract && !Peek('+'))
            {
                return left;
            }

            _pos++;
            var (l, r) = (left, ParseMultiplicative());
            left = subtract
                ? c => StxExpression.ToNumber(l(c)) - StxExpression.ToNumber(r(c))
                : c => StxExpression.ToNumber(l(c)) + StxExpression.ToNumber(r(c));
        }
    }

    private Eval ParseMultiplicative()
    {
        var left = ParseUnary();
        while (true)
        {
            Func<double, double, double> op;
            SkipWhite();
            if (Peek('*'))
            {
                _pos++;
                op = (x, y) => x * y;
            }
            else if (TryKeyword("div"))
            {
                op = (x, y) => x / y;
            }
            else if (TryKeyword("idiv"))
            {
                // ponytail: no FOAR0001 on a zero divisor; the result is infinity or NaN.
                op = (x, y) => Math.Truncate(x / y);
            }
            else if (TryKeyword("mod"))
            {
                op = (x, y) => x % y;
            }
            else
            {
                return left;
            }

            var (l, r) = (left, ParseUnary());
            left = c => op(StxExpression.ToNumber(l(c)), StxExpression.ToNumber(r(c)));
        }
    }

    private Eval ParseUnary()
    {
        SkipWhite();
        if (!Peek('-'))
        {
            return ParsePrimary();
        }

        _pos++;
        var inner = ParseUnary();
        return c => -StxExpression.ToNumber(inner(c));
    }

    private Eval ParsePrimary()
    {
        SkipWhite();
        if (_pos >= _text.Length)
        {
            throw new SyntaxError(_pos, "Unexpected end of the expression; expected an operand.");
        }

        var ch = _text[_pos];
        if (char.IsDigit(ch) || (ch == '.' && _pos + 1 < _text.Length && char.IsDigit(_text[_pos + 1])))
        {
            return ParseNumber();
        }

        switch (ch)
        {
            case '.':
                if (PeekAt(_pos + 1, '.'))
                {
                    throw new SyntaxError(_pos, "The parent step '..' is not streamable.");
                }

                if (!_allowContextItem)
                {
                    throw ContextItemNotAllowed(_pos);
                }

                _pos++;
                return c => c.Value;
            case '\'' or '"':
                var text = ParseString(ch);
                return _ => text;
            case '(':
                _pos++;
                var inner = ParseOr();
                SkipWhite();
                if (!Peek(')'))
                {
                    throw new SyntaxError(_pos, "Expected ')'.");
                }

                _pos++;
                return inner;
            case '@':
                return ParseAttribute();
            case '$':
                throw new SyntaxError(_pos, "Variables are not supported in the streamable STX expression subset.");
            case '/':
                throw LocationPath();
            default:
                if (!IsNameStart(ch))
                {
                    throw new SyntaxError(_pos, $"Unexpected '{ch}'; expected an operand.");
                }

                return ParseNameOrCall();
        }
    }

    private Eval ParseNumber()
    {
        var start = _pos;
        while (_pos < _text.Length && char.IsDigit(_text[_pos]))
        {
            _pos++;
        }

        if (Peek('.'))
        {
            _pos++;
            while (_pos < _text.Length && char.IsDigit(_text[_pos]))
            {
                _pos++;
            }
        }

        var number = StxExpression.ParseNumber(_text.AsSpan(start, _pos - start));
        return _ => number;
    }

    private string ParseString(char quote)
    {
        var builder = new StringBuilder();
        _pos++;
        while (true)
        {
            if (_pos >= _text.Length)
            {
                throw new SyntaxError(_text.Length, "Unterminated string literal.");
            }

            var c = _text[_pos++];
            if (c != quote)
            {
                _ = builder.Append(c);
            }
            else if (Peek(quote))
            {
                _ = builder.Append(quote);
                _pos++;
            }
            else
            {
                return builder.ToString();
            }
        }
    }

    private Eval ParseAttribute()
    {
        _pos++;
        if (_pos >= _text.Length || !IsNameStart(_text[_pos]))
        {
            throw new SyntaxError(_pos, "The attribute step needs a name; the wildcard '@*' is not supported.");
        }

        var start = _pos;
        var name = ReadName();
        var key = name;
        if (Peek(':') && _pos + 1 < _text.Length && IsNameStart(_text[_pos + 1]))
        {
            _pos++;
            var local = ReadName();
            if (!TryResolvePrefix(name, out var uri))
            {
                throw new SyntaxError(start, $"The namespace prefix '{name}' is not declared by an ns element.");
            }

            key = StxAttributeKey.Of(uri, local);
        }

        // An unprefixed attribute name has no namespace; the default namespace does not apply to it.
        return c => c.Attributes.TryGetValue(key, out var value) ? value : null;
    }

    private bool TryResolvePrefix(string prefix, out string uri)
    {
        if (_namespaces.TryGetValue(prefix, out uri!))
        {
            return true;
        }

        if (string.Equals(prefix, "xml", StringComparison.Ordinal))
        {
            uri = StxAttributeKey.XmlNamespace;
            return true;
        }

        return false;
    }

    private Eval ParseNameOrCall()
    {
        var start = _pos;
        var name = ReadName();
        if (Peek(':') && PeekAt(_pos + 1, ':'))
        {
            throw new SyntaxError(
                start,
                $"The axis '{name}::' is not streamable; only '.' and '@name' select nodes in an STX expression."
            );
        }

        if (Peek(':') && _pos + 1 < _text.Length && IsNameStart(_text[_pos + 1]))
        {
            _pos++;
            name += ":" + ReadName();
        }

        SkipWhite();
        if (!Peek('('))
        {
            throw new SyntaxError(
                start,
                $"The child step '{name}' is not streamable; only '.' and '@name' select nodes in an STX expression."
            );
        }

        _pos++;
        var args = new List<Eval>();
        SkipWhite();
        if (Peek(')'))
        {
            _pos++;
        }
        else
        {
            while (true)
            {
                args.Add(ParseOr());
                SkipWhite();
                var more = Peek(',');
                if (!more && !Peek(')'))
                {
                    throw new SyntaxError(_pos, "Expected ')' or ','.");
                }

                _pos++;
                if (!more)
                {
                    break;
                }
            }
        }

        return BindFunction(name, start, [.. args]);
    }

    private Eval BindFunction(string name, int start, Eval[] a)
    {
        if (NotStreamable.Contains(name))
        {
            throw new SyntaxError(
                start,
                $"The function {name}() is not streamable; it needs more than the current node."
            );
        }

        if (!Arity.TryGetValue(name, out var range))
        {
            throw new SyntaxError(start, $"Unknown function '{name}'.");
        }

        if (a.Length < range[0] || a.Length > range[1])
        {
            var expected =
                range[1] == int.MaxValue ? $"at least {range[0]}"
                : range[0] == range[1] ? range[0].ToString(CultureInfo.InvariantCulture)
                : $"{range[0]} to {range[1]}";
            throw new SyntaxError(
                start,
                $"The function {name}() does not take {a.Length} argument(s); expected {expected}."
            );
        }

        if (name == "position" && _positionFree)
        {
            throw new SyntaxError(
                start,
                "position() is not allowed in a pattern predicate; a predicate must be position-free."
            );
        }

        if (!_allowContextItem && a.Length == 0 && name is "string" or "string-length" or "normalize-space" or "number")
        {
            throw ContextItemNotAllowed(start);
        }

        // The optional first argument defaults to the context item.
        string Text0(StxEvaluationContext c) => a.Length == 0 ? c.Value : StxExpression.ToText(a[0](c));
        string Text(StxEvaluationContext c, int i) => StxExpression.ToText(a[i](c));

        return name switch
        {
            "position" => c => (double)c.Position,
            "string" => c => Text0(c),
            "string-length" => c => (double)CodePointCount(Text0(c)),
            "normalize-space" => c =>
                string.Join(" ", Text0(c).Split(WhiteChars, StringSplitOptions.RemoveEmptyEntries)),
            "number" => c => StxExpression.ToNumber(a.Length == 0 ? c.Value : a[0](c)),
            "concat" => c => Concat(a, c),
            "contains" => c => IndexOf(Text(c, 0), Text(c, 1)) >= 0,
            "starts-with" => c => Text(c, 0).StartsWith(Text(c, 1), StringComparison.Ordinal),
            "ends-with" => c => Text(c, 0).EndsWith(Text(c, 1), StringComparison.Ordinal),
            "substring-before" => c =>
            {
                var s = Text(c, 0);
                var i = IndexOf(s, Text(c, 1));
                return i < 0 ? string.Empty : s.Substring(0, i);
            },
            "substring-after" => c =>
            {
                var s = Text(c, 0);
                var t = Text(c, 1);
                var i = IndexOf(s, t);
                return i < 0 ? string.Empty : s.Substring(i + t.Length);
            },
            "substring" => c =>
                Substring(
                    Text(c, 0),
                    StxExpression.ToNumber(a[1](c)),
                    a.Length > 2 ? StxExpression.ToNumber(a[2](c)) : null
                ),
            "translate" => c => Translate(Text(c, 0), Text(c, 1), Text(c, 2)),
            "abs" => c => Numeric(a[0](c), Math.Abs),
            "ceiling" => c => Numeric(a[0](c), Math.Ceiling),
            "floor" => c => Numeric(a[0](c), Math.Floor),
            "round" => c => Numeric(a[0](c), Round),
            "upper-case" => c => Text(c, 0).ToUpperInvariant(),
#pragma warning disable CA1308 // fn:lower-case is a conversion for output, not a normalization for comparison.
            "lower-case" => c => Text(c, 0).ToLower(CultureInfo.InvariantCulture),
#pragma warning restore CA1308
            "not" => c => !StxExpression.ToBoolean(a[0](c)),
            "boolean" => c => StxExpression.ToBoolean(a[0](c)),
            "true" => _ => true,
            _ => _ => false,
        };
    }

    private static string Concat(Eval[] arguments, StxEvaluationContext context)
    {
        var builder = new StringBuilder();
        foreach (var argument in arguments)
        {
            _ = builder.Append(StxExpression.ToText(argument(context)));
        }

        return builder.ToString();
    }

    // The empty sequence stays empty; any other value is converted to a double first.
    private static double? Numeric(object? value, Func<double, double> function) =>
        value is null ? null : function(StxExpression.ToNumber(value));

    // fn:round: halves round toward positive infinity; a negative value that rounds to zero keeps the sign.
    // Not floor(x + 0.5), which is off by one for 0.49999999999999994 and for large odd integers.
    private static double Round(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || Math.Abs(value) >= 4503599627370496d)
        {
            return value;
        }

        var floor = Math.Floor(value);
        var rounded = value - floor >= 0.5 ? floor + 1 : floor;
        return rounded == 0 && value < 0 ? -0.0 : rounded;
    }

    // fn:translate: the first occurrence of a character in the map string decides; a character without a
    // counterpart in the translate string is removed. Characters are code points, so a surrogate pair is one.
    private static string Translate(string text, string map, string translation)
    {
        if (text.Length == 0 || map.Length == 0)
        {
            return text;
        }

        var from = CodePoints(map);
        var to = CodePoints(translation);
        var builder = new StringBuilder(text.Length);
        foreach (var character in CodePoints(text))
        {
            var index = from.IndexOf(character);
            if (index < 0)
            {
                _ = builder.Append(character);
            }
            else if (index < to.Count)
            {
                _ = builder.Append(to[index]);
            }
        }

        return builder.ToString();
    }

    // Splits a string into code points; an unpaired surrogate is a code point of its own.
    private static List<string> CodePoints(string text)
    {
        var result = new List<string>(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var pair = char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]);
            result.Add(pair ? text.Substring(i++, 2) : text[i].ToString());
        }

        return result;
    }

    private static int IndexOf(string text, string value) =>
        text.AsSpan().IndexOf(value.AsSpan(), StringComparison.Ordinal);

    // A character is a code point: a valid surrogate pair counts once, an unpaired surrogate counts as one character.
    private static int CodePointCount(string text)
    {
        var count = text.Length;
        for (var i = 1; i < text.Length; i++)
        {
            if (char.IsHighSurrogate(text[i - 1]) && char.IsLowSurrogate(text[i]))
            {
                count--;
                i++;
            }
        }

        return count;
    }

    // XPath rounding: positions from round(start) up to, excluding, round(start) + round(length); NaN selects nothing.
    // Positions count code points, so a surrogate pair is never split.
    private static string Substring(string text, double start, double? length)
    {
        var first = Math.Floor(start + 0.5);
        var end = length is { } l ? first + Math.Floor(l + 0.5) : double.PositiveInfinity;
        var builder = new StringBuilder();
        var position = 1;
        for (var i = 0; i < text.Length; position++)
        {
            var width =
                char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]) ? 2 : 1;
            if (position >= first && position < end)
            {
                _ = builder.Append(text, i, width);
            }

            i += width;
        }

        return builder.ToString();
    }

    private SyntaxError UnexpectedAfterOperand() =>
        _text[_pos] switch
        {
            '/' => LocationPath(),
            '[' => new SyntaxError(
                _pos,
                "Predicates inside an expression are not supported; only '.' and '@name' select nodes."
            ),
            var c => new SyntaxError(_pos, $"Unexpected '{c}'; expected an operator or the end of the expression."),
        };

    private SyntaxError LocationPath() =>
        new(_pos, "A location path is not streamable; only '.' and '@name' select nodes in an STX expression.");

    private bool TryKeyword(string word)
    {
        SkipWhite();
        var end = _pos + word.Length;
        if (
            string.CompareOrdinal(_text, _pos, word, 0, word.Length) != 0
            || (end < _text.Length && IsNameChar(_text[end]))
        )
        {
            return false;
        }

        _pos = end;
        return true;
    }

    private string ReadName()
    {
        var start = _pos++;
        while (_pos < _text.Length && IsNameChar(_text[_pos]))
        {
            _pos++;
        }

        return _text.Substring(start, _pos - start);
    }

    private static bool IsNameStart(char c) => char.IsLetter(c) || c == '_';

    private static SyntaxError ContextItemNotAllowed(int offset) =>
        new(
            offset,
            "The context item is not available here; the value of an element is not known at its start tag. Use '@name' or test an attribute."
        );

    private static bool IsNameChar(char c) => char.IsLetterOrDigit(c) || c is '_' or '-' or '.';

    private bool Peek(char c) => PeekAt(_pos, c);

    private bool PeekAt(int index, char c) => index < _text.Length && _text[index] == c;

    private void SkipWhite()
    {
        while (_pos < _text.Length && char.IsWhiteSpace(_text[_pos]))
        {
            _pos++;
        }
    }

#pragma warning disable CA1032, CA1064, RCS1194 // Private control-flow exception that never leaves the parser.
    private sealed class SyntaxError : Exception
    {
        internal SyntaxError(int offset, string message)
            : base(message) => Offset = offset;

        internal int Offset { get; }
    }
#pragma warning restore CA1032, CA1064, RCS1194
}
