namespace NetEvolve.Schemas.Schematron.Evaluation.Dispatch;

/// <summary>The patterns that can match a node and, per listed pattern, the indexes of its rules that can match it, ascending.</summary>
internal sealed class RuleCandidates
{
    /// <summary>Initializes a new instance of the <see cref="RuleCandidates"/> class.</summary>
    /// <param name="sets">The indexes of the patterns, ascending.</param>
    /// <param name="rules">Per entry of <paramref name="sets"/>, the rule indexes of that pattern.</param>
    internal RuleCandidates(int[] sets, int[][] rules)
    {
        Sets = sets;
        Rules = rules;
    }

    /// <summary>Gets the indexes of the patterns, ascending.</summary>
    internal int[] Sets { get; }

    /// <summary>Gets, per entry of <see cref="Sets"/>, the rule indexes of that pattern.</summary>
    internal int[][] Rules { get; }
}
