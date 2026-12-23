namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// Parses the patterns of STX 1.0 (Appendix C): <c>Pattern ::= PathPattern | Pattern '|' PathPattern</c>, steps with the <c>@</c> axis, the
/// separators <c>/</c> and <c>//</c>, name tests, wildcards, and kind tests. Predicates are position-free: attributes only, no <c>position()</c>, one per step.
/// A step takes one position-free predicate parsed with <see cref="StxExpressionParser"/>. A failure reports the first problem, positioned inside the expression text.
/// </summary>
internal sealed class StxPatternParser
{
    private static readonly string[] ReverseAxes =
    [
        "parent",
        "ancestor",
        "ancestor-or-self",
        "preceding",
        "preceding-sibling",
    ];

    private readonly string _text;
    private readonly DocumentLocation _start;
    private readonly IReadOnlyDictionary<string, string> _namespaces;
    private int _pos;
    private SchematronProblem _problem;

    private StxPatternParser(string text, DocumentLocation start, IReadOnlyDictionary<string, string> namespaces)
    {
        _text = text;
        _start = start;
        _namespaces = namespaces;
    }

    /// <summary>Parses a pattern.</summary>
    /// <param name="text">The expression text.</param>
    /// <param name="location">The location of the first character of <paramref name="text"/>.</param>
    /// <param name="pattern">The pattern, or an empty one on failure.</param>
    /// <param name="problem">The first problem on failure.</param>
    /// <returns><see langword="true"/> when the text is a supported pattern.</returns>
    internal static bool TryParse(
        string text,
        DocumentLocation location,
        out StxPattern pattern,
        out SchematronProblem problem
    ) => TryParse(text, location, new Dictionary<string, string>(), out pattern, out problem);

    /// <summary>Parses a pattern whose predicates resolve prefixes against namespace declarations.</summary>
    /// <param name="text">The expression text.</param>
    /// <param name="location">The location of the first character of <paramref name="text"/>.</param>
    /// <param name="namespaces">The namespace declarations of the schema by prefix.</param>
    /// <param name="pattern">The pattern, or an empty one on failure.</param>
    /// <param name="problem">The first problem on failure.</param>
    /// <returns><see langword="true"/> when the text is a supported pattern.</returns>
    internal static bool TryParse(
        string text,
        DocumentLocation location,
        IReadOnlyDictionary<string, string> namespaces,
        out StxPattern pattern,
        out SchematronProblem problem
    )
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(namespaces);

        var parser = new StxPatternParser(text, location, namespaces);
        var result = parser.ParsePattern();
        pattern = result ?? new StxPattern([]);
        problem = parser._problem;
        return result is not null;
    }

    private StxPattern? ParsePattern()
    {
        SkipWhite();
        if (_pos >= _text.Length)
        {
            return Fail<StxPattern>("The pattern is empty.");
        }

        var alternatives = new List<StxPathPattern>();
        while (true)
        {
            var path = ParsePath();
            if (path is null)
            {
                return null;
            }

            alternatives.Add(path);
            SkipWhite();
            if (_pos >= _text.Length)
            {
                return new StxPattern(alternatives);
            }

            if (_text[_pos] != '|')
            {
                return Fail<StxPattern>($"Unexpected '{_text[_pos]}'; expected '|', '/', or the end of the pattern.");
            }

            _pos++;
            SkipWhite();
        }
    }

    private StxPathPattern? ParsePath()
    {
        var absolute = Peek('/');
        var descendant = absolute && ReadSeparator();
        if (absolute && !descendant && (_pos >= _text.Length || _text[_pos] == '|'))
        {
            return new StxPathPattern(true, []);
        }

        var steps = new List<StxPatternStep>();
        while (true)
        {
            var step = ParseStep(descendant);
            if (step is null)
            {
                return null;
            }

            steps.Add(step);
            SkipWhite();
            if (!Peek('/'))
            {
                return new StxPathPattern(absolute, steps);
            }

            descendant = ReadSeparator();
        }
    }

    /// <summary>Reads <c>/</c> or <c>//</c> and the whitespace after it.</summary>
    /// <returns><see langword="true"/> for <c>//</c>.</returns>
    private bool ReadSeparator()
    {
        _pos++;
        var descendant = Peek('/');
        if (descendant)
        {
            _pos++;
        }

        SkipWhite();
        return descendant;
    }

    private StxPatternStep? ParseStep(bool afterDescendant)
    {
        var attribute = Peek('@');
        if (attribute)
        {
            _pos++;
            SkipWhite();
            if (_pos >= _text.Length || !(_text[_pos] == '*' || IsNameStart(_text[_pos])))
            {
                return Fail<StxPatternStep>("The attribute step needs a name test; expected a name or '*'.");
            }
        }

        var test = ParseNodeTest(attribute);
        if (test is null)
        {
            return null;
        }

        SkipWhite();
        if (!Peek('['))
        {
            return new StxPatternStep(afterDescendant, attribute, test);
        }

        var predicate = ParsePredicate(attribute);
        return predicate is null ? null : new StxPatternStep(afterDescendant, attribute, test, predicate);
    }

    // One position-free predicate per step. The text up to the matching ']' (outside string literals) goes to the expression parser, so its problems carry positions inside the pattern.
    private StxExpression? ParsePredicate(bool attribute)
    {
        var start = ++_pos;
        var depth = 0;
        var quote = '\0';
        for (; _pos < _text.Length; _pos++)
        {
            var c = _text[_pos];
            if (quote != '\0')
            {
                quote = c == quote ? '\0' : quote;
            }
            else if (c is '\'' or '"')
            {
                quote = c;
            }
            else if (c == '[')
            {
                depth++;
            }
            else if (c == ']' && depth-- == 0)
            {
                break;
            }
        }

        if (_pos >= _text.Length)
        {
            return Fail<StxExpression>("Unterminated predicate; expected ']'.", start);
        }

        var inner = _text.Substring(start, _pos - start);
        _pos++;
        if (inner.Trim().Length == 0)
        {
            return Fail<StxExpression>("The predicate is empty; expected an expression.", start);
        }

        if (IsNumber(inner.Trim()))
        {
            return Fail<StxExpression>(
                "A numeric predicate is positional; STX patterns support position-free predicates only.",
                start
            );
        }

        var location = StxProblems.At(_text, _start, start, string.Empty).Location;
        if (
            !StxExpressionParser.TryParse(
                inner,
                location,
                _namespaces,
                positionFree: true,
                allowContextItem: attribute,
                out var expression,
                out var problem
            )
        )
        {
            _problem = problem;
            return null;
        }

        SkipWhite();
        return Peek('[')
            ? Fail<StxExpression>("A step takes only one predicate; combine the conditions with 'and'.")
            : expression;
    }

    private static bool IsNumber(string text)
    {
        foreach (var c in text)
        {
            if (!(char.IsDigit(c) || c == '.'))
            {
                return false;
            }
        }

        return true;
    }

    private StxNodeTest? ParseNodeTest(bool attribute)
    {
        var start = _pos;
        if (Peek('*'))
        {
            _pos++;
            if (!Peek(':'))
            {
                return new StxNodeTest(StxNodeTestKind.AnyName, null, null);
            }

            _pos++;
            var any = ReadName("Expected a name after '*:'.");
            return any is null ? null : new StxNodeTest(StxNodeTestKind.AnyPrefix, null, any);
        }

        if (_pos >= _text.Length || !IsNameStart(_text[_pos]))
        {
            return Fail<StxNodeTest>(
                _pos >= _text.Length
                    ? "Unexpected end of the pattern; expected a step."
                    : $"Unexpected '{_text[_pos]}'; expected a step: a name, '*', '@', or a kind test."
            );
        }

        var name = ReadName(string.Empty)!;
        if (Peek(':'))
        {
            if (PeekAt(_pos + 1, ':'))
            {
                return Fail<StxNodeTest>(
                    Array.IndexOf(ReverseAxes, name) >= 0
                        ? $"The reverse axis '{name}' is not allowed in an STX pattern; only '@' is a pattern axis."
                        : $"Unknown axis '{name}'; only '@' is a pattern axis.",
                    start
                );
            }

            _pos++;
            if (Peek('*'))
            {
                _pos++;
                return new StxNodeTest(StxNodeTestKind.AnyLocalName, name, null);
            }

            var local = ReadName("Expected a name after the prefix.");
            return local is null ? null : new StxNodeTest(StxNodeTestKind.Name, name, local);
        }

        var afterName = _pos;
        SkipWhite();
        if (!Peek('('))
        {
            _pos = afterName;
            return new StxNodeTest(StxNodeTestKind.Name, null, name);
        }

        if (attribute)
        {
            return Fail<StxNodeTest>(
                "A kind test is not allowed after '@'; the attribute axis takes a name test.",
                start
            );
        }

        _pos++;
        SkipWhite();
        return name == "processing-instruction" ? ParseProcessingInstructionTest() : ParseKindTest(name, start);
    }

    private StxNodeTest? ParseKindTest(string name, int start)
    {
        StxNodeTestKind kind;
        switch (name)
        {
            case "node":
                kind = StxNodeTestKind.Node;
                break;
            case "text":
                kind = StxNodeTestKind.Text;
                break;
            case "cdata":
                kind = StxNodeTestKind.Cdata;
                break;
            case "comment":
                kind = StxNodeTestKind.Comment;
                break;
            default:
                return Fail<StxNodeTest>(
                    $"Unknown kind test '{name}()'; expected node(), text(), cdata(), comment(), or processing-instruction().",
                    start
                );
        }

        if (!Peek(')'))
        {
            return Fail<StxNodeTest>($"The kind test {name}() takes no argument; expected ')'.");
        }

        _pos++;
        return new StxNodeTest(kind, null, null);
    }

    private StxNodeTest? ParseProcessingInstructionTest()
    {
        string? target = null;
        if (Peek('\'') || Peek('"'))
        {
            var quote = _text[_pos];
            var close = _pos + 1;
            while (close < _text.Length && _text[close] != quote)
            {
                close++;
            }

            if (close >= _text.Length)
            {
                return Fail<StxNodeTest>(
                    "Unterminated string literal in the processing-instruction() test.",
                    _text.Length
                );
            }

            target = _text.Substring(_pos + 1, close - _pos - 1);
            _pos = close + 1;
        }
        else if (_pos < _text.Length && IsNameStart(_text[_pos]))
        {
            target = ReadName(string.Empty);
        }

        SkipWhite();
        if (_pos >= _text.Length)
        {
            return Fail<StxNodeTest>("Unterminated processing-instruction() test; expected ')'.");
        }

        if (!Peek(')'))
        {
            return Fail<StxNodeTest>("Expected ')' after the target of the processing-instruction() test.");
        }

        _pos++;
        return new StxNodeTest(StxNodeTestKind.ProcessingInstruction, null, target);
    }

    private string? ReadName(string message)
    {
        if (_pos >= _text.Length || !IsNameStart(_text[_pos]))
        {
            return Fail<string>(message);
        }

        var start = _pos++;
        while (_pos < _text.Length && IsNameChar(_text[_pos]))
        {
            _pos++;
        }

        return _text.Substring(start, _pos - start);
    }

    private static bool IsNameStart(char c) => char.IsLetter(c) || c == '_';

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

    /// <summary>Records the problem at an offset of the text (the current position by default) and returns <see langword="null"/>.</summary>
    private T? Fail<T>(string message, int? offset = null)
        where T : class
    {
        _problem = StxProblems.At(_text, _start, offset ?? _pos, message);
        return null;
    }
}
