namespace NetEvolve.Schemas.XPath.XInclude;

using System;
using System.Threading;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Reader.Pipeline;

/// <summary>
/// The fetch and parse steps shared by the include loader of a host (the Schematron loader) and the XInclude resolver (design #137 AP-22): resolves a
/// reference through the core <see cref="ResourceLoader"/> and reads the bytes into a tree.
/// </summary>
/// <remarks>
/// One instance per loader, not thread-safe: it counts. Every <see cref="TryFetch"/> counts against
/// <see cref="ValidationLimits.MaxExternalResources"/> before anything else happens, so a refused or missing resource counts, and
/// nothing is cached or de-duplicated (decision OQ-5 of design #137). The raw bytes are exposed, because a text include needs them.
/// </remarks>
internal sealed class XIncludeFetcher
{
    private readonly ResourceLoader _loader;

    internal XIncludeFetcher(IResourceResolver resolver, ValidationLimits limits)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(limits);

        _loader = new ResourceLoader(resolver, limits);
        Limits = limits;
    }

    internal ValidationLimits Limits { get; }

    /// <summary>Resolves a reference against the base and reads the resource under the size cap.</summary>
    /// <param name="href">The reference.</param>
    /// <param name="baseUri">The base URI of the referencing document, or <see langword="null"/>.</param>
    /// <param name="at">The location the problems are reported at.</param>
    /// <param name="cancellationToken">The token passed to the resolver.</param>
    /// <param name="content">The bytes of the resource when the result is <see cref="FetchStatus.Found"/>.</param>
    /// <param name="systemId">The system identifier of the resource, once it was found.</param>
    /// <param name="problem">The problem when the result is not <see cref="FetchStatus.Found"/>.</param>
    /// <param name="accept">The media type hint passed to the resolver, or <see langword="null"/>.</param>
    /// <param name="acceptLanguage">The language hint passed to the resolver, or <see langword="null"/>.</param>
    /// <returns>
    /// <see cref="FetchStatus.Found"/>, <see cref="FetchStatus.Recoverable"/> for a bad reference or a missing or refused
    /// resource, or <see cref="FetchStatus.Fatal"/> when a limit was breached.
    /// </returns>
    internal FetchStatus TryFetch(
        string href,
        string? baseUri,
        DocumentLocation at,
        CancellationToken cancellationToken,
        out ReadOnlyMemory<byte> content,
        out string systemId,
        out XIncludeProblem problem,
        string? accept = null,
        string? acceptLanguage = null
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(href);

        var result = _loader.Load(
            ResourceKind.SchemaDocument,
            href,
            baseUri,
            cancellationToken,
            accept: accept,
            acceptLanguage: acceptLanguage
        );
        content = result.Content;
        systemId = result.SystemId ?? string.Empty;
        if (result.Status == ResourceLoadStatus.Loaded)
        {
            problem = default;
            return FetchStatus.Found;
        }

        problem = new XIncludeProblem(result.Code, result.Message, at);
        return result.Status == ResourceLoadStatus.Failed ? FetchStatus.Recoverable : FetchStatus.Fatal;
    }

    /// <summary>
    /// Gets the reader options that read the internal subset of a document type declaration: the entities expand under the entity
    /// limits of <paramref name="limits"/>, an external subset or an external entity is never fetched.
    /// </summary>
    /// <param name="limits">The validator limits.</param>
    /// <returns>The options.</returns>
    internal static XmlReaderOptions EntityOptions(ValidationLimits limits)
    {
        ArgumentNullException.ThrowIfNull(limits);

        return XmlReaderOptions
            .Default.WithDtdProcessing(true)
            .WithLimits(
                XmlReaderLimits
                    .Default.WithMaxEntityExpansionCharacters(limits.MaxEntityExpansion)
                    .WithMaxEntityDepth(limits.MaxEntityDepth)
            );
    }

    /// <summary>Reads the bytes of a fetched resource into a tree.</summary>
    /// <param name="content">The bytes.</param>
    /// <param name="kind">What the resource is called in the message, for example <c>module</c>.</param>
    /// <param name="systemId">The system identifier of the resource.</param>
    /// <param name="at">The location a problem is reported at.</param>
    /// <param name="document">The document node, empty when the content is not well formed.</param>
    /// <param name="problem">The problem with <paramref name="invalidCode"/> when the result is <see langword="false"/>.</param>
    /// <param name="invalidCode">The code of the problem of a resource that is not well formed.</param>
    /// <param name="options">The reader options, or <see langword="null"/> for the secure defaults that refuse a document type declaration.</param>
    /// <returns><see langword="true"/> when the content is well formed.</returns>
    internal static bool TryParse(
        ReadOnlySpan<byte> content,
        string kind,
        string systemId,
        DocumentLocation at,
        out XmlNode document,
        out XIncludeProblem problem,
        DiagnosticCode invalidCode,
        XmlReaderOptions? options = null
    )
    {
        ArgumentNullException.ThrowIfNull(kind);
        ArgumentNullException.ThrowIfNull(systemId);

        using var reader = XmlPipelineReader.Create(content, options);
        // The system identifier is the document URI of the module, so the base URI of its nodes is its own, not that of the includer.
        using var builder = new XmlTreeBuilder(null, UriReference.AbsoluteOrNull(systemId));
        var sink = builder;
        if (reader.Pump(ref sink) == XmlReadStatus.Completed)
        {
            document = builder.Complete().Document;
            problem = default;
            return true;
        }

        var error = reader.Diagnostic;
        document = default;
        problem = new XIncludeProblem(
            invalidCode,
            "The "
                + kind
                + " '"
                + systemId
                + "' is not well formed"
                + (
                    error is null
                        ? "."
                        : $": {error.Message} (line {error.Position.Line}, column {error.Position.Column})."
                ),
            at
        );
        return false;
    }
}
