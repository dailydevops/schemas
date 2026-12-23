namespace NetEvolve.Schemas.XPath.Syntax.Parser;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// Parses an XPath expression into the syntax tree; XPath 2.0 is the default, XPath 3.0 is selected by the version.
/// </summary>
/// <remarks>
/// <para>
/// The grammar is XPath 2.0 (Second Edition) appendix A, extended by XPath 3.0 when that version is selected: the
/// productions of A.1, the precedence order of A.4, and the extra-grammatical constraints (leading lone slash,
/// reserved function names, occurrence indicators). Every syntax error, including a lexical one, is reported as
/// XPST0003 with the offset and length of the offending token.
/// </para>
/// <para>
/// Limitation: expressions nested deeper than <see cref="MaxNestingDepth"/> (parentheses, predicates, function
/// arguments, conditionals, unary signs, and, in XPath 3.0, parenthesized and function item types together) are
/// rejected with XPST0003 at the token that exceeds the bound, so hostile input ends in a diagnostic and not in a
/// stack overflow. The bound is <see cref="MaxNestingDepth"/> unless the caller passes another one (the static context
/// does, #640); a left-deep chain of binary operators does not nest and is bounded by the recursion depth
/// limit of the lowering (XP-75, #229).
/// Static checks beyond the grammar (names, functions, prefixes, the namespace axis) are not part of parsing.
/// </para>
/// </remarks>
internal static class XPathParser
{
    /// <summary>The default for the deepest nesting of expressions the parser accepts.</summary>
    internal const int MaxNestingDepth = 100;

    /// <summary>Parses an expression without throwing.</summary>
    /// <param name="text">The expression.</param>
    /// <param name="expression">The tree when the expression is valid, otherwise <see langword="null"/>.</param>
    /// <param name="diagnostic">The XPST0003 diagnostic when the expression is not valid.</param>
    /// <returns><see langword="true"/> when the expression is valid.</returns>
    public static bool TryParse(ReadOnlySpan<char> text, out Expression? expression, out XPathDiagnostic diagnostic) =>
        TryParse(text, XPathVersion.V20, MaxNestingDepth, out expression, out diagnostic);

    /// <summary>Parses an expression of the given language version without throwing.</summary>
    /// <param name="text">The expression.</param>
    /// <param name="version">The language version that decides which grammar applies.</param>
    /// <param name="expression">The tree when the expression is valid, otherwise <see langword="null"/>.</param>
    /// <param name="diagnostic">The XPST0003 diagnostic when the expression is not valid.</param>
    /// <returns><see langword="true"/> when the expression is valid.</returns>
    public static bool TryParse(
        ReadOnlySpan<char> text,
        XPathVersion version,
        out Expression? expression,
        out XPathDiagnostic diagnostic
    ) => TryParse(text, version, MaxNestingDepth, out expression, out diagnostic);

    /// <summary>Parses an expression of the given language version under a nesting bound without throwing.</summary>
    /// <param name="text">The expression.</param>
    /// <param name="version">The language version that decides which grammar applies.</param>
    /// <param name="maxNestingDepth">The deepest nesting accepted, one or more.</param>
    /// <param name="expression">The tree when the expression is valid, otherwise <see langword="null"/>.</param>
    /// <param name="diagnostic">The XPST0003 diagnostic when the expression is not valid.</param>
    /// <returns><see langword="true"/> when the expression is valid.</returns>
    public static bool TryParse(
        ReadOnlySpan<char> text,
        XPathVersion version,
        int maxNestingDepth,
        out Expression? expression,
        out XPathDiagnostic diagnostic
    ) => TryParse(text, version, maxNestingDepth, null, out expression, out diagnostic);

    /// <summary>Parses an expression with the handlers of a host language without throwing.</summary>
    /// <param name="text">The expression.</param>
    /// <param name="version">The language version that decides which grammar applies.</param>
    /// <param name="maxNestingDepth">The deepest nesting accepted, one or more.</param>
    /// <param name="extension">The host handlers; <see langword="null"/> parses plain XPath.</param>
    /// <param name="expression">The tree when the expression is valid, otherwise <see langword="null"/>.</param>
    /// <param name="diagnostic">The XPST0003 diagnostic when the expression is not valid.</param>
    /// <returns><see langword="true"/> when the expression is valid.</returns>
    public static bool TryParse(
        ReadOnlySpan<char> text,
        XPathVersion version,
        int maxNestingDepth,
        IExpressionParserExtension? extension,
        out Expression? expression,
        out XPathDiagnostic diagnostic
    )
    {
        try
        {
            expression = new ExpressionParser(text, version, maxNestingDepth, extension).ParseExpression();
            diagnostic = default;
            return true;
        }
        catch (XPathException exception)
        {
            expression = null;
            diagnostic = exception.Diagnostic;
            return false;
        }
    }

    /// <summary>
    /// Host entry: starts the XPath lexer at an offset, parses one expression, and returns the offset where it stops, so
    /// that a host can switch lexer modes around it.
    /// </summary>
    /// <param name="text">The whole text; the offsets of the tree and of a diagnostic refer to it.</param>
    /// <param name="startOffset">The offset where the expression starts.</param>
    /// <param name="version">The language version that decides which grammar applies.</param>
    /// <param name="maxNestingDepth">The deepest nesting accepted, one or more.</param>
    /// <param name="extension">The host handlers; <see langword="null"/> parses plain XPath.</param>
    /// <param name="expression">The tree when the expression is valid, otherwise <see langword="null"/>.</param>
    /// <param name="endOffset">
    /// The offset of the first token that cannot continue the expression, such as the closing brace of an enclosed
    /// expression, or the length of the text when the expression runs to the end.
    /// </param>
    /// <param name="diagnostic">The XPST0003 diagnostic when the expression is not valid.</param>
    /// <returns><see langword="true"/> when an expression was parsed.</returns>
    public static bool TryParseAt(
        ReadOnlySpan<char> text,
        int startOffset,
        XPathVersion version,
        int maxNestingDepth,
        IExpressionParserExtension? extension,
        out Expression? expression,
        out int endOffset,
        out XPathDiagnostic diagnostic
    )
    {
        try
        {
            expression = new ExpressionParser(
                text,
                version,
                maxNestingDepth,
                extension,
                startOffset
            ).ParseExpressionUntilHost(out endOffset);
            diagnostic = default;
            return true;
        }
        catch (XPathException exception)
        {
            expression = null;
            endOffset = startOffset;
            diagnostic = exception.Diagnostic;
            return false;
        }
    }
}
