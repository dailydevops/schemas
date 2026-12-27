namespace NetEvolve.Schemas.Schematron;

using System;

/// <summary>
/// Immutable options of the Schematron compile entry point. The only switch today is the opt-in for <c>xsl:evaluate</c> (XSLT 3.0
/// section 10.4, issue #22): the expression text of that instruction is data-driven input, so it is off by default.
/// </summary>
public sealed class SchematronCompileOptions
{
    /// <summary>The default for <see cref="MaxDynamicExpressionLength"/>, 4096 characters.</summary>
    public const int DefaultMaxDynamicExpressionLength = 4096;

    /// <summary>The highest allowed <see cref="MaxDynamicExpressionLength"/>, one million characters.</summary>
    public const int MaxDynamicExpressionLengthCeiling = 1_000_000;

    /// <summary>The default for <see cref="MaxCompiledExpressionCache"/>, 64 entries.</summary>
    public const int DefaultMaxCompiledExpressionCache = 64;

    /// <summary>The highest allowed <see cref="MaxCompiledExpressionCache"/>, 100000 entries.</summary>
    public const int MaxCompiledExpressionCacheCeiling = 100_000;

    /// <summary>Initializes a new instance of the <see cref="SchematronCompileOptions"/> class.</summary>
    /// <param name="allowDynamicEvaluation"><see langword="true"/> to compile <c>xsl:evaluate</c> at run time; <see langword="false"/> to fail the build for it.</param>
    /// <param name="maxDynamicExpressionLength">The longest expression text in characters that <c>xsl:evaluate</c> compiles, 1 to <see cref="MaxDynamicExpressionLengthCeiling"/>.</param>
    /// <param name="maxCompiledExpressionCache">The most compiled expressions that one validator keeps, 1 to <see cref="MaxCompiledExpressionCacheCeiling"/>; the least recently used entry is dropped first.</param>
    /// <exception cref="ArgumentOutOfRangeException">A limit is outside its range.</exception>
    public SchematronCompileOptions(
        bool allowDynamicEvaluation = false,
        int maxDynamicExpressionLength = DefaultMaxDynamicExpressionLength,
        int maxCompiledExpressionCache = DefaultMaxCompiledExpressionCache
    )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDynamicExpressionLength, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxDynamicExpressionLength, MaxDynamicExpressionLengthCeiling);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCompiledExpressionCache, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxCompiledExpressionCache, MaxCompiledExpressionCacheCeiling);

        AllowDynamicEvaluation = allowDynamicEvaluation;
        MaxDynamicExpressionLength = maxDynamicExpressionLength;
        MaxCompiledExpressionCache = maxCompiledExpressionCache;
    }

    /// <summary>Gets the default options: dynamic evaluation off, 4096 characters, 64 cached expressions.</summary>
    public static SchematronCompileOptions Default { get; } = new();

    /// <summary>Gets a value indicating whether <c>xsl:evaluate</c> is compiled at run time. When <see langword="false"/>, a schema that uses it fails the build with the message that dynamic evaluation is disabled.</summary>
    public bool AllowDynamicEvaluation { get; }

    /// <summary>Gets the longest expression text in characters that <c>xsl:evaluate</c> compiles.</summary>
    public int MaxDynamicExpressionLength { get; }

    /// <summary>Gets how a <c>streamable="yes"</c> construct is compiled; <see cref="SchematronStreamingMode.Fallback"/> by default.</summary>
    public SchematronStreamingMode Streaming { get; init; } = SchematronStreamingMode.Fallback;

    /// <summary>Gets the most compiled expressions that one validator keeps for <c>xsl:evaluate</c>.</summary>
    public int MaxCompiledExpressionCache { get; }
}
