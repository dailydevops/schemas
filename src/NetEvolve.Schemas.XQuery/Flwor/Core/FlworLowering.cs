namespace NetEvolve.Schemas.XQuery.Flwor.Core;

using NetEvolve.Schemas.XPath.Compilation;

/// <summary>
/// The lowering of the FLWOR expression. The first clause is lowered and the clauses after it are lowered through the compile context as an
/// expression of their own, so every clause is one level of the lowering and the recursion depth limit bounds the number of clauses, and with it
/// the depth of the evaluation, which recurses once per stage.
/// </summary>
internal static class FlworLowering
{
    /// <summary>Registers the lowering of <see cref="FlworExpression"/>.</summary>
    /// <param name="registry">The registry.</param>
    public static void Register(LoweringRegistry registry) =>
        registry.Register<FlworExpression>(static (node, context) => Lower(node, context));

    private static FlworStage Lower(FlworExpression node, LoweringContext context) =>
        node.First.Lower(
            context,
            () =>
                node.Rest() is { } rest
                    ? (FlworStage)context.Lower(rest)
                    : new ReturnStage(context.Lower(node.Return), node.Location),
            node.Preceding
        );
}
