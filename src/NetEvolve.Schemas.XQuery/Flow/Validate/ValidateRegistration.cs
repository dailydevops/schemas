namespace NetEvolve.Schemas.XQuery.Flow.Validate;

using System;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The feature file of the validate expression (XQuery 1.0, section 3.15; decisions D5 of #2292 and #3521): <c>validate { E }</c>, <c>validate lax { E }</c>,
/// <c>validate strict { E }</c>, and <c>validate type T { E }</c>. The expression is parsed only for a host that opted in to schema awareness with a schema
/// resolver, and only in its main module; everywhere else it is the static error XQST0075, as it is in every library module.
/// </summary>
/// <remarks>
/// <c>validate</c> is a keyword only when the optional mode or type and a brace follow it, so a name test called <c>validate</c> keeps its meaning.
/// The handler decides on a copy of the parser and consumes nothing when it declines. Without the opt-in the error is raised without reading the
/// operand, because no operand makes the expression valid.
/// </remarks>
internal static class ValidateRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage()
    {
        XQueryExtensions.PrimaryExpressionHandlers.Stage(static builder => builder.Add(new ValidateHandler()));
        XQueryExtensions.Lowerings.Stage(static builder => builder.Add(Register));
    }
#pragma warning restore CA2255

    private static void Register(LoweringRegistry registry) =>
        registry.Register<ValidateExpression>(static (node, context) => Lower(node, context));

    private static ValidateNode Lower(ValidateExpression node, LoweringContext context)
    {
        XPathQName? type = null;
        if (node.TypeName is { } name)
        {
            type = Expand(name, context);
        }

        return new ValidateNode(node.Mode, type, context.Lower(node.Operand), node.Location, node.Imports);
    }

    // The name of a type without a prefix is in the default element namespace, or in none (XQuery 1.0, section 3.15).
    private static XPathQName Expand(QualifiedName name, LoweringContext context)
    {
        if (name.NamespaceUri is not null)
        {
            return new XPathQName(name.NamespaceUri, name.LocalName);
        }

        if (name.Prefix is null)
        {
            return new XPathQName(context.StaticContext.DefaultElementNamespace ?? string.Empty, name.LocalName);
        }

        return context.StaticContext.TryResolveNamespace(name.Prefix, out var namespaceUri)
            ? new XPathQName(namespaceUri!, name.LocalName)
            : throw XPathErrors.Exception(XPathErrorCodes.XPST0081, name.Location.Offset, name.Location.Length);
    }

    private sealed class ValidateHandler : IPrimaryExpressionHandler
    {
        public bool TryParse(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            var token = parser.Current;
            if (!IsWord(ref parser, token, "validate"))
            {
                return false;
            }

            var probe = parser;
            probe.ResumeAt(token.Span.End);
            var next = probe.Current;
            if (IsWord(ref probe, next, "lax") || IsWord(ref probe, next, "strict"))
            {
                probe.ResumeAt(next.Span.End);
            }
            else if (IsWord(ref probe, next, "type"))
            {
                probe.ResumeAt(next.Span.End);
                if (
                    probe.Current.Kind is not (XPathTokenKind.Name or XPathTokenKind.QName or XPathTokenKind.BracedName)
                )
                {
                    return false;
                }

                probe.ResumeAt(probe.Current.Span.End);
            }

            var brace = probe.Current;
            if (!IsBrace(ref probe, brace, '{'))
            {
                return false;
            }

            // The setting belongs to this parse; a parse without it (a library module, a module loaded at run time) keeps the rejection.
            if (parser.HostExtension is not XQueryParserExtension { SchemaResolver: { } schemas })
            {
                throw XQueryErrors.CreateException(
                    "XQST0075",
                    "This processor does not support the validation feature, so a validate expression is not allowed.",
                    token.Span.Offset,
                    brace.Span.End - token.Span.Offset
                );
            }

            parser.ResumeAt(token.Span.End);
            var mode = ValidateMode.Strict;
            QualifiedName? typeName = null;
            var word = parser.Current;
            if (IsWord(ref parser, word, "lax"))
            {
                mode = ValidateMode.Lax;
                parser.ResumeAt(word.Span.End);
            }
            else if (IsWord(ref parser, word, "strict"))
            {
                parser.ResumeAt(word.Span.End);
            }
            else if (IsWord(ref parser, word, "type"))
            {
                mode = ValidateMode.ByType;
                parser.ResumeAt(word.Span.End);
                typeName = parser.ParseVariableNameHost();
            }

            var open = parser.Current.Span.Offset;
            parser.ResumeAt(open + 1);
            var operand = EnclosedExpressions.Parse(ref parser, open);
            if (!IsBrace(ref parser, parser.Current, '}'))
            {
                throw parser.Failure();
            }

            parser.ResumeAt(parser.Current.Span.Offset + 1, afterOperand: true);
            expression = new ValidateExpression(
                parser.SpanFrom(token.Span.Offset),
                mode,
                typeName,
                operand,
                schemas.Documents
            );
            return true;
        }

        private static bool IsBrace(ref ExpressionParser parser, XPathToken token, char brace) =>
            token.Span.Length == 1 && token.Span.Offset < parser.Text.Length && parser.Text[token.Span.Offset] == brace;

        private static bool IsWord(ref ExpressionParser parser, XPathToken token, string word) =>
            parser.TextOf(token).SequenceEqual(word.AsSpan());
    }
}
