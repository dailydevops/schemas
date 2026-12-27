namespace NetEvolve.Schemas.XQuery.Construction.DirectOther;

using NetEvolve.Schemas.XPath.Compilation;

/// <summary>The lowering of the direct comment and processing instruction constructors. Their content is literal, so nothing is resolved.</summary>
internal static class DirectOtherLowering
{
    /// <summary>Registers the lowering of <see cref="DirectOtherExpression"/>.</summary>
    /// <param name="registry">The registry.</param>
    public static void Register(LoweringRegistry registry) =>
        registry.Register<DirectOtherExpression>(
            static (node, _) => new DirectOtherNode(node.Kind, node.Target, node.Content, node.Location)
        );
}
