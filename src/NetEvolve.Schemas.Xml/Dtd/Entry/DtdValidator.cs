namespace NetEvolve.Schemas.Xml.Dtd.Entry;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Validation.Pipeline;

/// <summary>
/// The immutable, thread-safe DTD validator that <c>SchemaValidator.ForDtd()</c> builds (XML 1.0, section 5.1): every input
/// kind of the base class ends in the one core, which runs the validating reader mode (<see cref="DtdValidatingPipeline"/>)
/// and returns its issues.
/// </summary>
/// <remarks>
/// <para>
/// The core limits reach the reader (depth, attributes per element, entity expansion, and entity depth), and a reader limit
/// that a core limit names is reported with the core code (design #103, AP-18), as the other formats do. Every other fatal
/// status of the reader keeps its code of the Xml range. The limits of DTD validation and the flags of external access
/// come from the options.
/// </para>
/// <para>
/// Input: bytes and characters are read in place; a sequence of several segments is read in chunks by the sequence reader and
/// never flattened; <c>ValidateAsync(Stream)</c> reads the stream in chunks and stops at the first fatal error, while the
/// synchronous <c>Validate(Stream)</c> buffers it completely (see <see cref="SchemaValidatorBase"/>). Every input kind gives the
/// same issues. Limitations: the core limit
/// <see cref="ValidationLimits.MaxResourceSize"/> bounds the bytes of every external resource, which is refused with
/// <c>XML1120</c> (<c>NES0007</c>) when it is larger. The resolver calls are bounded by
/// <see cref="DtdValidationLimits.MaxExternalEntityRequests"/> (32 by default); <see cref="ValidationLimits.MaxExternalResources"/>
/// lowers that cap only when set explicitly to a value other than its default of 16 (the smaller value wins), and a breach of
/// either is reported with <c>NES0006</c>. The run observes the cancellation token before it starts and, for a stream, between
/// reads.
/// </para>
/// </remarks>
internal sealed class DtdValidator : SchemaValidatorBase, IDtdValidator
{
    private readonly DtdValidationOptions _options;
    private readonly XmlReaderOptions _readerOptions;

    /// <summary>Initializes a new instance of the <see cref="DtdValidator"/> class.</summary>
    /// <param name="options">The options: the resolver, the core limits, the limits of DTD validation, the flags of external access, and the treatment of non-deterministic content models.</param>
    internal DtdValidator(DtdValidationOptions options)
        : base(Required(options).Limits, options.Resolver)
    {
        _options = options;
        _readerOptions = XmlReaderOptions.Default.WithLimits(
            XmlReaderLimits
                .Default.WithMaxElementDepth(options.Limits.MaxDepth)
                .WithMaxAttributesPerElement(options.Limits.MaxAttributesPerElement)
                .WithMaxEntityExpansionCharacters(options.Limits.MaxEntityExpansion)
                .WithMaxEntityDepth(options.Limits.MaxEntityDepth)
        );
    }

    /// <inheritdoc />
    protected override async ValueTask<ValidationResult> ValidateStreamAsync(
        Stream stream,
        string? systemId,
        CancellationToken cancellationToken
    ) =>
        WithCoreCode(
            await DtdValidatingPipeline
                .ValidateAsync(stream, _options, _readerOptions, systemId, cancellationToken)
                .ConfigureAwait(false)
        );

    /// <inheritdoc />
    protected override ValidationResult ValidateCore(in DocumentSource source, CancellationToken cancellationToken) =>
        WithCoreCode(source.Kind == DocumentSourceKind.Bytes ? ValidateBytes(in source) : ValidateChars(in source));

    private static DtdValidationOptions Required(DtdValidationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return options;
    }

    // A reader limit that a core limit names ends the run with the core code (design #103, AP-18). The fatal status of the
    // reader is the last issue; it is not when a step stopped the run before, and then the issue of the step stays as it is.
    private static ValidationResult WithCoreCode(DtdPipelineResult run)
    {
        var issues = run.Issues.Issues;
        if (run.Diagnostic is not { } diagnostic || diagnostic.Code.CoreCode.Number == 0)
        {
            return run.Issues;
        }

        var last = issues[issues.Count - 1];
        if (last.Code != diagnostic.Code.Code)
        {
            return run.Issues;
        }

        var copy = new ValidationIssue[issues.Count];
        for (var i = 0; i < copy.Length - 1; i++)
        {
            copy[i] = issues[i];
        }

        copy[copy.Length - 1] = new ValidationIssue(
            diagnostic.Code.CoreCode,
            last.Severity,
            last.Message,
            last.Location,
            last.Constraint
        );

        return new ValidationResult(copy, run.Issues.IsTruncated, run.Issues.HasDroppedErrors);
    }

    private DtdPipelineResult ValidateBytes(in DocumentSource source) =>
        source.IsSingleSegment
            ? DtdValidatingPipeline.Validate(source.Bytes, _options, _readerOptions, source.SystemId)
            : DtdValidatingPipeline.Validate(source.ByteSequence, _options, _readerOptions, source.SystemId);

    private DtdPipelineResult ValidateChars(in DocumentSource source) =>
        source.IsSingleSegment
            ? DtdValidatingPipeline.Validate(source.Chars, _options, _readerOptions, source.SystemId)
            : DtdValidatingPipeline.Validate(source.CharSequence, _options, _readerOptions, source.SystemId);
}
