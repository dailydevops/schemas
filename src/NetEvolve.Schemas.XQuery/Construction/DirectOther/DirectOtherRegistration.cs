namespace NetEvolve.Schemas.XQuery.Construction.DirectOther;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>
/// The feature file of the direct comment and processing instruction constructors: its module initializer stages the primary expression handler
/// and the lowering. A CDATA section is only content of a direct element, so the element scanner reads it.
/// </summary>
internal static class DirectOtherRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage()
    {
        XQueryExtensions.PrimaryExpressionHandlers.Stage(static builder => builder.Add(new DirectOtherHandler()));
        XQueryExtensions.Lowerings.Stage(static builder => builder.Add(DirectOtherLowering.Register));
    }
#pragma warning restore CA2255

    private sealed class DirectOtherHandler : IPrimaryExpressionHandler
    {
        public bool TryParse(ref ExpressionParser parser, out Expression? expression)
        {
            expression = null;
            var text = parser.Text;
            var position = parser.Current.Span.Offset;
            if (
                position >= text.Length
                || text[position] != '<'
                || !DirectOtherScanner.StartsConstructor(text, position)
            )
            {
                return false;
            }

            expression = DirectOtherScanner.Read(text, ref position);
            parser.ResumeAt(position, afterOperand: true);
            return true;
        }
    }
}
