namespace NetEvolve.Schemas.Schematron.Loading;

using System;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.XInclude;

/// <summary>
/// The fetch and parse steps of the Schematron include loader (design #137 AP-22): the shared engine of
/// <see cref="XIncludeFetcher"/> with the problems of Schematron.
/// </summary>
/// <remarks>
/// One instance per loader, not thread-safe: it counts. See <see cref="XIncludeFetcher"/> for the counting and the size cap.
/// </remarks>
internal sealed class IncludeFetcher
{
    private readonly XIncludeFetcher _fetcher;

    internal IncludeFetcher(IResourceResolver resolver, ValidationLimits limits) =>
        _fetcher = new XIncludeFetcher(resolver, limits);

    internal ValidationLimits Limits => _fetcher.Limits;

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
    /// <returns>The status of the fetch.</returns>
    internal FetchStatus TryFetch(
        string href,
        string? baseUri,
        DocumentLocation at,
        CancellationToken cancellationToken,
        out ReadOnlyMemory<byte> content,
        out string systemId,
        out SchematronProblem problem,
        string? accept = null,
        string? acceptLanguage = null
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var status = _fetcher.TryFetch(
            href,
            baseUri,
            at,
            cancellationToken,
            out content,
            out systemId,
            out var failure,
            accept,
            acceptLanguage
        );
        problem = status == FetchStatus.Found ? default : IncludeProblems.ToSchematron(failure);
        return status;
    }

    /// <summary>
    /// Gets the reader options that read the internal subset of a document type declaration: the entities expand under the entity
    /// limits of <paramref name="limits"/>, an external subset or an external entity is never fetched.
    /// </summary>
    /// <param name="limits">The validator limits.</param>
    /// <returns>The options.</returns>
    internal static XmlReaderOptions EntityOptions(ValidationLimits limits) => XIncludeFetcher.EntityOptions(limits);

    /// <summary>Reads the bytes of a fetched resource into a tree.</summary>
    /// <param name="content">The bytes.</param>
    /// <param name="kind">What the resource is called in the message, for example <c>module</c>.</param>
    /// <param name="systemId">The system identifier of the resource.</param>
    /// <param name="at">The location a problem is reported at.</param>
    /// <param name="document">The document node, empty when the content is not well formed.</param>
    /// <param name="problem">The <see cref="SchematronDiagnosticCodes.ModuleInvalid"/> problem when the result is <see langword="false"/>.</param>
    /// <param name="options">The reader options, or <see langword="null"/> for the secure defaults that refuse a document type declaration.</param>
    /// <returns><see langword="true"/> when the content is well formed.</returns>
    internal static bool TryParse(
        ReadOnlySpan<byte> content,
        string kind,
        string systemId,
        DocumentLocation at,
        out XmlNode document,
        out SchematronProblem problem,
        XmlReaderOptions? options = null
    )
    {
        var parsed = XIncludeFetcher.TryParse(
            content,
            kind,
            systemId,
            at,
            out document,
            out var failure,
            SchematronDiagnosticCodes.ModuleInvalid,
            options
        );
        problem = parsed ? default : IncludeProblems.ToSchematron(failure);
        return parsed;
    }
}
