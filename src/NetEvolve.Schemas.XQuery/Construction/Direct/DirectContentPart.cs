namespace NetEvolve.Schemas.XQuery.Construction.Direct;

using NetEvolve.Schemas.XPath.Compilation;

/// <summary>A lowered piece of content or of an attribute value: text, an enclosed expression, or a nested element that the parent emits inline.</summary>
internal sealed class DirectContentPart
{
    private DirectContentPart(string? text, ExecutableNode? enclosed, DirectElementNode? element)
    {
        Text = text;
        Enclosed = enclosed;
        Element = element;
    }

    /// <summary>Gets the literal text, or <see langword="null"/>.</summary>
    public string? Text { get; }

    /// <summary>Gets the enclosed expression, or <see langword="null"/>.</summary>
    public ExecutableNode? Enclosed { get; }

    /// <summary>Gets the nested element, or <see langword="null"/>.</summary>
    public DirectElementNode? Element { get; }

    /// <summary>Creates a part of literal text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The part.</returns>
    public static DirectContentPart FromText(string text) => new(text, null, null);

    /// <summary>Creates a part of an enclosed expression.</summary>
    /// <param name="node">The expression.</param>
    /// <returns>The part.</returns>
    public static DirectContentPart FromEnclosed(ExecutableNode node) => new(null, node, null);

    /// <summary>Creates a part of a nested element.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The part.</returns>
    public static DirectContentPart FromElement(DirectElementNode element) => new(null, null, element);
}
