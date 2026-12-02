namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Evaluate;

using System;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>The run-time state that one build shares between its <c>xsl:evaluate</c> instructions: the limits and the compile cache (issue #22).</summary>
internal sealed class DynamicEvaluationSettings
{
    internal DynamicEvaluationSettings(SchematronCompileOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        MaxExpressionLength = options.MaxDynamicExpressionLength;
        Cache = new DynamicExpressionCache<DynamicCompilation>(options.MaxCompiledExpressionCache);
    }

    internal int MaxExpressionLength { get; }

    internal DynamicExpressionCache<DynamicCompilation> Cache { get; }
}
