namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// A query binding over <see cref="MiniQuery"/>: it resolves each <c>$name</c> against the visible names of the compile scope the
/// way a real binding does (the last non-empty entry of a name wins), records the compile scope of every expression, and reports the
/// slots an expression reads.
/// </summary>
internal sealed class MiniBinding : IQueryBinding, ICollationBinding
{
    internal List<(string Text, QueryStaticScope Scope)> Compiled { get; } = [];

    internal MiniRun? LastRun { get; private set; }

    public string Name { get; init; } = "mini";

    public bool AllowsXsltInstructions => true;

    public bool TryCompile(
        string text,
        QueryExpressionKind kind,
        QueryStaticScope scope,
        out QueryExpression expression,
        out SchematronProblem problem
    )
    {
        var source = text.ToString();
        Compiled.Add((source, scope));
        expression = null!;
        if (
            MiniQuery.TryParse(
                source,
                name => Resolve(scope, name),
                prefix => Prefix(scope, prefix),
                out var node,
                out var error
            )
        )
        {
            var slots = new List<int>();
            node.Collect(slots);
            expression = new MiniExpression(source, node, scope.DeclaredType, [.. slots]);
            problem = default;
            return true;
        }

        problem = error.StartsWith("VAR:", StringComparison.Ordinal)
            ? new SchematronProblem(
                SchematronDiagnosticCodes.VariableUndefined,
                $"The variable ${error.Substring(4)} is not in scope.",
                default,
                "XPST0008"
            )
            : new SchematronProblem(
                SchematronDiagnosticCodes.ExpressionInvalid,
                error,
                default,
                error.StartsWith("PREFIX:", StringComparison.Ordinal) ? "XPST0081" : "XPST0003"
            );
        return false;
    }

    /// <summary>Knows the case-blind collation of the tests besides the codepoint collation.</summary>
    public XPathCollation? DefaultCollationOf(QueryStaticScope scope)
    {
        foreach (
            var token in (scope.DefaultCollation ?? string.Empty).Split([' '], StringSplitOptions.RemoveEmptyEntries)
        )
        {
            if (string.Equals(token, CaseBlindCollation.UriText, StringComparison.Ordinal))
            {
                return new CaseBlindCollation();
            }

            if (XPathStaticContext.Default.TryGetCollation(token, out var known))
            {
                return known;
            }
        }

        return null;
    }

    public IQueryRun BeginRun(QueryResources resources, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        LastRun = new MiniRun();
        return LastRun;
    }

    internal static int Resolve(QueryStaticScope scope, string name)
    {
        for (var slot = scope.VariableNames.Count - 1; slot >= 0; slot--)
        {
            if (string.Equals(scope.VariableNames[slot], name, StringComparison.Ordinal))
            {
                return slot;
            }
        }

        return -1;
    }

    private static string? Prefix(QueryStaticScope scope, string prefix)
    {
        for (var i = scope.Namespaces.Count - 1; i >= 0; i--)
        {
            if (string.Equals(scope.Namespaces[i].Prefix, prefix, StringComparison.Ordinal))
            {
                return scope.Namespaces[i].NamespaceName;
            }
        }

        return prefix switch
        {
            "f" => FunctionTree.Functions,
            "xs" => FunctionTree.XmlSchema,
            _ => null,
        };
    }
}
