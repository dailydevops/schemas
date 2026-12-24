namespace NetEvolve.Schemas.XQuery.Unsupported;

using System;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>
/// The feature file of the rejection of the validate expression (XQuery 1.0, section 3.15; decision D5 of #2292): the engine has no schema
/// validation feature, so <c>validate { E }</c>, <c>validate lax { E }</c>, <c>validate strict { E }</c>, and <c>validate type T { E }</c> are the static error XQST0075.
/// </summary>
/// <remarks>
/// <c>validate</c> is a keyword only when the optional mode or type and a brace follow it, so a name test called <c>validate</c> keeps its meaning.
/// The handler decides on a copy of the parser and consumes nothing when it declines. The error is raised without reading the operand, because no
/// operand makes the expression valid.
/// </remarks>
internal static class ValidateRejectionRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() =>
        XQueryExtensions.PrimaryExpressionHandlers.Stage(static builder => builder.Add(new ValidateHandler()));
#pragma warning restore CA2255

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
                if (probe.Current.Kind is not (XPathTokenKind.Name or XPathTokenKind.QName))
                {
                    return false;
                }

                probe.ResumeAt(probe.Current.Span.End);
            }

            var brace = probe.Current;
            if (!IsBrace(ref probe, brace))
            {
                return false;
            }

            throw XQueryErrors.CreateException(
                "XQST0075",
                "This processor does not support the validation feature, so a validate expression is not allowed.",
                token.Span.Offset,
                brace.Span.End - token.Span.Offset
            );
        }

        private static bool IsBrace(ref ExpressionParser parser, XPathToken token) =>
            token.Span.Length == 1 && token.Span.Offset < parser.Text.Length && parser.Text[token.Span.Offset] == '{';

        private static bool IsWord(ref ExpressionParser parser, XPathToken token, string word) =>
            token.Kind is XPathTokenKind.Name or XPathTokenKind.Return
            && parser.TextOf(token).SequenceEqual(word.AsSpan());
    }
}
