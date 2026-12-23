namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

/// <summary>One step of a path pattern.</summary>
internal sealed class StxPatternStep
{
    internal StxPatternStep(
        bool afterDescendantSeparator,
        bool isAttribute,
        StxNodeTest test,
        StxExpression? predicate = null
    )
    {
        AfterDescendantSeparator = afterDescendantSeparator;
        IsAttribute = isAttribute;
        Test = test;
        Predicate = predicate;
    }

    /// <summary>Gets a value indicating whether the step follows <c>//</c> (any depth) instead of <c>/</c> or nothing (direct child).</summary>
    internal bool AfterDescendantSeparator { get; }

    /// <summary>Gets a value indicating whether the step has the <c>@</c> axis.</summary>
    internal bool IsAttribute { get; }

    /// <summary>Gets the node test.</summary>
    internal StxNodeTest Test { get; }

    /// <summary>Gets the position-free predicate of the step, or <see langword="null"/> for none. It reads the attributes of the step node, or the value of an attribute node.</summary>
    internal StxExpression? Predicate { get; }
}
