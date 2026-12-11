namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

using System;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>A compiled <c>stx</c> test: the streamable expression that the executor evaluates on a matched node.</summary>
internal sealed class StxQueryExpression : QueryExpression
{
    internal StxQueryExpression(StxExpression expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        Expression = expression;
    }

    /// <summary>Gets the expression.</summary>
    internal StxExpression Expression { get; }
}
