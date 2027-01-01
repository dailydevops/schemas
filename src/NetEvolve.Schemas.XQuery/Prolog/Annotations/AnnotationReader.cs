namespace NetEvolve.Schemas.XQuery.Prolog.Annotations;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>Reads the annotations of a <c>declare</c> declaration (XQuery 3.0, production Annotation) with the XPath parser, which reads the ones of inline functions and function tests too.</summary>
internal static class AnnotationReader
{
    private static readonly IReadOnlyList<Annotation> None = Array.Empty<Annotation>();

    /// <summary>Reads the annotations after <c>declare</c>; the cursor stands behind them.</summary>
    /// <param name="cursor">The cursor, behind the word <c>declare</c>.</param>
    /// <returns>The annotations in source order, none before XQuery 3.0 or when the next character is not a percent sign.</returns>
    /// <exception cref="NetEvolve.Schemas.XPath.Errors.XPathException">An annotation is not valid (XPST0003).</exception>
    public static IReadOnlyList<Annotation> Read(PrologCursor cursor)
    {
        if (cursor.Level < XQueryVersion.V30)
        {
            return None;
        }

        cursor.SkipBlanks();
        if (cursor.Position >= cursor.Text.Length || cursor.Text[cursor.Position] != '%')
        {
            return None;
        }

        var parser = new ExpressionParser(
            cursor.Text.AsSpan(),
            cursor.Level.ToXPath(),
            XPathParser.MaxNestingDepth,
            new XQueryParserExtension(cursor.Level, cursor.SchemaResolver is not null),
            cursor.Position
        );
        var annotations = parser.ParseAnnotationsHost();
        cursor.Reset(parser.Current.Span.Offset);
        return annotations;
    }
}
