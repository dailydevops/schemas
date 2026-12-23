namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// The binding <c>stx</c> (#69): a rule test compiles with the streamable subset of <see cref="StxExpressionParser"/>, and the instance is
/// streamed by <c>StxRun</c>, not read into a tree. Everything that needs the document model (a value, a node selection, a function item)
/// is a build error; there is no fallback to the tree.
/// </summary>
/// <remarks>The normative reference of the language is an open design question (#69), so no conformance suite runs against this binding.</remarks>
internal sealed class StxQueryBinding : IQueryBinding
{
    /// <summary>The name of the binding.</summary>
    internal const string BindingName = "stx";

    /// <inheritdoc />
    public string Name => BindingName;

    /// <inheritdoc />
    public bool AllowsXsltInstructions => false;

    /// <inheritdoc />
    public bool TryCompile(
        string text,
        QueryExpressionKind kind,
        QueryStaticScope scope,
        out QueryExpression expression,
        out SchematronProblem problem
    )
    {
        ArgumentNullException.ThrowIfNull(scope);

        expression = null!;
        var location = new DocumentLocation(scope.BaseUri, 1, 1);
        if (kind != QueryExpressionKind.Boolean)
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.ExpressionInvalid,
                $"The expression '{text.ToString()}' is not streamable: under the stx binding only a test can be evaluated, because the instance is not read into a tree.",
                location
            );
            return false;
        }

        var namespaces = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var ns in scope.Namespaces)
        {
            namespaces[ns.Prefix] = ns.NamespaceName;
        }

        if (!StxExpressionParser.TryParse(text.ToString(), location, namespaces, out var parsed, out problem))
        {
            return false;
        }

        expression = new StxQueryExpression(parsed);
        return true;
    }

    /// <inheritdoc />
    public IQueryRun BeginRun(QueryResources resources, CancellationToken cancellationToken) =>
        throw new NotSupportedException("The stx binding has no document model run: the instance is streamed.");
}
