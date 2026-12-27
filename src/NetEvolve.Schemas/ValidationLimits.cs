namespace NetEvolve.Schemas;

/// <summary>Immutable validation limits. Every limit is finite; only <see cref="MaxDepth"/>, <see cref="MaxEntityDepth"/>, <see cref="MaxInputSize"/>, and <see cref="MaxResourceSize"/> are bounded by a ceiling.</summary>
/// <remarks>The other six limits (<see cref="MaxIssues"/>, <see cref="MaxAttributesPerElement"/>, <see cref="MaxEntityExpansion"/>, <see cref="MaxExternalResources"/>, <see cref="MaxArchiveCompressionRatio"/>, <see cref="MaxArchiveEntries"/>) accept any value from one up to the maximum of their type. The defaults are the approved moderate values; they are provisional until benchmarked (see the validation limits design).</remarks>
public sealed class ValidationLimits
{
    /// <summary>The highest allowed <see cref="MaxDepth"/>.</summary>
    public const int MaxDepthCeiling = 10_000;

    /// <summary>The highest allowed <see cref="MaxEntityDepth"/>.</summary>
    public const int MaxEntityDepthCeiling = 1_000;

    /// <summary>The highest allowed <see cref="MaxInputSize"/>: 1 TiB, so documents above <see cref="int.MaxValue"/> bytes can be validated.</summary>
    public const long MaxInputSizeCeiling = 1L << 40;

    /// <summary>The highest allowed <see cref="MaxResourceSize"/>.</summary>
    public const long MaxResourceSizeCeiling = 2_000_000_000;

    /// <summary>The highest allowed <see cref="MaxPatternLength"/>: four times the default.</summary>
    public const int MaxPatternLengthCeiling = 16_384;

    private ValidationLimits(
        int maxIssues,
        long maxInputSize,
        int maxDepth,
        int maxAttributesPerElement,
        long maxEntityExpansion,
        int maxEntityDepth,
        int maxExternalResources,
        long maxResourceSize,
        int maxPatternLength,
        int maxArchiveCompressionRatio,
        int maxArchiveEntries
    )
    {
        MaxIssues = maxIssues;
        MaxInputSize = maxInputSize;
        MaxDepth = maxDepth;
        MaxAttributesPerElement = maxAttributesPerElement;
        MaxEntityExpansion = maxEntityExpansion;
        MaxEntityDepth = maxEntityDepth;
        MaxExternalResources = maxExternalResources;
        MaxResourceSize = maxResourceSize;
        MaxPatternLength = maxPatternLength;
        MaxArchiveCompressionRatio = maxArchiveCompressionRatio;
        MaxArchiveEntries = maxArchiveEntries;
    }

    /// <summary>Gets the default limits.</summary>
    public static ValidationLimits Default { get; } =
        new(1_000, 64L * 1024 * 1024, 256, 1_024, 10_000_000, 16, 16, 16L * 1024 * 1024, 4_096, 100, 10_000);

    /// <summary>Gets the maximum number of issues kept in a result.</summary>
    public int MaxIssues { get; }

    /// <summary>Gets the maximum input size in bytes for byte and stream input, in characters for char input.</summary>
    public long MaxInputSize { get; }

    /// <summary>Gets the maximum element nesting depth.</summary>
    public int MaxDepth { get; }

    /// <summary>Gets the maximum number of attributes per element.</summary>
    public int MaxAttributesPerElement { get; }

    /// <summary>Gets the maximum number of characters produced by entity expansion.</summary>
    public long MaxEntityExpansion { get; }

    /// <summary>Gets the maximum nesting depth of entity references.</summary>
    public int MaxEntityDepth { get; }

    /// <summary>Gets the maximum number of external resources per validation or compilation.</summary>
    public int MaxExternalResources { get; }

    /// <summary>Gets the maximum size in bytes of one resolved resource.</summary>
    public long MaxResourceSize { get; }

    /// <summary>Gets the maximum length of one <c>pattern</c> facet value in UTF-16 code units; the default is 4,096.</summary>
    public int MaxPatternLength { get; }

    /// <summary>Gets the maximum ratio of inflated to compressed size of an archive entry above 1 MiB; the default is 100.</summary>
    public int MaxArchiveCompressionRatio { get; }

    /// <summary>Gets the maximum number of entries of an archive; the default is 10,000.</summary>
    public int MaxArchiveEntries { get; }

    /// <summary>Returns a copy with another <see cref="MaxIssues"/>.</summary>
    /// <param name="value">The new value.</param>
    /// <returns>The new limits.</returns>
    public ValidationLimits WithMaxIssues(int value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);

        return new(
            value,
            MaxInputSize,
            MaxDepth,
            MaxAttributesPerElement,
            MaxEntityExpansion,
            MaxEntityDepth,
            MaxExternalResources,
            MaxResourceSize,
            MaxPatternLength,
            MaxArchiveCompressionRatio,
            MaxArchiveEntries
        );
    }

    /// <summary>Returns a copy with another <see cref="MaxInputSize"/>.</summary>
    /// <param name="value">The new value.</param>
    /// <returns>The new limits.</returns>
    public ValidationLimits WithMaxInputSize(long value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxInputSizeCeiling);

        return new(
            MaxIssues,
            value,
            MaxDepth,
            MaxAttributesPerElement,
            MaxEntityExpansion,
            MaxEntityDepth,
            MaxExternalResources,
            MaxResourceSize,
            MaxPatternLength,
            MaxArchiveCompressionRatio,
            MaxArchiveEntries
        );
    }

    /// <summary>Returns a copy with another <see cref="MaxDepth"/>.</summary>
    /// <param name="value">The new value.</param>
    /// <returns>The new limits.</returns>
    public ValidationLimits WithMaxDepth(int value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxDepthCeiling);

        return new(
            MaxIssues,
            MaxInputSize,
            value,
            MaxAttributesPerElement,
            MaxEntityExpansion,
            MaxEntityDepth,
            MaxExternalResources,
            MaxResourceSize,
            MaxPatternLength,
            MaxArchiveCompressionRatio,
            MaxArchiveEntries
        );
    }

    /// <summary>Returns a copy with another <see cref="MaxAttributesPerElement"/>.</summary>
    /// <param name="value">The new value.</param>
    /// <returns>The new limits.</returns>
    public ValidationLimits WithMaxAttributesPerElement(int value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);

        return new(
            MaxIssues,
            MaxInputSize,
            MaxDepth,
            value,
            MaxEntityExpansion,
            MaxEntityDepth,
            MaxExternalResources,
            MaxResourceSize,
            MaxPatternLength,
            MaxArchiveCompressionRatio,
            MaxArchiveEntries
        );
    }

    /// <summary>Returns a copy with another <see cref="MaxEntityExpansion"/>.</summary>
    /// <param name="value">The new value.</param>
    /// <returns>The new limits.</returns>
    public ValidationLimits WithMaxEntityExpansion(long value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);

        return new(
            MaxIssues,
            MaxInputSize,
            MaxDepth,
            MaxAttributesPerElement,
            value,
            MaxEntityDepth,
            MaxExternalResources,
            MaxResourceSize,
            MaxPatternLength,
            MaxArchiveCompressionRatio,
            MaxArchiveEntries
        );
    }

    /// <summary>Returns a copy with another <see cref="MaxEntityDepth"/>.</summary>
    /// <param name="value">The new value.</param>
    /// <returns>The new limits.</returns>
    public ValidationLimits WithMaxEntityDepth(int value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxEntityDepthCeiling);

        return new(
            MaxIssues,
            MaxInputSize,
            MaxDepth,
            MaxAttributesPerElement,
            MaxEntityExpansion,
            value,
            MaxExternalResources,
            MaxResourceSize,
            MaxPatternLength,
            MaxArchiveCompressionRatio,
            MaxArchiveEntries
        );
    }

    /// <summary>Returns a copy with another <see cref="MaxExternalResources"/>.</summary>
    /// <param name="value">The new value.</param>
    /// <returns>The new limits.</returns>
    public ValidationLimits WithMaxExternalResources(int value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);

        return new(
            MaxIssues,
            MaxInputSize,
            MaxDepth,
            MaxAttributesPerElement,
            MaxEntityExpansion,
            MaxEntityDepth,
            value,
            MaxResourceSize,
            MaxPatternLength,
            MaxArchiveCompressionRatio,
            MaxArchiveEntries
        );
    }

    /// <summary>Returns a copy with another <see cref="MaxResourceSize"/>.</summary>
    /// <param name="value">The new value.</param>
    /// <returns>The new limits.</returns>
    public ValidationLimits WithMaxResourceSize(long value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxResourceSizeCeiling);

        return new(
            MaxIssues,
            MaxInputSize,
            MaxDepth,
            MaxAttributesPerElement,
            MaxEntityExpansion,
            MaxEntityDepth,
            MaxExternalResources,
            value,
            MaxPatternLength,
            MaxArchiveCompressionRatio,
            MaxArchiveEntries
        );
    }

    /// <summary>Returns a copy with another <see cref="MaxPatternLength"/>.</summary>
    /// <param name="value">The new value, from one to <see cref="MaxPatternLengthCeiling"/>.</param>
    /// <returns>The new limits.</returns>
    public ValidationLimits WithMaxPatternLength(int value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxPatternLengthCeiling);

        return new(
            MaxIssues,
            MaxInputSize,
            MaxDepth,
            MaxAttributesPerElement,
            MaxEntityExpansion,
            MaxEntityDepth,
            MaxExternalResources,
            MaxResourceSize,
            value,
            MaxArchiveCompressionRatio,
            MaxArchiveEntries
        );
    }

    /// <summary>Returns a copy with another <see cref="MaxArchiveCompressionRatio"/>.</summary>
    /// <param name="value">The new value.</param>
    /// <returns>The new limits.</returns>
    public ValidationLimits WithMaxArchiveCompressionRatio(int value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);

        return new(
            MaxIssues,
            MaxInputSize,
            MaxDepth,
            MaxAttributesPerElement,
            MaxEntityExpansion,
            MaxEntityDepth,
            MaxExternalResources,
            MaxResourceSize,
            MaxPatternLength,
            value,
            MaxArchiveEntries
        );
    }

    /// <summary>Returns a copy with another <see cref="MaxArchiveEntries"/>.</summary>
    /// <param name="value">The new value.</param>
    /// <returns>The new limits.</returns>
    public ValidationLimits WithMaxArchiveEntries(int value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);

        return new(
            MaxIssues,
            MaxInputSize,
            MaxDepth,
            MaxAttributesPerElement,
            MaxEntityExpansion,
            MaxEntityDepth,
            MaxExternalResources,
            MaxResourceSize,
            MaxPatternLength,
            MaxArchiveCompressionRatio,
            value
        );
    }
}
