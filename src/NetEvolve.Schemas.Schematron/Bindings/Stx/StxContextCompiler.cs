namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// Compiles the rule contexts of a schema with the <c>stx</c> binding with <see cref="StxPatternParser"/> for the one <c>PatternMatcher</c>. It only compiles: a node of a
/// tree is never matched, because the instance is streamed (see <c>StxRun</c>).
/// </summary>
internal static class StxContextCompiler
{
    /// <summary>Compiles one rule context.</summary>
    /// <param name="pattern">The pattern text.</param>
    /// <param name="scope">The static scope.</param>
    /// <param name="compiled">The compiled pattern.</param>
    /// <param name="problem">The problem when the pattern is not streamable.</param>
    /// <returns>Whether the pattern compiled.</returns>
    internal static bool TryCompile(
        ReadOnlySpan<char> pattern,
        QueryStaticScope scope,
        out CompiledPattern compiled,
        out SchematronProblem problem
    )
    {
        ArgumentNullException.ThrowIfNull(scope);

        compiled = null!;
        if (
            !StxPatternParser.TryParse(
                pattern.ToString(),
                new DocumentLocation(scope.BaseUri, 1, 1),
                out var parsed,
                out problem
            )
        )
        {
            return false;
        }

        var namespaces = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var ns in scope.Namespaces)
        {
            namespaces[ns.Prefix] = ns.NamespaceName;
        }

        compiled = new StxCompiledPattern(new StxPattern(parsed.Alternatives, namespaces));
        return true;
    }
}
