namespace NetEvolve.Schemas.XPath.Syntax.Parser;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>The namespace declarations before the expression (XPath 4.0).</summary>
internal ref partial struct ExpressionParser
{
    // XPath ::= DefaultElementNamespaceDecl? (NamespaceDecl ";")* Expr, the declarations only; a missing semicolon, a second
    // default declaration, or a default declaration after a prefix declaration is a syntax error, as is a declaration that
    // XPath does not have (default function namespace, variable, option).
    private bool TryParseNamespaceDeclarations(
        out string? defaultElementNamespace,
        out List<NamespaceDeclaration>? declarations
    )
    {
        defaultElementNamespace = null;
        declarations = null;

        if (IsDeclareFollowedBy("default"))
        {
            _ = Advance();
            _ = Advance();
            ExpectKeyword("element");
            ExpectKeyword("namespace");
            defaultElementNamespace = ParseUriLiteral();
            ExpectSemicolon();
        }

        while (IsDeclareFollowedBy("namespace"))
        {
            var start = _current.Span.Offset;
            _ = Advance();
            _ = Advance();
            if (_current.Kind != XPathTokenKind.Name)
            {
                throw Unexpected();
            }

            var prefix = TextOf(_current).ToString();
            _ = Advance();
            if (_current.Kind != XPathTokenKind.Equal)
            {
                throw Unexpected();
            }

            _ = Advance();
            var namespaceName = ParseUriLiteral();
            ExpectSemicolon();
            (declarations ??= []).Add(new NamespaceDeclaration(prefix, namespaceName, Span(start)));
        }

        return defaultElementNamespace is not null || declarations is not null;
    }

    // "declare" followed by a keyword cannot start an expression, so reading it as a declaration takes nothing from the
    // name test "declare".
    private bool IsDeclareFollowedBy(string keyword)
    {
        if (!IsName(_current, "declare") || PeekKind() != XPathTokenKind.Name)
        {
            return false;
        }

        return TextOf(_peeked).SequenceEqual(keyword.AsSpan());
    }

    private void ExpectKeyword(string keyword)
    {
        if (!IsName(_current, keyword))
        {
            throw Unexpected();
        }

        _ = Advance();
    }

    private void ExpectSemicolon()
    {
        if (_current.Kind != XPathTokenKind.Semicolon)
        {
            throw Unexpected();
        }

        _ = Advance();
    }

    private string ParseUriLiteral()
    {
        if (_current.Kind != XPathTokenKind.StringLiteral)
        {
            throw Unexpected();
        }

        var value = UnquoteString(_current);
        _ = Advance();
        return value;
    }
}
