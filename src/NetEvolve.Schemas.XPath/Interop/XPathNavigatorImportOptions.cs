namespace NetEvolve.Schemas.XPath.Interop;

using System;
using System.Xml.XPath;

/// <summary>The options of <see cref="XPathNavigatorInterop.Import"/>. The type is immutable; every <c>With</c> method returns a copy.</summary>
public sealed class XPathNavigatorImportOptions
{
    private XPathNavigatorImportOptions(ValidationLimits limits, int maxNodes, bool keepSourceMap)
    {
        Limits = limits;
        MaxNodes = maxNodes;
        KeepSourceMap = keepSourceMap;
    }

    /// <summary>Gets the default options: <see cref="ValidationLimits.Default"/>, 5,000,000 nodes, no source map.</summary>
    public static XPathNavigatorImportOptions Default { get; } = new(ValidationLimits.Default, 5_000_000, false);

    /// <summary>Gets the limits; the import applies <see cref="ValidationLimits.MaxDepth"/> to the element nesting.</summary>
    public ValidationLimits Limits { get; }

    /// <summary>Gets the highest number of nodes read from the source: documents, elements, attributes, namespace declarations, text, comments, and processing instructions.</summary>
    public int MaxNodes { get; }

    /// <summary>Gets a value indicating whether the import keeps a navigator per node, see <see cref="XPathNavigatorImport.TryGetSourceNavigator"/>.</summary>
    public bool KeepSourceMap { get; }

    /// <summary>Returns options with other limits.</summary>
    /// <param name="value">The limits.</param>
    /// <returns>The new options.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    public XPathNavigatorImportOptions WithLimits(ValidationLimits value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new(value, MaxNodes, KeepSourceMap);
    }

    /// <summary>Returns options with another node limit.</summary>
    /// <param name="value">The highest number of nodes.</param>
    /// <returns>The new options.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is zero or negative.</exception>
    public XPathNavigatorImportOptions WithMaxNodes(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
        return new(Limits, value, KeepSourceMap);
    }

    /// <summary>Returns options with the source map switched on or off.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The new options.</returns>
    public XPathNavigatorImportOptions WithKeepSourceMap(bool value) => new(Limits, MaxNodes, value);
}
