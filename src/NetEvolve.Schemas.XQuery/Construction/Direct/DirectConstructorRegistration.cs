namespace NetEvolve.Schemas.XQuery.Construction.Direct;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Registration;

/// <summary>
/// The feature file of the direct constructors (XQuery 1.0, section 3.7.1): its module initializer stages the primary expression handler that reads
/// a direct element constructor, and the lowering.
/// </summary>
/// <remarks>The XPath lexer reads <c>&lt;</c> as an operator; at a position where a primary expression is expected, <c>&lt;</c> and a name start open a constructor.</remarks>
internal static class DirectConstructorRegistration
{
    // The library registers its feature groups through a module initializer, as the XPath package does for its function groups.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage()
    {
        XQueryExtensions.PrimaryExpressionHandlers.Stage(static builder => builder.Add(new DirectConstructorHandler()));
        XQueryExtensions.Lowerings.Stage(static builder => builder.Add(DirectConstructorLowering.Register));
    }
#pragma warning restore CA2255

    private sealed class DirectConstructorHandler : IPrimaryExpressionHandler
    {
        public bool TryParse(ref ExpressionParser parser, out Expression? expression) =>
            DirectConstructorScanner.TryScan(ref parser, out expression);
    }
}
