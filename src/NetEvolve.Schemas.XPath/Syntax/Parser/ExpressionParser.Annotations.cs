namespace NetEvolve.Schemas.XPath.Syntax.Parser;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>The annotations of a host language that has them (see <see cref="IAcceptsAnnotations"/>).</summary>
internal ref partial struct ExpressionParser
{
    private static readonly IReadOnlyList<Annotation> NoAnnotations = Array.Empty<Annotation>();

    /// <summary>Gets a value indicating whether the grammar has annotations and the current token starts one.</summary>
    public readonly bool AtAnnotation =>
        _v30
        && _extension is IAcceptsAnnotations
        && _current.Kind == XPathTokenKind.Error
        && _current.Span.Length == 1
        && _text[_current.Span.Offset] == '%';

    /// <summary>Parses the annotations at the current token, none when it does not start one, and consumes them.</summary>
    /// <returns>The annotations in source order.</returns>
    /// <exception cref="XPathException">An annotation is not valid (XPST0003).</exception>
    public IReadOnlyList<Annotation> ParseAnnotationsHost() => ParseAnnotations();

    // [Annotation] "%" EQName ("(" Literal ("," Literal)* ")")?; a literal is a string, an integer, a decimal, or a double, without a sign.
    private IReadOnlyList<Annotation> ParseAnnotations()
    {
        if (!AtAnnotation)
        {
            return NoAnnotations;
        }

        var annotations = new List<Annotation>();
        while (AtAnnotation)
        {
            // The lexer reads an illegal character as an error and then stops, so the name behind the percent sign is read by a lexer that starts there.
            var start = _current.Span.Offset;
            ResumeAt(_current.Span.End);
            var nameToken = _current;
            if (nameToken.Kind is not (XPathTokenKind.Name or XPathTokenKind.QName or XPathTokenKind.BracedName))
            {
                throw Unexpected();
            }

            _ = Advance();
            var name = CreateName(nameToken);
            var values = new List<string>();
            var arguments = _v40 ? new List<Expression>() : null;
            if (Accept(XPathTokenKind.LeftParen))
            {
                // XPath 4.0 accepts an empty argument list, which is the same as none.
                if (_v40 && _current.Kind == XPathTokenKind.RightParen)
                {
                    _ = Advance();
                }
                else
                {
                    do
                    {
                        if (_v40)
                        {
                            var argument = ParseAnnotationArgument40();
                            arguments!.Add(argument);
                            values.Add(argument is StringLiteral text ? text.Value : ArgumentText(argument));
                            continue;
                        }

                        var literal = _current;
                        switch (literal.Kind)
                        {
                            case XPathTokenKind.StringLiteral:
                                values.Add(UnquoteString(literal));
                                break;
                            case XPathTokenKind.IntegerLiteral
                            or XPathTokenKind.DecimalLiteral
                            or XPathTokenKind.DoubleLiteral:
                                values.Add(TextOf(literal).ToString());
                                break;
                            default:
                                throw Unexpected();
                        }

                        _ = Advance();
                    } while (Accept(XPathTokenKind.Comma));

                    Expect(XPathTokenKind.RightParen);
                }
            }

            annotations.Add(new Annotation(Span(start), name, values, arguments));

            // The lexer reads a word behind a name as an operator, so a "function" that follows the annotation would arrive as a name; the token is read again as the start of an operand.
            ResumeAt(_current.Span.Offset);
        }

        return annotations;
    }

    // XPath 4.0 annotation values: a string, a number with an optional sign, true() or false(), or a QName literal; the sign is part of the lexeme.
    private Expression ParseAnnotationArgument40()
    {
        Expression argument;
        switch (_current.Kind)
        {
            case XPathTokenKind.StringLiteral:
                var literal = _current;
                _ = Advance();
                argument = new StringLiteral(literal.Span, UnquoteString(literal));
                break;
            case XPathTokenKind.Hash:
                argument = ParseQNameLiteral();
                break;
            case XPathTokenKind.Name:
                argument = ParseJNodeBooleanKey();
                break;
            default:
                argument = ParseJNodeNumericKey();
                break;
        }

        return argument;
    }

    private static string ArgumentText(Expression argument) =>
        argument switch
        {
            IntegerLiteral integer => integer.Lexeme,
            DecimalLiteral number => number.Lexeme,
            DoubleLiteral number => number.Lexeme,
            FunctionCall call => call.Name.LocalName,
            QNameLiteral name => name.Name.LocalName,
            _ => string.Empty,
        };
}
