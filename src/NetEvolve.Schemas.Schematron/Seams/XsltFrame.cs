namespace NetEvolve.Schemas.Schematron.Seams;

using System.Threading;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// The execution frame of an XSLT instruction: the run, the focus that the iteration instructions set (design #150 EP-13), the
/// token that every iteration checks (EP-16), the diagnostic channel of <c>xsl:message</c>, and the problem channel of the
/// instructions themselves. The slots for current group, regex group, and mode are added by the evaluation package. Not thread-safe:
/// one frame per run.
/// </summary>
internal sealed class XsltFrame
{
    /// <summary>The default limit of the items that one <c>xsl:for-each</c> holds (design #150 EP-16).</summary>
    internal const int DefaultMaxSequenceLength = 1_000_000;

    /// <summary>The ceiling of the limit of the items that one <c>xsl:for-each</c> holds (design #150 EP-16).</summary>
    internal const int MaxSequenceLengthCeiling = 100_000_000;

    private int _maxSequenceLength = DefaultMaxSequenceLength;
    private int _maxMessageLength = XmlReaderLimits.Default.MaxTextNodeLength;
    private SchematronProblem _problem;
    private bool _hasProblem;

    internal XsltFrame(IQueryRun run, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(run);

        Run = run;
        CancellationToken = cancellationToken;
    }

    internal IQueryRun Run { get; }

    /// <summary>Gets the token that an iteration checks before it starts.</summary>
    internal CancellationToken CancellationToken { get; }

    /// <summary>Gets or sets the focus; the default focus has no item. An instruction that sets the focus restores the one it found.</summary>
    internal QueryFocus Focus { get; set; }

    /// <summary>Gets or sets the signal channel of the innermost running <c>xsl:iterate</c>, or <see langword="null"/> outside one.</summary>
    internal XsltIteration? Iteration { get; set; }

    /// <summary>Gets or sets the diagnostic channel of <c>xsl:message</c>; <see langword="null"/> drops the messages.</summary>
    internal IXsltMessageSink? Messages { get; set; }

    /// <summary>Gets or sets the channel of <c>xsl:result-document</c>; <see langword="null"/> where the instruction is not registered.</summary>
    internal IXsltResultDocuments? ResultDocuments { get; set; }

    /// <summary>Gets a value indicating whether <c>xsl:assert</c> is evaluated: only a run that holds the switch can enable it.</summary>
    internal bool AssertionsEnabled => Run is IXsltFunctionRun { XsltAssertions: true };

    /// <summary>Gets or sets the most items that one <c>xsl:for-each</c> holds; a larger sequence is the coded limit error.</summary>
    internal int MaxSequenceLength
    {
        get => _maxSequenceLength;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxSequenceLengthCeiling);

            _maxSequenceLength = value;
        }
    }

    /// <summary>Gets or sets the most characters of one <c>xsl:message</c>; a longer message is the coded limit error.</summary>
    internal int MaxMessageLength
    {
        get => _maxMessageLength;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 0);

            _maxMessageLength = value;
        }
    }

    /// <summary>Charges work units to the evaluation budget of the run; a run without a budget accepts every charge.</summary>
    /// <param name="units">The number of units.</param>
    /// <param name="location">The location of the instruction that is charged.</param>
    /// <returns><see cref="QueryStatus.Problem"/> with the coded limit error when the budget is spent; otherwise <see cref="QueryStatus.Ok"/>.</returns>
    internal QueryStatus TryCharge(long units, DocumentLocation location) =>
        Run is not IXsltFunctionRun run || run.TryChargeWork(units)
            ? QueryStatus.Ok
            : Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationLimitStop,
                    "The evaluation budget of the run is spent.",
                    location
                )
            );

    /// <summary>Records a problem that an instruction found itself, as opposed to one the run found while evaluating.</summary>
    /// <param name="problem">The problem.</param>
    /// <returns><see cref="QueryStatus.Problem"/>, for the caller to return.</returns>
    internal QueryStatus Fail(in SchematronProblem problem)
    {
        _problem = problem;
        _hasProblem = true;
        return QueryStatus.Problem;
    }

    /// <summary>
    /// Takes the problem of the last failure: the one the frame recorded with <see cref="Fail"/>, which is then forgotten, or else the
    /// one of the run. Read it once after an instruction returned <see cref="QueryStatus.Problem"/>.
    /// </summary>
    /// <returns>The problem.</returns>
    internal SchematronProblem TakeProblem()
    {
        if (!_hasProblem)
        {
            return Run.GetProblem();
        }

        _hasProblem = false;
        return _problem;
    }
}
