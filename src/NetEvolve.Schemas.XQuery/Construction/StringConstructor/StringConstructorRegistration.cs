namespace NetEvolve.Schemas.XQuery.Construction.StringConstructor;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>
/// The feature file of the string constructor (XQuery 3.1, section 3.16): its module initializer stages the primary expression handler for level 3.1.
/// The lowering of the string template node of the XPath package evaluates the result, so the feature adds none.
/// </summary>
/// <remarks>
/// The XPath lexer hands the back-tick to the host from 3.1 on, as it does under 4.0 for string templates. XPath 3.1 itself does not read the
/// token, and the XPath 4.0 template, a single back-tick, is no constructor of XQuery 3.1: the handler takes <c>``[</c> only.
/// </remarks>
internal static class StringConstructorRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() =>
        XQueryExtensions.PrimaryExpressionHandlers.Stage(static builder =>
            builder.Add(new StringConstructorHandler(), since: XQueryVersion.V31)
        );
#pragma warning restore CA2255

    private sealed class StringConstructorHandler : IPrimaryExpressionHandler
    {
        public bool TryParse(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            var position = parser.Current.Span.Offset;
            if (
                parser.Current.Kind != XPathTokenKind.Backtick
                || !StringConstructorScanner.StartsConstructor(parser.Text, position)
            )
            {
                return false;
            }

            expression = StringConstructorScanner.Read(ref parser, ref position);
            parser.ResumeAt(position, afterOperand: true);
            return true;
        }
    }
}
