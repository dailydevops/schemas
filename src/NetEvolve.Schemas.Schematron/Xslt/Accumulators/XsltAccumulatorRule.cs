namespace NetEvolve.Schemas.Schematron.Xslt.Accumulators;

using NetEvolve.Arguments;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;

/// <summary>
/// One <c>xsl:accumulator-rule</c> (XSLT 3.0 section 18.2.3): the match pattern, the phase, and the new value as a <see langword="select"/>
/// expression or as a sequence constructor; both read the previous value as <c>$value</c>. Exactly one of <see cref="Use"/> and
/// <see cref="Body"/> is set.
/// </summary>
internal sealed class XsltAccumulatorRule
{
    internal XsltAccumulatorRule(
        CompiledPattern match,
        bool atEnd,
        QueryExpression? use,
        XsltBodyExecutable? body,
        bool capture = false
    )
    {
        ArgumentNullException.ThrowIfNull(match);

        Match = match;
        AtEnd = atEnd;
        Use = use;
        Body = body;
        Capture = capture;
    }

    /// <summary>Gets the match pattern.</summary>
    internal CompiledPattern Match { get; }

    /// <summary>Gets a value that says whether the rule fires after the descendants (<c>phase="end"</c>) and not before them.</summary>
    internal bool AtEnd { get; }

    /// <summary>Gets the <see langword="select"/> expression, or <see langword="null"/> when the value is the content.</summary>
    internal QueryExpression? Use { get; }

    /// <summary>Gets the sequence constructor, or <see langword="null"/> when there is a <see langword="select"/> expression.</summary>
    internal XsltBodyExecutable? Body { get; }

    /// <summary>
    /// Gets a value that says whether the rule is evaluated with a snapshot copy of a matched element (<c>capture="yes"</c> with
    /// <c>phase="end"</c>, XSLT 4.0); a node that is not an element is not copied.
    /// </summary>
    internal bool Capture { get; }
}
