namespace NetEvolve.Schemas.XPath.Functions.ElementMaps;

/// <summary>The entry of a conversion plan for an element name.</summary>
internal sealed class ElementPlan(ElementLayout layout, string? child, ScalarType? type)
{
    /// <summary>Gets the layout.</summary>
    internal ElementLayout Layout { get; } = layout;

    /// <summary>Gets the name of the children of a list layout.</summary>
    internal string? Child { get; } = child;

    /// <summary>Gets the type of the content of a simple layout.</summary>
    internal ScalarType? Type { get; } = type;
}
