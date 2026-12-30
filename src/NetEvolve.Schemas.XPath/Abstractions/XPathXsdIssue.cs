namespace NetEvolve.Schemas.XPath.Abstractions;

/// <summary>One invalidity of an <see cref="XPathXsdOutcome"/>.</summary>
internal sealed class XPathXsdIssue
{
    /// <summary>Initializes a new instance of the <see cref="XPathXsdIssue"/> class.</summary>
    /// <param name="message">The message.</param>
    /// <param name="rule">The rule of the XSD specification, <see langword="null"/> when it is not known.</param>
    /// <param name="systemId">The system identifier of the location, <see langword="null"/> when it is not known.</param>
    /// <param name="line">The line, 0 when it is not known.</param>
    /// <param name="column">The column, 0 when it is not known.</param>
    internal XPathXsdIssue(string message, string? rule, string? systemId, int line, int column)
    {
        Message = message;
        Rule = rule;
        SystemId = systemId;
        Line = line;
        Column = column;
    }

    /// <summary>Gets the message.</summary>
    internal string Message { get; }

    /// <summary>Gets the rule of the XSD specification, <see langword="null"/> when it is not known.</summary>
    internal string? Rule { get; }

    /// <summary>Gets the system identifier of the location, <see langword="null"/> when it is not known.</summary>
    internal string? SystemId { get; }

    /// <summary>Gets the line, 0 when it is not known.</summary>
    internal int Line { get; }

    /// <summary>Gets the column, 0 when it is not known.</summary>
    internal int Column { get; }
}
