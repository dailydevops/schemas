namespace NetEvolve.Schemas.XQuery.Syntax;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>The extension of the XPath parser for XQuery: it asks the registered handlers, in order, and the first that takes the construct wins.</summary>
internal sealed class XQueryParserExtension
    : IExpressionParserExtension,
        IRejectsNamespaceAxis,
        IReadsProcessingInstructionStart,
        IDecodesStringLiterals,
        IAcceptsAnnotations,
        ITypesQuantifiedBindings
{
    private readonly IReadOnlyList<IExprSingleHandler> _exprSingleHandlers;
    private readonly IReadOnlyList<IPrimaryExpressionHandler> _primaryHandlers;
    private readonly bool _rejectsNamespaceAxis;
    private readonly bool _readsProcessingInstructionStart;

    /// <summary>Initializes a new instance of the <see cref="XQueryParserExtension"/> class.</summary>
    /// <param name="level">The language level; handlers of a later level are not asked.</param>
    /// <param name="schemaResolver">The resolver of the host when it opted in to schema awareness, so that a validate expression is parsed rather than rejected; only the main module of such a host passes one.</param>
    public XQueryParserExtension(XQueryVersion level, BoundSchemaResolver? schemaResolver = null)
    {
        SchemaResolver = schemaResolver;
        _exprSingleHandlers = XQueryExtensions.ExprSingleHandlers.For(level);
        _primaryHandlers = XQueryExtensions.PrimaryExpressionHandlers.For(level);

        // The namespace axis is optional in XQuery; it is supported from 4.0 on and earlier levels keep rejecting it.
        _rejectsNamespaceAxis = level < XQueryVersion.V40;
        _readsProcessingInstructionStart = level >= XQueryVersion.V40;
    }

    /// <summary>Gets the resolver of the main module, which holds the schema documents of its <c>import schema</c> declarations; <see langword="null"/> when the parse is not schema aware.</summary>
    public BoundSchemaResolver? SchemaResolver { get; }

    /// <inheritdoc/>
    public bool ReadsProcessingInstructionStart => _readsProcessingInstructionStart;

    /// <inheritdoc/>
    public bool RejectsNamespaceAxis => _rejectsNamespaceAxis;

    /// <inheritdoc/>
    public string DecodeStringLiteral(ReadOnlySpan<char> literal, int offset) =>
        XQueryStringLiterals.Decode(literal, offset);

    /// <inheritdoc/>
    public string DecodeBracedUri(ReadOnlySpan<char> content, int offset) =>
        XQueryStringLiterals.DecodeReferences(content, offset);

    /// <inheritdoc/>
    public bool TryParseExprSingle(ref ExpressionParser parser, out Expression? expression)
    {
        foreach (var handler in _exprSingleHandlers)
        {
            if (handler.TryParse(ref parser, out expression))
            {
                return true;
            }
        }

        expression = null;
        return false;
    }

    /// <inheritdoc/>
    public bool TryParsePrimary(ref ExpressionParser parser, out Expression? expression)
    {
        foreach (var handler in _primaryHandlers)
        {
            if (handler.TryParse(ref parser, out expression))
            {
                return true;
            }
        }

        expression = null;
        return false;
    }
}
