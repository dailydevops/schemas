namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

using System;

/// <summary>A rule for the streaming evaluator: a context pattern and an optional test.</summary>
internal sealed class StxRule
{
    internal StxRule(StxPattern context, StxExpression? test = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        Context = context;
        Test = test;
    }

    /// <summary>Gets the context pattern.</summary>
    internal StxPattern Context { get; }

    /// <summary>Gets the test evaluated on each matched node, or <see langword="null"/> when the rule only selects.</summary>
    internal StxExpression? Test { get; }
}
