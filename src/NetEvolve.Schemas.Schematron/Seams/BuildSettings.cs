namespace NetEvolve.Schemas.Schematron.Seams;

using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;

/// <summary>The builder configuration a pipeline compiles against: phase, parameters, limits, and resolver.</summary>
internal sealed class BuildSettings
{
    internal BuildSettings(
        string phase,
        IReadOnlyDictionary<string, string> parameters,
        ValidationLimits limits,
        IResourceResolver resolver,
        bool globalPatternLets = false,
        bool dtdProcessing = false,
        IReadOnlyList<HostFunctionRegistration>? hostFunctions = null,
        IReadOnlyDictionary<XPathQName, SchematronExtensionInstruction>? extensions = null,
        bool xsltAssertions = false,
        SchematronCompileOptions? compileOptions = null,
        IXsltPackageResolver? packageResolver = null,
        ISchematronSchemaImporter? schemaImporter = null,
        ISchematronResultDocumentWriter? resultDocumentWriter = null,
        SchematronResultDocumentLimits? resultDocumentLimits = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(limits);
        ArgumentNullException.ThrowIfNull(resolver);

        Phase = phase;
        Parameters = parameters;
        Limits = limits;
        Resolver = resolver;
        GlobalPatternLets = globalPatternLets;
        DtdProcessing = dtdProcessing;
        HostFunctions = hostFunctions ?? [];
        Extensions = extensions ?? new Dictionary<XPathQName, SchematronExtensionInstruction>();
        XsltAssertions = xsltAssertions;
        CompileOptions = compileOptions ?? SchematronCompileOptions.Default;
        CancellationToken = cancellationToken;
        PackageResolver = packageResolver;
        SchemaImporter = schemaImporter;
        ResultDocumentWriter = resultDocumentWriter;
        ResultDocumentLimits = resultDocumentLimits ?? SchematronResultDocumentLimits.Default;
    }

    /// <summary>Gets the writer of <c>xsl:result-document</c>, or <see langword="null"/> when the instruction is unsupported (#2717).</summary>
    internal ISchematronResultDocumentWriter? ResultDocumentWriter { get; }

    /// <summary>Gets the bounds of the result documents of one run.</summary>
    internal SchematronResultDocumentLimits ResultDocumentLimits { get; }

    internal string Phase { get; }

    internal IReadOnlyDictionary<string, string> Parameters { get; }

    internal ValidationLimits Limits { get; }

    internal IResourceResolver Resolver { get; }

    /// <summary>Gets a value indicating whether the pattern-level <see langword="let"/> declarations are hoisted into the schema level (#615).</summary>
    internal bool GlobalPatternLets { get; }

    /// <summary>Gets a value indicating whether the internal subset of a document type declaration of a schema document is read (#1361).</summary>
    internal bool DtdProcessing { get; }

    /// <summary>Gets the host functions that the caller registered for this build (#1371).</summary>
    internal IReadOnlyList<HostFunctionRegistration> HostFunctions { get; }

    /// <summary>Gets a value indicating whether a false <c>xsl:assert</c> raises its dynamic error; otherwise the instruction does nothing (#27).</summary>
    internal bool XsltAssertions { get; }

    /// <summary>Gets the extension instructions that the caller registered for this build (#1712).</summary>
    internal IReadOnlyDictionary<XPathQName, SchematronExtensionInstruction> Extensions { get; }

    /// <summary>Gets the options of the compile entry point (#22).</summary>
    internal SchematronCompileOptions CompileOptions { get; }

    /// <summary>Gets the token of the build, which the evaluations at build time (static values, <c>use-when</c>, shadow attributes) observe.</summary>
    internal CancellationToken CancellationToken { get; }

    /// <summary>Gets the locator of the XSLT packages, or <see langword="null"/> when the host registered none (DEF-13).</summary>
    internal IXsltPackageResolver? PackageResolver { get; }

    /// <summary>Gets the importer of <c>xsl:import-schema</c>, or <see langword="null"/> when the host registered none (DEF-11, #23).</summary>
    internal ISchematronSchemaImporter? SchemaImporter { get; }
}
