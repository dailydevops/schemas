namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

/// <summary>A node matched by a rule while streaming.</summary>
internal sealed class StxRuleHit
{
    internal StxRuleHit(
        int ruleIndex,
        StxNodeKind kind,
        string name,
        int line,
        int column,
        bool? testResult,
        int node = 0,
        string path = ""
    )
    {
        Path = path;
        RuleIndex = ruleIndex;
        Kind = kind;
        Name = name;
        Line = line;
        Column = column;
        TestResult = testResult;
        Node = node;
    }

    /// <summary>Gets the ordinal of the matched node in document order, shared by every hit of that node.</summary>
    internal int Node { get; }

    /// <summary>Gets the location path of the node in the form of the document path, or an empty string when it was not requested.</summary>
    internal string Path { get; }

    /// <summary>Gets the index of the matching rule.</summary>
    internal int RuleIndex { get; }

    /// <summary>Gets the kind of the matched node.</summary>
    internal StxNodeKind Kind { get; }

    /// <summary>Gets the lexical name of the node; empty for text, CDATA and comments.</summary>
    internal string Name { get; }

    /// <summary>Gets the line of the node, or 0 when the reader has no line information.</summary>
    internal int Line { get; }

    /// <summary>Gets the column of the node, or 0 when the reader has no line information.</summary>
    internal int Column { get; }

    /// <summary>Gets the effective boolean value of the rule test, or <see langword="null"/> when the rule has no test.</summary>
    internal bool? TestResult { get; }
}
