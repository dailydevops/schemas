namespace NetEvolve.Schemas.Schematron.Evaluation.Patterns;

using System;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// The diagnostic channel of <c>xsl:message</c> for a run (#683): every message becomes an information issue at the location of the
/// instruction. The issue limit of the collector bounds the count and the frame bounds the length of the text; validity is unchanged.
/// </summary>
internal sealed class EvaluationMessages : IXsltMessageSink
{
    private readonly ValidationIssueCollector _collector;

    /// <summary>Initializes a new instance of the <see cref="EvaluationMessages"/> class.</summary>
    /// <param name="collector">Receives the issues.</param>
    internal EvaluationMessages(ValidationIssueCollector collector)
    {
        ArgumentNullException.ThrowIfNull(collector);

        _collector = collector;
    }

    /// <inheritdoc />
    public void Message(string text, DocumentLocation location) =>
        _collector.Add(
            new ValidationIssue(SchematronDiagnosticCodes.XsltMessage, IssueSeverity.Information, text, location)
        );
}
