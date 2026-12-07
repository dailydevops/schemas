namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Evaluate;

using System;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// What the EXSLT Dynamic functions (<c>dyn:evaluate</c> and its relatives, #68) need at call time: the shared settings of the
/// build, which are <see langword="null"/> while the switch of <see cref="SchematronCompileOptions.AllowDynamicEvaluation"/> is off,
/// the binding that compiles the text, and the static scope of the schema (its namespace declarations). The run puts it into the
/// function host, because the function objects are shared by every build and hold none of it.
/// </summary>
internal sealed class DynamicFunctionHost
{
    internal DynamicFunctionHost(DynamicEvaluationSettings? settings, IQueryBinding binding, QueryStaticScope scope)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(scope);

        Settings = settings;
        Binding = binding;
        Scope = scope;
    }

    /// <summary>Gets the shared settings, or <see langword="null"/> when dynamic evaluation is disabled.</summary>
    internal DynamicEvaluationSettings? Settings { get; }

    /// <summary>Gets the binding that compiles the expression text.</summary>
    internal IQueryBinding Binding { get; }

    /// <summary>Gets the static scope of the schema.</summary>
    internal QueryStaticScope Scope { get; }

    /// <summary>Compiles an expression text once per build (cached, bounded).</summary>
    /// <param name="text">The expression text.</param>
    /// <returns>The compilation; its expression is <see langword="null"/> when the text does not compile.</returns>
    internal DynamicCompilation Compile(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return Settings!.Cache.GetOrAdd("dyn\u0001" + text, _ =>
            Binding.TryCompile(text.AsSpan(), QueryExpressionKind.Value, Scope, out var expression, out var found)
                ? new DynamicCompilation(expression, default)
                : new DynamicCompilation(null, found)
        );
    }
}
