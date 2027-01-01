namespace NetEvolve.Schemas.XPath.Evaluation.Lookup;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>The registration file of the lowering of the postfix and unary lookup operators (XPath 3.1, 3.11.3).</summary>
internal static class LookupLowerings
{
    /// <summary>Registers the lowerings of this folder.</summary>
    /// <param name="registry">The registry.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="registry"/> is <see langword="null"/>.</exception>
    /// <exception cref="System.InvalidOperationException">A node kind already has a lowering.</exception>
    public static void Register(LoweringRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);

        registry.Register<LookupExpression>(static (node, context) => Lower(node, context));
    }

    private static LookupNode Lower(LookupExpression node, LoweringContext context) =>
        new(
            node.Operand is null ? null : context.Lower(node.Operand),
            node.KeyKind,
            node.KeyName,
            node.Key is null ? null : context.Lower(node.Key),
            node.Location,
            context.StaticContext.Version >= XPathVersion.V40,
            context.StaticContext.Version >= XPathVersion.V40,
            context.StaticContext.Version >= XPathVersion.V40
        );
}
