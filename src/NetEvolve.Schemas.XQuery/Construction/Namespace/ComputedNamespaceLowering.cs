#pragma warning disable CA1716 // Folder-mandated namespace (NE0002) collides with the VB keyword
namespace NetEvolve.Schemas.XQuery.Construction.Namespace;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;

/// <summary>The lowering of the computed namespace constructor. The prefix is an NCName and needs no resolution against the static context.</summary>
internal static class ComputedNamespaceLowering
{
    /// <summary>Registers the lowering of <see cref="ComputedNamespaceExpression"/>.</summary>
    /// <param name="registry">The registry.</param>
    public static void Register(LoweringRegistry registry) =>
        registry.Register<ComputedNamespaceExpression>(static (node, context) => Lower(node, context));

    private static ComputedNamespaceNode Lower(ComputedNamespaceExpression node, LoweringContext context) =>
        new(
            node.LiteralPrefix,
            node.PrefixExpression is { } prefix ? context.Lower(prefix) : null,
            context.Lower(node.Uri),
            node.Location,
            context.StaticContext.Version >= XPathVersion.V40
        );
}
