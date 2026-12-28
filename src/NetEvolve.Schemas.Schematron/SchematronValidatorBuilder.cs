#pragma warning disable NE0002 // Approved namespace NetEvolve.Schemas for format builders (design #103 AP-30, #137 AP-7)

namespace NetEvolve.Schemas;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron;
using NetEvolve.Schemas.Schematron.Evaluation.Assertions;
using NetEvolve.Schemas.Schematron.Pipeline;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;

/// <summary>Fluent builder for a Schematron validator: phase, parameters, limits, and resolver. Builders are not thread-safe.</summary>
/// <remarks>
/// <para>
/// A schema source is read at <c>Build</c>, never at <c>ForSchematron</c>: a stream from its current position to its end, never
/// disposed, bounded by <see cref="ValidationLimits.MaxResourceSize"/>, and by <c>BuildAsync</c> asynchronously. The bytes of a
/// stream are kept, so a second <c>Build</c> of one builder does not read the stream again. Every problem of the schema is one
/// <see cref="SchemaCompilationException"/> (SCH-55, #311).
/// </para>
/// </remarks>
public sealed class SchematronValidatorBuilder
    : SchemaValidatorBuilder<SchematronValidatorBuilder, ISchematronValidator>
{
    private const string DefaultPhaseName = "#DEFAULT";

    private readonly SchemaSourceHolder _source;
    private readonly Dictionary<string, string> _parameters = new(StringComparer.Ordinal);
    private string _phase = DefaultPhaseName;
    private bool _globalPatternLets;
    private bool _dtdProcessing;
    private bool _xsltAssertions;
    private readonly List<HostFunctionRegistration> _hostFunctions = [];
    private readonly SchematronExtensionRegistry _extensions = new();
    private IXsltPackageResolver? _packageResolver;
    private ISchematronSchemaImporter? _schemaImporter;
    private ISchematronResultDocumentWriter? _resultDocumentWriter;
    private SchematronResultDocumentLimits? _resultDocumentLimits;
    private SeverityFilter? _severityFilter;
    private readonly SchematronCompileOptions _compileOptions;
    private ISchematronPipeline _pipeline = SchematronPipeline.Instance;

    internal SchematronValidatorBuilder(SchemaSourceHolder source, SchematronCompileOptions? compileOptions = null)
    {
        _source = source;
        _compileOptions = compileOptions ?? SchematronCompileOptions.Default;
    }

    /// <summary>Gets the phase: an id, <c>#ALL</c>, or <c>#DEFAULT</c> (the default, meaning <c>defaultPhase</c> or <c>#ALL</c>).</summary>
    public string Phase => _phase;

    /// <summary>
    /// Gets a value indicating whether the <c>xsl:assert</c> instructions of the embedded XSLT are evaluated (XSLT 3.0 section "Assertions");
    /// <see langword="false"/> by default, which the specification allows: the instruction then does nothing and its test is not evaluated.
    /// When <see langword="true"/>, a false <c>test</c> fails the evaluation with its <c>error-code</c>, or with <c>XTMM9001</c> when it has none.
    /// </summary>
    public bool EnableXsltAssertions => _xsltAssertions;

    /// <summary>Gets a copy of the external parameters. Ordinal keys; the enumeration order is unspecified.</summary>
    public IReadOnlyDictionary<string, string> Parameters => Snapshot(_parameters);

    /// <summary>Sets the phase. The id is checked at <c>Build</c>.</summary>
    /// <param name="phase">A phase id, <c>#ALL</c>, or <c>#DEFAULT</c>.</param>
    /// <returns>This builder.</returns>
    public SchematronValidatorBuilder WithPhase(string phase)
    {
        ArgumentNullException.ThrowIfNullOrEmpty(phase);

        _phase = phase;
        return this;
    }

    /// <summary>Sets an external parameter; the last call per name wins. The value is a literal string, never an expression.</summary>
    /// <param name="name">The name of a parameter the schema declares; checked at <c>Build</c>.</param>
    /// <param name="value">The value.</param>
    /// <returns>This builder.</returns>
    public SchematronValidatorBuilder WithParameter(string name, string value)
    {
        ArgumentNullException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(value);

        _parameters[name] = value;
        return this;
    }

    /// <summary>
    /// Selects whether a <see langword="let"/> of a pattern or group is a schema-level variable. Off by default: a pattern <see langword="let"/>
    /// is then lexical, visible only inside its pattern, and it shadows a schema <see langword="let"/> of the same name. When on, the
    /// <see langword="let"/> declarations of the patterns of the selected phase are visible from every pattern, from global
    /// <c>xsl:variable</c> values, and from function bodies, and a pattern <see langword="let"/> whose name is already declared at the
    /// schema level or by another pattern is a build error (<c>SCH-LET-DUPLICATE</c>, ISO/IEC 19757-3:2016 clause 5.4.5).
    /// </summary>
    /// <remarks>
    /// A phase <see langword="let"/> and a rule <see langword="let"/> still shadow a hoisted one. Only the patterns that the selected phase activates
    /// are hoisted. A hoisted value can read the declarations that come before it, a forward reference is <c>SCH-VAR-UNDEFINED</c>.
    /// </remarks>
    /// <param name="enabled"><see langword="true"/> to hoist the pattern-level variables.</param>
    /// <returns>This builder.</returns>
    public SchematronValidatorBuilder WithGlobalPatternLets(bool enabled)
    {
        _globalPatternLets = enabled;
        return this;
    }

    /// <summary>Sets <see cref="EnableXsltAssertions"/>; the last call wins.</summary>
    /// <param name="enabled"><see langword="true"/> to evaluate <c>xsl:assert</c>.</param>
    /// <returns>This builder.</returns>
    public SchematronValidatorBuilder WithXsltAssertions(bool enabled)
    {
        _xsltAssertions = enabled;
        return this;
    }

    /// <summary>
    /// Selects whether the schema documents may start with a document type declaration whose internal subset declares entities, as
    /// the OASIS XLIFF rule sets do. Off by default: a document type declaration then fails the build with <c>NES1201</c>.
    /// </summary>
    /// <remarks>
    /// Security: only the internal subset is read, an external subset or an external entity is never fetched, and the expansion is
    /// bounded by <see cref="ValidationLimits.MaxEntityExpansion"/> and <see cref="ValidationLimits.MaxEntityDepth"/>, so an
    /// entity bomb fails the build. The switch applies to the schema and to the modules it includes, not to the instance.
    /// </remarks>
    /// <param name="enabled"><see langword="true"/> to expand the internal entities of a schema document.</param>
    /// <returns>This builder.</returns>
    public SchematronValidatorBuilder WithDtdProcessing(bool enabled)
    {
        _dtdProcessing = enabled;
        return this;
    }

    /// <summary>
    /// Keeps only the findings whose <c>severity</c> is in an allow-list (issue #384). A failed <c>assert</c> or a successful
    /// <c>report</c> whose severity is not listed is dropped from the <see cref="ValidationResult"/> and from the SVRL output alike. A
    /// finding without a <c>severity</c> is always kept. There is no filter by default, and the last call wins.
    /// </summary>
    /// <remarks>
    /// The <c>severity</c> is an opaque token without a vocabulary or an order (ISO/IEC 19757-3), so the filter compares text only. The list
    /// is copied; a later change of the caller list has no effect.
    /// </remarks>
    /// <param name="severities">The severities to keep; neither <see langword="null"/>, empty, nor containing a <see langword="null"/> or empty entry.</param>
    /// <param name="comparison">How a finding severity is compared with the list; the default ignores case.</param>
    /// <returns>This builder.</returns>
    public SchematronValidatorBuilder WithSeverityFilter(
        IReadOnlyList<string> severities,
        StringComparison comparison = StringComparison.OrdinalIgnoreCase
    )
    {
        _severityFilter = new SeverityFilter(severities, comparison);
        return this;
    }

    /// <summary>
    /// Registers a host function for this validation (#1371), for example an extension function that a rule set calls but that no
    /// XPath library provides. The function is visible to every expression of the schema, to <c>function-available</c>, and next to
    /// the stylesheet functions of the schema.
    /// </summary>
    /// <remarks>
    /// With a <paramref name="prefix"/>, the function takes the namespace that the schema binds to that prefix with <c>ns</c>, and
    /// only its local name is kept, so the host need not know the namespace URI. Without one (<see langword="null"/> or empty), the
    /// function keeps its own <see cref="XPathHostFunction.Name"/>. A prefix that the schema does not declare behaves like no
    /// prefix. A binding that takes no host functions ignores the registration. The last registration of a name and arity wins.
    /// </remarks>
    /// <param name="function">The function; it must be stateless or thread-safe.</param>
    /// <param name="prefix">A prefix declared by an <c>ns</c> element of the schema, or <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    public SchematronValidatorBuilder WithHostFunction(XPathHostFunction function, string? prefix = null)
    {
        ArgumentNullException.ThrowIfNull(function);

        _hostFunctions.Add(new HostFunctionRegistration(function, prefix));
        return this;
    }

    /// <summary>
    /// Registers extension namespaces and the instructions in them for this validation (#1712). Without a registration, an
    /// extension instruction keeps the XSLT 2.0 section 18.2 behavior: its <c>xsl:fallback</c> children run, and one without a
    /// fallback is NES3204.
    /// </summary>
    /// <param name="configure">Registers the instructions; it runs at once.</param>
    /// <returns>This builder.</returns>
    public SchematronValidatorBuilder WithExtensions(Action<ISchematronExtensionRegistry> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        configure(_extensions);
        return this;
    }

    /// <summary>
    /// Registers the locator of the XSLT packages that <c>xsl:use-package</c> names (DEF-13). Without a registration no package is
    /// resolved. The package documents are fetched through the resolver of <c>WithResolver</c>, which stays deny by default.
    /// </summary>
    /// <param name="resolver">The package resolver.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="resolver"/> is <see langword="null"/>.</exception>
    public SchematronValidatorBuilder WithPackageResolver(IXsltPackageResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);

        _packageResolver = resolver;
        return this;
    }

    /// <summary>
    /// Registers the importer of <c>xsl:import-schema</c> (DEF-11, #23), for example <c>XsdSchemaImporter</c> of the Xsd package. The schema
    /// document of a <c>schema-location</c> is fetched through the resolver of <c>WithResolver</c>, which stays deny by default; the
    /// importer makes its simple types usable in <see langword="as"/>, <c>cast as</c>, <c>castable as</c>, and <c>instance of</c>. Without a
    /// registration <c>xsl:import-schema</c> is an unsupported construct (<c>NES3204</c>).
    /// </summary>
    /// <param name="importer">The importer.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="importer"/> is <see langword="null"/>.</exception>
    public SchematronValidatorBuilder WithSchemaImporter(ISchematronSchemaImporter importer)
    {
        ArgumentNullException.ThrowIfNull(importer);

        _schemaImporter = importer;
        return this;
    }

    /// <summary>
    /// Enables <c>xsl:result-document</c> in the content of a property, and in the templates reached from there (#2717). Without a
    /// writer the instruction fails the build with <c>NES3204</c>. The resolver of <c>WithResolver</c> never grants write access.
    /// </summary>
    /// <remarks>
    /// Properties are built when a finding that references them is reported, so a document is produced only when an assertion or
    /// report fires. The <c>href</c> must be a plain relative path. The documents are handed to the writer after the run completed;
    /// a run with a dynamic error, a limit breach, or a cancellation writes nothing. <c>XTSE1500</c> and <c>XTDE1500</c> (a read of a
    /// written path) are not detected. The last call wins.
    /// </remarks>
    /// <param name="writer">The writer.</param>
    /// <param name="limits">The bounds of one run, or <see langword="null"/> for <see cref="SchematronResultDocumentLimits.Default"/>.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="writer"/> is <see langword="null"/>.</exception>
    public SchematronValidatorBuilder WithResultDocumentWriter(
        ISchematronResultDocumentWriter writer,
        SchematronResultDocumentLimits? limits = null
    )
    {
        ArgumentNullException.ThrowIfNull(writer);

        _resultDocumentWriter = writer;
        _resultDocumentLimits = limits;
        return this;
    }

    internal SchematronValidatorBuilder UsePipeline(ISchematronPipeline pipeline)
    {
        ArgumentNullException.ThrowIfNull(pipeline);

        _pipeline = pipeline;
        return this;
    }

    /// <inheritdoc />
    protected override ISchematronValidator CreateValidator(ValidationLimits limits, IResourceResolver resolver) =>
        Create(limits, resolver, CancellationToken.None);

    /// <inheritdoc />
    protected override async ValueTask<ISchematronValidator> CreateValidatorAsync(
        ValidationLimits limits,
        IResourceResolver resolver,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The stream is read asynchronously and kept first; the stages after it are synchronous and find the bytes.
        await _source.PrefetchAsync(limits, cancellationToken).ConfigureAwait(false);
        return Create(limits, resolver, cancellationToken);
    }

    private SchematronValidator Create(
        ValidationLimits limits,
        IResourceResolver resolver,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var parameters = Snapshot(_parameters);
        var settings = new BuildSettings(
            _phase,
            parameters,
            limits,
            resolver,
            _globalPatternLets,
            _dtdProcessing,
            [.. _hostFunctions],
            _extensions.Snapshot(),
            _xsltAssertions,
            _compileOptions,
            _packageResolver,
            _schemaImporter,
            _resultDocumentWriter,
            _resultDocumentLimits,
            cancellationToken
        );

        return new SchematronValidator(
            _pipeline.Load(_source, settings, cancellationToken),
            _phase,
            parameters,
            limits,
            resolver,
            _severityFilter
        );
    }

    private static ReadOnlyDictionary<string, string> Snapshot(Dictionary<string, string> parameters) =>
        new(new Dictionary<string, string>(parameters, StringComparer.Ordinal));
}
