namespace NetEvolve.Schemas.XPath.Compilation;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation.Optimization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// The compile entry for a host language: it runs the XPath compile pipeline (static typing when the context asks for it, lowering,
/// and optimization) on a syntax tree the host built, through a <see cref="LoweringRegistry"/> the host extended, and returns the
/// same result as the text entry. The language version gate of the public entry does not apply: a host that reaches this entry is
/// inside the assembly group.
/// </summary>
internal static class HostCompilation
{
    /// <summary>Compiles a host-built syntax tree without throwing for static errors.</summary>
    /// <param name="syntax">The syntax tree; it may hold host nodes that the registry lowers.</param>
    /// <param name="source">The source text, kept for diagnostics.</param>
    /// <param name="context">The static context.</param>
    /// <param name="registry">The lowerings, usually <see cref="XPathEngine.CreateRegistry"/> plus the host's own.</param>
    /// <param name="optimizations">The rewrites of the optimization stage; every rewrite by default.</param>
    /// <param name="references">Receives the host variable slots and the functions that the tree reads; <see langword="null"/> collects nothing.</param>
    /// <returns>The compiled expression, or the diagnostic.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static XPathCompileResult TryCompile(
        Expression syntax,
        string source,
        XPathStaticContext context,
        LoweringRegistry registry,
        XPathOptimizations optimizations = XPathOptimizations.All,
        ICollection<object>? references = null
    )
    {
        ArgumentNullException.ThrowIfNull(syntax);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(registry);

        return ExpressionCompiler.TryCompile(
            syntax,
            source,
            context,
            registry,
            out var compiled,
            out var diagnostic,
            context.HasRecursionDepth ? XPathLimits.Default.WithMaxRecursionDepth(context.MaxRecursionDepth) : null,
            optimizations,
            references
        )
            ? new XPathCompileResult(new XPathExpression(compiled!, context.UnboundedTemporal), default)
            : new XPathCompileResult(null, diagnostic);
    }
}
