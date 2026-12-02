namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions;

using System;
using System.Threading;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>A binding that forwards to another one and counts the runs that begin.</summary>
internal sealed class CountingBinding : IQueryBinding
{
    private readonly IQueryBinding _inner;

    internal CountingBinding(IQueryBinding inner) => _inner = inner;

    internal int Runs { get; private set; }

    public string Name => _inner.Name;

    public bool AllowsXsltInstructions => _inner.AllowsXsltInstructions;

    public bool TryCompile(
        ReadOnlySpan<char> text,
        QueryExpressionKind kind,
        QueryStaticScope scope,
        out QueryExpression expression,
        out SchematronProblem problem
    ) => _inner.TryCompile(text, kind, scope, out expression, out problem);

    public IQueryRun BeginRun(QueryResources resources, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Runs++;
        return _inner.BeginRun(resources, cancellationToken);
    }
}
