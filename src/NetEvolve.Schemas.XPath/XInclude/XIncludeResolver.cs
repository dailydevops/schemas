namespace NetEvolve.Schemas.XPath.XInclude;

using System;
using System.Globalization;
using System.Threading;
using NetEvolve.Schemas;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;

/// <summary>
/// Resolves the <c>xi:include</c> elements of a schema document into one tree, reading every resource through the core resolver
/// (XML Inclusions (XInclude) Version 1.0, Second Edition; design #137 AP-22, decision OQ-5).
/// </summary>
/// <remarks>
/// <para>
/// One instance per build, not thread-safe: it counts. Every fetch counts against <see cref="ValidationLimits.MaxExternalResources"/>
/// before anything else happens, so a refused or missing resource counts, and nothing is cached or de-duplicated: as in decision
/// OQ-5 of design #137 the number of loads bounds the nesting, and the depth of the merged tree is bounded by
/// <see cref="ValidationLimits.MaxDepth"/>. The count is separate from the one of the Schematron include loader. The default
/// <see cref="DenyAllResourceResolver"/> refuses every request with <see cref="CoreDiagnosticCodes.ResourceDenied"/>.
/// </para>
/// <para>
/// Codes: a resource that is missing, refused, not well formed, not decodable, or whose reference is invalid is a resource
/// error, and an <c>xi:fallback</c> child recovers from it; without one the code of the cause is reported at the
/// <c>xi:include</c> element. A breached limit, an inclusion cycle (<see cref="XIncludeCodes.IncludeCycle"/>), a
/// misplaced or unknown element of the XInclude namespace, and a wrong <c>parse</c> or missing <c>href</c> are fatal: the first
/// one ends the run. A fragment identifier in <c>href</c> is <see cref="XIncludeCodes.Unsupported"/>; <c>xpointer</c> with
/// <c>parse="text"</c> is an invalid attribute. An <c>xpointer</c> that is malformed, or addresses no node of the resource,
/// is a resource error with <see cref="XIncludeCodes.ModuleInvalid"/>, which includes a pointer of unknown schemes only. An
/// <c>xpointer</c> without <c>href</c>, or with an empty one, addresses the document that holds the <c>xi:include</c> element (the
/// source infoset); an element that would include itself is an inclusion cycle.
/// </para>
/// <para>
/// Limitations: <c>xpointer</c> supports shorthand pointers and the <c>element()</c>, <c>xmlns()</c> and <c>xpointer()</c> schemes (see <see
/// cref="XPointerExpression"/>) (a location set of elements, comments, processing instructions, text and document nodes is spliced in document order; a document node contributes its children); <c>accept</c> and <c>accept-language</c> (printable ASCII only) are passed to the resolver as <see cref="ResourceRequest.Accept"/> and <see cref="ResourceRequest.AcceptLanguage"/>, which the shipped file system resolvers ignore; the <c>xml:lang</c> in scope of an included top-level element is stated on it when it differs from the including one (XInclude 1.0, section 4.5.6), and <c>xml:base</c> resolves a relative
/// <c>href</c>;
/// the elements of included content report the position of the <c>xi:include</c> element in the document the schema was
/// loaded from, because a tree has one source; the prefix bindings of <c>xi:include</c> and <c>xi:fallback</c> elements are
/// declared on the top-level elements of fallback content unless the content declares the prefix itself, whereas XInclude
/// 1.0 copies all in-scope namespaces (the default namespace and the XInclude namespace are not carried); the included
/// document is not validated; its internal subset is read, so its entities expand under the entity limits, an external subset or
/// entity is never fetched, and the declaration itself is dropped. The tree is merged after the XInclude infoset
/// rules with <c>xml:base</c> written relative to the including document where possible (section 4.5.5 of XInclude 1.0). The
/// nesting of includes is recursive, bounded by <see cref="ValidationLimits.MaxDepth"/> and by a fixed cap of 256 nested
/// includes (<see cref="CoreDiagnosticCodes.DepthLimitExceeded"/>).
/// </para>
/// <para>
/// Total size: the bytes of all resources that one build loads through <c>xi:include</c> may not exceed a quarter of
/// <see cref="ValidationLimits.MaxResourceSize"/> (a derived value, not an option). The resource that takes the sum above it is a
/// fatal <see cref="CoreDiagnosticCodes.ResourceSizeLimitExceeded"/> at the <c>xi:include</c> element, also when a fallback is present.
/// A resource that is included again counts again, because nothing is cached.
/// </para>
/// </remarks>
internal sealed class XIncludeResolver
{
    private const string XIncludeNamespace = "http://www.w3.org/2001/XInclude";

    private readonly XIncludeFetcher _fetcher;
    private long _loadedBytes;

    internal XIncludeResolver(IResourceResolver resolver, ValidationLimits limits, XIncludeCodes codes)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(limits);
        ArgumentNullException.ThrowIfNull(codes);

        _fetcher = new XIncludeFetcher(resolver, limits);
        Codes = codes;
    }

    /// <summary>Gets the codes the host assigns to the problems of this resolver.</summary>
    internal XIncludeCodes Codes { get; }

    internal ValidationLimits Limits => _fetcher.Limits;

    /// <summary>Resolves the includes of a document.</summary>
    /// <param name="document">The document node.</param>
    /// <param name="systemId">The system identifier of the document, the base of its references, or <see langword="null"/>.</param>
    /// <param name="problems">Receives the first fatal error, or the resource error of an include without fallback.</param>
    /// <param name="cancellationToken">The token passed to the resolver.</param>
    /// <param name="result">The document node of the merged tree, empty when a problem was reported.</param>
    /// <returns><see langword="true"/> when no problem was reported.</returns>
    internal bool TryResolve(
        XmlNode document,
        string? systemId,
        IXIncludeProblemSink problems,
        CancellationToken cancellationToken,
        out XmlNode result
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(document.Tree);
        ArgumentNullException.ThrowIfNull(problems);

        // Without a system identifier the pump below would copy the tree into an identical one; no name of the XInclude
        // namespace means that nothing is merged, so the document is the result.
        if (systemId is null && !document.Tree.Names.TryGet(XIncludeNamespace.AsSpan(), out _))
        {
            result = document;
            return true;
        }

        var documentUri = UriReference.AbsoluteOrNull(systemId);
        using var run = new XIncludeRun(this, problems, systemId, documentUri, cancellationToken);
        if (!run.Run(document, out result))
        {
            return false;
        }

        // XInclude 1.0, section 4.1: the result has exactly one element at the top level, also when the root element was replaced.
        var elements = 0;
        for (var child = result.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element)
            {
                elements++;
            }
        }

        if (elements == 1)
        {
            return true;
        }

        problems.Add(
            new XIncludeProblem(
                Codes.ModuleInvalid,
                "The inclusion leaves "
                    + elements.ToString(CultureInfo.InvariantCulture)
                    + " elements at the top level of the document; exactly one is required.",
                new DocumentLocation(systemId, 1, 1)
            )
        );
        result = default;
        return false;
    }

    /// <summary>Resolves a reference against the base and reads the resource under the size cap.</summary>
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

        var status = _fetcher.TryFetch(
            href,
            baseUri,
            at,
            cancellationToken,
            out content,
            out systemId,
            out problem,
            accept,
            acceptLanguage
        );
        if (status != FetchStatus.Found)
        {
            return status;
        }

        // The total of all included resources is capped at a quarter of MaxResourceSize (derived, no option).
        var budget = Limits.MaxResourceSize / 4;
        _loadedBytes += content.Length;
        if (_loadedBytes <= budget)
        {
            return status;
        }

        problem = new XIncludeProblem(
            CoreDiagnosticCodes.ResourceSizeLimitExceeded,
            $"The resources included by xi:include exceed {budget} bytes in total (a quarter of MaxResourceSize).",
            at
        );
        content = default;
        return FetchStatus.Fatal;
    }
}
