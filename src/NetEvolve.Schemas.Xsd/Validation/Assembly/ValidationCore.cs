namespace NetEvolve.Schemas.Xsd.Validation.Assembly;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Input.Sequence;
using NetEvolve.Schemas.Xml.Input.Stream;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Traversal;
using NetEvolve.Schemas.Xml.Reader.Pipeline;
using NetEvolve.Schemas.Xsd.Assertions.ComplexTypes;
using NetEvolve.Schemas.Xsd.Assertions.Facet;
using NetEvolve.Schemas.Xsd.Compilation;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.Elements;
using NetEvolve.Schemas.Xsd.IdentityConstraints.Definitions;
using NetEvolve.Schemas.Xsd.IdentityConstraints.Evaluation;
using NetEvolve.Schemas.Xsd.Validation.Annotations;
using NetEvolve.Schemas.Xsd.Validation.Core;
using NetEvolve.Schemas.Xsd.Validation.Entities;
using NetEvolve.Schemas.Xsd.Validation.Ids;
using NetEvolve.Schemas.Xsd.Validation.SchemaLocation;
using NetEvolve.Schemas.Xsd.Validation.Tree;
using ValidationResult = NetEvolve.Schemas.ValidationResult;

/// <summary>
/// The one synchronous core behind every input kind (design #146 DP-11): the immutable compiled schema, and a run per call that
/// pumps the reader into a streaming validator with its listeners and returns the issues. A run holds all of its state, so one core
/// serves any number of threads.
/// </summary>
/// <remarks>
/// <para>
/// A contiguous input goes through the span reader and a multi-segment sequence through the sequence reader, which feeds the
/// segments to the parser one after the other without flattening them. An error of the reader is an issue: a limit of the reader
/// that a core limit names stops the run with the core code (NES0002 to NES0005), every other error is reported with its Xml code.
/// </para>
/// <para>
/// A tree run (XSD-79, #361) pumps a node of the document model into the same sink instead of a reader, and appends the annotation
/// listener last; it adds the document events that the pump does not emit for an element, so a subtree run begins and ends like a document.
/// The locations of its issues take the positions that the tree keeps, and their source is the document URI of the tree.
/// </para>
/// <para>
/// Limitations: DTD processing reads the internal subset only (design #146 DP-21); the assessment is strict and declaration driven
/// (DP-23); the ID and the entity listener exist
/// from the start of a run only when the schema names a type of their check (<see cref="ListenerDemand"/>); an <c>xsi:type</c> that
/// names such a built-in type for a schema that never names it adds the listener at that element (#898), so the listener misses only
/// what came before. A tree run does not see the document type declaration, which the model does not
/// keep (#731).
/// </para>
/// </remarks>
internal sealed class ValidationCore : IValidationCore
{
    private readonly ValidationModel _model;
    private readonly DescriptorValueAssessor _assessor;
    private readonly IReadOnlyDictionary<ElementDeclaration, IReadOnlyList<IdentityConstraintDefinition>> _constraints;
    private readonly ConcurrentDictionary<IdentityConstraintDefinition, IdentityConstraintListener.Plan> _plans = new();
    private readonly XsdVersion _version;
    private readonly ComplexTypeAssertions? _assertions;
    private readonly FacetAssertions? _facetAssertions;
    private readonly bool _hasTypeAlternatives;
    private readonly bool _needsIds;
    private readonly bool _needsEntities;
    private readonly ValidationLimits _limits;
    private readonly XmlReaderOptions _options;
    private readonly IResourceResolver? _hintResolver;
    private readonly bool _acceptXmlnsQNamePrefix;
    private readonly bool _acceptRootWithoutDeclaration;
    private readonly bool _skipMalformedHints;
    private readonly bool _ignoreXsiInIdentityFields;
    private readonly bool _rejectListValueInEnumeration;

    internal ValidationCore(
        SchemaCompilation compilation,
        XsdVersion version,
        bool dtdProcessing,
        ValidationLimits limits,
        IResourceResolver? hintResolver = null,
        bool psvi = false,
        bool xml11Processing = false,
        bool acceptXmlnsQNamePrefix = false,
        bool acceptRootWithoutDeclaration = false,
        bool skipMalformedHints = false,
        bool ignoreXsiInIdentityFields = false,
        bool rejectListValueInEnumeration = false
    )
    {
        ArgumentNullException.ThrowIfNull(compilation);
        ArgumentNullException.ThrowIfNull(limits);
        ArgumentOutOfRangeException.ThrowIfLessThan((int)version, (int)XsdVersion.V10);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)version, (int)XsdVersion.V11);

        ArgumentNullException.ThrowIfNull(compilation.Model);

        _model = compilation.Model;
        _constraints = compilation.IdentityConstraints;
        _assessor = new DescriptorValueAssessor(version, compilation.Model.Schema.UnboundedTemporal);
        _version = version;
        _assertions = compilation.Assertions;
        _facetAssertions = compilation.FacetAssertions;
        _hasTypeAlternatives = compilation.HasTypeAlternatives;
        _needsIds = compilation.NeedsIdListener;
        _needsEntities = compilation.NeedsEntityListener;
        _limits = limits;
        _hintResolver = hintResolver;
        Psvi = psvi;
        _acceptXmlnsQNamePrefix = acceptXmlnsQNamePrefix;
        _acceptRootWithoutDeclaration = acceptRootWithoutDeclaration;
        _skipMalformedHints = skipMalformedHints;
        _ignoreXsiInIdentityFields = ignoreXsiInIdentityFields;
        _rejectListValueInEnumeration = rejectListValueInEnumeration;
        _options = XmlReaderOptions
            .Default.WithDtdProcessing(dtdProcessing)
            .WithXml11Processing(xml11Processing)
            .WithLimits(
                XmlReaderLimits
                    .Default.WithMaxElementDepth(limits.MaxDepth)
                    .WithMaxAttributesPerElement(limits.MaxAttributesPerElement)
                    .WithMaxEntityExpansionCharacters(limits.MaxEntityExpansion)
                    .WithMaxEntityDepth(limits.MaxEntityDepth)
            );
    }

    /// <summary>Gets a value indicating whether the validator records the declarations for the full post-schema-validation infoset (#90); <see langword="false"/> keeps the default path as it was.</summary>
    internal bool Psvi { get; }

    /// <inheritdoc />
    public ISimpleValueAssessor Assessor => _assessor;

    /// <summary>Gets the components of the compiled schema.</summary>
    internal XsdSchemaSet Schema => _model.Schema;

    /// <inheritdoc />
    public ValidationResult ValidateTree(
        XmlNode node,
        IAnnotationSink annotations,
        TreeIssueLog issues,
        out XmlDocumentTree copy,
        CancellationToken cancellationToken
    ) =>
        ValidateTree(
            node,
            annotations,
            issues,
            _hintResolver,
            _skipMalformedHints,
            false,
            null,
            out copy,
            cancellationToken
        );

    /// <summary>A tree run for a document load, whose options decide about hints and lax assessment instead of the builder.</summary>
    /// <param name="node">The node.</param>
    /// <param name="annotations">The sink of the annotations.</param>
    /// <param name="issues">The log of the issues.</param>
    /// <param name="hintResolver">The resolver of the schema location hints; <see langword="null"/> follows no hints. An unusable hint is always an issue.</param>
    /// <param name="laxRoot">Whether a root element without a declaration is assessed lax without an issue.</param>
    /// <param name="rootType">The type that the root element is assessed against instead of a declaration, or <see langword="null"/> for none.</param>
    /// <param name="copy">The annotated copy.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <param name="detachElement">Whether the copy of an element node is a fragment whose root is the parentless element, instead of a document that holds it.</param>
    /// <returns>The result.</returns>
    internal ValidationResult ValidateLoadedTree(
        XmlNode node,
        IAnnotationSink annotations,
        TreeIssueLog issues,
        IResourceResolver? hintResolver,
        bool laxRoot,
        IXsdComponent? rootType,
        out XmlDocumentTree copy,
        CancellationToken cancellationToken,
        bool detachElement = false
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValidateTree(
            node,
            annotations,
            issues,
            hintResolver,
            false,
            laxRoot,
            rootType,
            out copy,
            cancellationToken,
            detachElement
        );
    }

    private ValidationResult ValidateTree(
        XmlNode node,
        IAnnotationSink annotations,
        TreeIssueLog issues,
        IResourceResolver? hintResolver,
        bool skipMalformedHints,
        bool laxRoot,
        IXsdComponent? rootType,
        out XmlDocumentTree copy,
        CancellationToken cancellationToken,
        bool detachElement = false
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(node.Tree, nameof(node));
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)node.Kind, (int)XmlNodeKind.Element, nameof(node));
        ArgumentNullException.ThrowIfNull(annotations);
        ArgumentNullException.ThrowIfNull(issues);

        var collector = new ValidationIssueCollector(_limits);
        var defaults = new TreeDefaults(annotations);
        var run = new Run(this, collector, node.DocumentUri?.OriginalString, hintResolver, cancellationToken, defaults)
        {
            SkipMalformedHints = skipMalformedHints,
            LaxRoot = laxRoot,
            RootType = rootType,
        };
        copy = run.PumpTree(node, issues, defaults, detachElement);

        return collector.ToResult();
    }

    /// <inheritdoc />
    public ValidationResult Validate(in DocumentSource source, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var collector = new ValidationIssueCollector(_limits);
        var run = new Run(this, collector, source.SystemId, _hintResolver, cancellationToken);
        if (source.Kind == DocumentSourceKind.Bytes)
        {
            if (source.IsSingleSegment)
            {
                using var reader = XmlPipelineReader.Create(source.Bytes, _options);
                run.Pump(reader);
            }
            else
            {
                using var reader = XmlSequenceReader.Create(source.ByteSequence, _options);
                run.Pump(reader);
            }
        }
        else if (source.IsSingleSegment)
        {
            using var reader = XmlPipelineReader.CreateForBorrowedChars(_options);
            run.PumpBorrowed(reader, source.Chars);
        }
        else
        {
            using var reader = XmlSequenceReader.Create(source.CharSequence, _options);
            run.Pump(reader);
        }

        return collector.ToResult();
    }

    /// <summary>
    /// Validates a stream of bytes incrementally (design #2403): the async stream reader decodes chunks and feeds the same sink as
    /// the other readers, so the document is never held as a whole.
    /// </summary>
    /// <param name="stream">The stream, read from its current position and left open.</param>
    /// <param name="systemId">The system identifier of the document, <see langword="null"/> when unknown.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The result.</returns>
    internal async ValueTask<ValidationResult> ValidateAsync(
        Stream stream,
        string? systemId,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(stream);
        cancellationToken.ThrowIfCancellationRequested();

        var collector = new ValidationIssueCollector(_limits);
        var run = new Run(this, collector, systemId, _hintResolver, cancellationToken);
        await run.PumpAsync(stream, _options).ConfigureAwait(false);

        return collector.ToResult();
    }

    // The state of one call: the collector, the listeners, and the validator that the reader pumps into.
    private sealed class Run
    {
        private readonly ValidationCore _core;
        private readonly ValidationIssueCollector _collector;
        private readonly string? _systemId;
        private readonly CancellationToken _cancellationToken;
        private readonly IResourceResolver? _hintResolver;
        private readonly IAnnotationSink? _annotations;

        internal Run(
            ValidationCore core,
            ValidationIssueCollector collector,
            string? systemId,
            IResourceResolver? hintResolver,
            CancellationToken cancellationToken,
            IAnnotationSink? annotations = null
        )
        {
            ArgumentNullException.ThrowIfNull(core);
            ArgumentNullException.ThrowIfNull(collector);

            _core = core;
            _collector = collector;
            _systemId = systemId;
            _cancellationToken = cancellationToken;
            _hintResolver = hintResolver;
            _annotations = annotations;
            SkipMalformedHints = core._skipMalformedHints;
        }

        internal bool SkipMalformedHints { get; set; }

        internal bool LaxRoot { get; set; }

        internal IXsdComponent? RootType { get; set; }

        internal void Pump<TReader>(TReader reader)
            where TReader : IXmlReader, IXmlPositionSource
        {
            ArgumentNullException.ThrowIfNull(reader);

            var sink = CreateSink();
            sink.UsePositions(reader);
            if (reader.Pump(ref sink) != XmlReadStatus.Completed)
            {
                Report(reader.Diagnostic);
            }
        }

        internal async ValueTask PumpAsync(Stream stream, XmlReaderOptions options)
        {
            var sink = CreateSink();
            using var reader = new XmlStreamReader<SessionSink>(stream, sink, options);
            sink.UsePositions(new StreamPosition(reader));
            if (await reader.ReadAsync(_cancellationToken).ConfigureAwait(false) != XmlReadStatus.Completed)
            {
                Report(reader.Diagnostic);
            }
        }

        // The characters are read in place during the call, so the reader holds no copy of the document.
        internal void PumpBorrowed(XmlPipelineReader reader, ReadOnlySpan<char> input)
        {
            ArgumentNullException.ThrowIfNull(reader);

            var sink = CreateSink();
            sink.UsePositions(reader);
            if (reader.PumpBorrowed(input, ref sink) != XmlReadStatus.Completed)
            {
                Report(reader.Diagnostic);
            }
        }

        // The model-to-sink pump drives the same sink as a reader does, so a tree run has no validator of its own (design #146 DP-11).
        // The pump emits no document events for an element, so a subtree run adds them: the listeners need the begin of the run.
        internal XmlDocumentTree PumpTree(XmlNode node, TreeIssueLog issues, TreeDefaults defaults, bool detach)
        {
            var inner = CreateSink();
            var builder = new XmlTreeBuilder(inner.Names, node.DocumentUriString);
            try
            {
                // The base URI of a document (for example the static base URI of a tree that a function built) belongs to the copy as well.
                if (node.Kind == XmlNodeKind.Document)
                {
                    builder.BaseUriString = node.BaseUriString;
                }

                var isElement = node.Kind == XmlNodeKind.Element;
                var sink = new TreeRunSink(
                    inner,
                    builder,
                    _collector,
                    issues,
                    defaults,
                    node.Tree!,
                    isElement && detach
                );
                if (isElement)
                {
                    sink.StartDocument(default);
                }

                XmlTreePump.Pump(node, sink);
                if (isElement)
                {
                    sink.EndDocument();
                }

                return builder.Complete();
            }
            finally
            {
                builder.Dispose();
            }
        }

        private sealed class StreamPosition(XmlStreamReader<SessionSink> reader) : IXmlPositionSource
        {
            public XmlPosition Current => reader.TokenStart;
        }

        private SessionSink CreateSink()
        {
            var entities = _core._needsEntities ? new EntityListener(_core._assessor) : null;
            var reporter = new XsdIssueReporter(_collector);
            var hints = _hintResolver is null
                ? null
                : new SchemaLocationHints(
                    _core._version,
                    _hintResolver,
                    _core._limits,
                    reporter,
                    _systemId,
                    _cancellationToken,
                    SkipMalformedHints
                );
            var validator = new StreamingValidator(
                _core._model,
                _core._assessor,
                reporter,
                _core._limits,
                _systemId,
                Listeners(entities, hints),
                readerLimits: _core._options.Limits,
                facetAssertions: _core._facetAssertions,
                typeAlternatives: _core._hasTypeAlternatives,
                hints: hints,
                cancellationToken: _cancellationToken
            )
            {
                RecordSchemaErrors = _core.Psvi,
                AcceptXmlnsQNamePrefix = _core._acceptXmlnsQNamePrefix,
                AcceptRootWithoutDeclaration = _core._acceptRootWithoutDeclaration,
                LaxRoot = LaxRoot,
                RootType = RootType,
                IgnoreXsiInIdentityFields = _core._ignoreXsiInIdentityFields,
                RejectListValueInEnumeration = _core._rejectListValueInEnumeration,
            };

            return new SessionSink(validator, _cancellationToken);
        }

        // The fixed order of the listeners: ID, entity, identity constraint, assertion; each exists only when the schema needs it (design #146 DP-12).
        // The annotation listener comes last and exists only when the run has a sink, because it reads the validity that the others settle.
        private List<ValidationListener> Listeners(EntityListener? entities, SchemaLocationHints? hints)
        {
            var listeners = new List<ValidationListener>(4);
            if (_core._needsIds)
            {
                listeners.Add(new IdListener(_core._assessor, _core._model.Schema));
            }

            if (entities is not null)
            {
                listeners.Add(entities);
            }

            if (_core._constraints.Count > 0)
            {
                listeners.Add(
                    new IdentityConstraintListener(
                        _core._assessor,
                        _core._version,
                        declaration =>
                            declaration is ElementDeclaration element
                            && _core._constraints.TryGetValue(element, out var constraints)
                                ? constraints
                                : hints?.ConstraintsOf(declaration),
                        _core._plans,
                        declaration =>
                            declaration is ElementDeclaration element && _core._constraints.ContainsKey(element)
                    )
                );
            }

            if (_core._assertions is not null)
            {
                listeners.Add(new AssertionListener(_core._assertions, _core._assessor));
            }

            if (_annotations is not null)
            {
                listeners.Add(new AnnotationListener(_annotations, _core.Psvi));
            }

            return listeners;
        }

        private void Report(XmlDiagnostic? diagnostic)
        {
            ArgumentNullException.ThrowIfNull(diagnostic);

            var code = diagnostic.Code;
            var position = diagnostic.Position;
            var location = new DocumentLocation(_systemId, position.Line, position.Column, position.CharOffset);
            if (code.CoreCode.Number != 0)
            {
                // A limit of the reader that a core limit names ends the run with the core code (design #103 AP-18).
                _collector.Stop(
                    new ValidationIssue(code.CoreCode, IssueSeverity.Error, code.Message, location, code.Constraint)
                );
                return;
            }

            _collector.Add(
                new ValidationIssue(code.Code, IssueSeverity.Error, code.Message, location, code.Constraint)
            );
        }
    }
}
