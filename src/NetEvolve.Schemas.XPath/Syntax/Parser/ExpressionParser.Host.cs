namespace NetEvolve.Schemas.XPath.Syntax.Parser;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>The members a host language handler uses (see <see cref="IExpressionParserExtension"/>).</summary>
internal ref partial struct ExpressionParser
{
    /// <summary>Gets the current token, the one the parser has not consumed yet.</summary>
    public readonly XPathToken Current => _current;

    /// <summary>Gets the whole text the parser reads.</summary>
    public readonly ReadOnlySpan<char> Text => _text;

    /// <summary>Gets the language version of the grammar.</summary>
    public readonly XPathVersion Version => _version;

    /// <summary>Gets the extension of the host language that this parse runs with, <see langword="null"/> for none; a handler reads the per-parse settings of its host from it.</summary>
    public readonly IExpressionParserExtension? HostExtension => _extension;

    /// <summary>Gets the span from an offset to the end of the last consumed token.</summary>
    /// <param name="start">The start offset.</param>
    /// <returns>The span.</returns>
    public readonly SourceSpan SpanFrom(int start) => Span(start);

    /// <summary>Parses a nested <c>ExprSingle</c> with the full XPath grammar and the host handlers.</summary>
    /// <returns>The tree.</returns>
    /// <exception cref="XPathException">The input is not valid (XPST0003).</exception>
    public Expression ParseNestedExprSingle() => ParseExprSingle();

    /// <summary>Parses a nested <c>Expr</c>, a comma separated list of <c>ExprSingle</c>.</summary>
    /// <returns>The tree.</returns>
    /// <exception cref="XPathException">The input is not valid (XPST0003).</exception>
    public Expression ParseNestedExpr() => ParseExpr();

    /// <summary>Parses a variable name, the name after <c>$</c>, and consumes it.</summary>
    /// <returns>The name node.</returns>
    /// <exception cref="XPathException">The current token is not a name (XPST0003).</exception>
    public QualifiedName ParseVariableNameHost() => ParseVariableName();

    /// <summary>Parses a sequence type, such as the type of a variable declaration, and consumes it.</summary>
    /// <returns>The sequence type node.</returns>
    /// <exception cref="XPathException">The input is not a sequence type (XPST0003).</exception>
    public SequenceType ParseSequenceTypeHost() => ParseSequenceType();

    /// <summary>Consumes a name token with the given text, such as a keyword the XPath lexer reads as a name.</summary>
    /// <param name="name">The text.</param>
    /// <exception cref="XPathException">The current token is something else (XPST0003).</exception>
    public void ExpectName(string name)
    {
        if (_current.Kind != XPathTokenKind.Name || !TextOf(_current).SequenceEqual(name.AsSpan()))
        {
            throw Unexpected();
        }

        _ = Advance();
    }

    /// <summary>Creates the XPST0003 exception for the current token.</summary>
    /// <returns>The exception.</returns>
    public readonly XPathException Failure() => Unexpected();

    /// <summary>
    /// Restarts the lexer at an offset after the host scanned text of its own, for a lexer mode that XPath does not
    /// have; the next token is read from there with a fresh lexer state.
    /// </summary>
    /// <param name="offset">The offset where the host stopped.</param>
    /// <param name="afterOperand">Whether the text before the offset ended an operand, so that a reserved word is an operator.</param>
    public void ResumeAt(int offset, bool afterOperand = false)
    {
        _lexer = new XPathLexer(_text, _version, offset, afterOperand);
        _hasPeeked = false;
        _lastEnd = offset;
        _current = _lexer.Next();
    }

    /// <summary>Parses an <c>Expr</c> from the start offset and stops at the first token that cannot continue it.</summary>
    /// <param name="end">The offset of that token, or the length of the text at its end.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="XPathException">The input is not valid (XPST0003).</exception>
    public Expression ParseExpressionUntilHost(out int end)
    {
        var scratch = _scratch = ParserScratch.Rent();
        try
        {
            var expression = ParseExpr();
            end = _current.Span.Offset;
            return expression;
        }
        finally
        {
            _scratch = null;
            ParserScratch.Return(scratch);
        }
    }
}
