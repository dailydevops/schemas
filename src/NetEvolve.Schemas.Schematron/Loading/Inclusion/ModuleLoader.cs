namespace NetEvolve.Schemas.Schematron.Loading.Inclusion;

using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.XInclude;

/// <summary>
/// Loads the modules reached by <c>include</c> and <c>extends</c> through the core resolver (design #137 AP-22): resolves the
/// reference against the base URI of the referencing module, asks the resolver, caps the size, and reads the document.
/// </summary>
/// <remarks>
/// <para>
/// One instance per build, not thread-safe: it counts. Every call counts against <see cref="ValidationLimits.MaxExternalResources"/>
/// before anything else happens, so a refused or missing resource counts, and nothing is cached or de-duplicated: the number of
/// loads bounds the nesting and the size of the merged model (decision OQ-5 of design #137). The default
/// <see cref="DenyAllResourceResolver"/> refuses every request with <see cref="CoreDiagnosticCodes.ResourceDenied"/> and opens
/// nothing. A refusal, a miss, a bad reference, and a limit are reported with the core codes at the reference. The size of a
/// document is capped by <see cref="ValidationLimits.MaxResourceSize"/>.
/// </para>
/// <para>
/// The loader also keeps one running sum of the bytes of every module it fetched, for the Schematron <c>include</c> and the
/// XSLT <c>xsl:include</c> and <c>xsl:import</c> alike, and reports <see cref="CoreDiagnosticCodes.ResourceSizeLimitExceeded"/>
/// (NES0007) at the reference whose module takes the sum above <see cref="ValidationLimits.MaxInputSize"/> (design #150 EP-14,
/// example M8). The loader does not de-duplicate, so a module counts once per load; the XSLT linker loads a module that is reached
/// again (a diamond) only once, and so counts it once.
/// </para>
/// <para>
/// The base URI of a loaded module is its system identifier; the parser applies it, and the language of the reference, as the
/// fixup of <c>xml:base</c> and <c>xml:lang</c> to the content that sets none. A document that is not well formed is reported with
/// <see cref="SchematronDiagnosticCodes.ModuleInvalid"/>; the reader limits are the reader defaults.
/// </para>
/// </remarks>
internal sealed class ModuleLoader : IModuleLoader
{
    private readonly IncludeFetcher _fetcher;
    private const string ArchiveScheme = "jar:";

    private long _totalSize;

    internal ModuleLoader(IResourceResolver resolver, ValidationLimits limits)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(limits);

        _fetcher = new IncludeFetcher(resolver, limits);
    }

    public bool TryLoad(
        in ModuleReference reference,
        CancellationToken cancellationToken,
        out LoadedModule module,
        out SchematronProblem problem
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        module = default;

        // Slice 1 of #3078: a module of an archive has the base 'jar:<archive>!/<entry>', which the resolver never receives.
        if (
            reference.BaseUri?.StartsWith(ArchiveScheme, StringComparison.Ordinal) == true
            && !UriReference.IsAbsolute(reference.Href)
        )
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.XsltUnsupported,
                $"The relative reference '{reference.Href}' inside an archived package is not supported.",
                reference.Location
            );
            return false;
        }

        if (
            _fetcher.TryFetch(
                reference.Href,
                reference.BaseUri,
                reference.Location,
                cancellationToken,
                out var content,
                out var systemId,
                out problem
            ) != FetchStatus.Found
        )
        {
            return false;
        }

        if (reference.ArchiveEntry is { } entry)
        {
            if (
                !ArchiveEntryReader.TryRead(
                    content,
                    entry,
                    systemId,
                    _fetcher.Limits,
                    reference.Location,
                    out content,
                    out problem
                )
            )
            {
                return false;
            }

            systemId = ArchiveScheme + systemId + "!/" + entry;
        }

        if (
            !IncludeFetcher.TryParse(
                content.Span,
                "module",
                systemId,
                reference.Location,
                out var document,
                out problem
            )
        )
        {
            return false;
        }

        _totalSize += content.Length;
        if (_totalSize > _fetcher.Limits.MaxInputSize)
        {
            problem = new SchematronProblem(
                CoreDiagnosticCodes.ResourceSizeLimitExceeded,
                $"The modules of the build exceed {_fetcher.Limits.MaxInputSize} bytes in total at '{systemId}'.",
                reference.Location
            );
            return false;
        }

        module = new LoadedModule(new XPathNode(document), systemId);
        return true;
    }
}
