namespace NetEvolve.Schemas.Schematron.Seams;

using System.Collections.Generic;
using NetEvolve.Schemas.Resources;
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
        SchematronCompileOptions? compileOptions = null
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
    }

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
}
