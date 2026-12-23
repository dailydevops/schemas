namespace NetEvolve.Schemas.Schematron.Pipeline;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// Loads the subordinate documents of the <c>documents</c> attribute (#388) through the resolver of the builder and keeps them for the
/// run, so a document that several patterns name is requested and parsed once. A refused, missing, oversized, or malformed document is a
/// problem and not an exception; the caller reports it and goes on with the next document.
/// </summary>
/// <remarks>
/// One instance per run, created only when the compiled schema has a <c>documents</c> attribute. The documents are read with the
/// secure reader defaults and the limits of the validator, into the name table of the instance.
/// </remarks>
internal sealed class SubordinateDocuments : ISubordinateDocuments
{
    private readonly ResourceLoader _loader;
    private readonly ValidationLimits _limits;
    private readonly XmlNameTable _names;
    private readonly Func<XmlDocumentTree, XmlDocumentTree>? _filter;
    private readonly CancellationToken _cancellationToken;
    private readonly Dictionary<string, Entry> _loaded = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of the <see cref="SubordinateDocuments"/> class.</summary>
    /// <param name="resolver">Serves the documents; the resolver of the run, so the limits of the run count once.</param>
    /// <param name="limits">The limits of the validator.</param>
    /// <param name="names">The name table of the instance, which the documents share.</param>
    /// <param name="filter">Applied to a loaded tree (whitespace stripping of the instance), or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Ends the run.</param>
    internal SubordinateDocuments(
        IResourceResolver resolver,
        ValidationLimits limits,
        XmlNameTable names,
        Func<XmlDocumentTree, XmlDocumentTree>? filter,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(limits);
        ArgumentNullException.ThrowIfNull(names);

        _loader = new ResourceLoader(resolver, limits);
        _limits = limits;
        _names = names;
        _filter = filter;
        _cancellationToken = cancellationToken;
    }

    /// <inheritdoc />
    public bool TryLoad(string systemId, out XmlNode root, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(systemId);

        if (!_loaded.TryGetValue(systemId, out var entry))
        {
            entry = Load(systemId);
            _loaded[systemId] = entry;
        }

        root = entry.Root;
        problem = entry.Problem;
        return entry.Succeeded;
    }

    private Entry Load(string systemId)
    {
        var loaded = _loader.Load(ResourceKind.XPathDocument, systemId, null, _cancellationToken);
        if (loaded.Status != ResourceLoadStatus.Loaded)
        {
            var denied = loaded.Code == CoreDiagnosticCodes.ResourceDenied;
            return new Entry(
                default,
                new SchematronProblem(
                    denied ? SchematronDiagnosticCodes.DocumentDenied : loaded.Code,
                    $"The document '{systemId}' of the attribute 'documents' is not available: {loaded.Message}",
                    default
                )
            );
        }

        var documentUri = UriReference.AbsoluteOrNull(loaded.SystemId);
        try
        {
            var tree = XmlDocumentLoader.LoadWithSystemId(
                loaded.Content.Span,
                XmlDocumentLoader.WithSystemId(XmlIssues.Options(_limits).WithNameTable(_names), documentUri),
                documentUri
            );
            return new Entry((_filter is null ? tree : _filter(tree)).Document, default, true);
        }
        catch (XmlParseException failure)
        {
            var issue = XmlIssues.Issue(failure, systemId);
            return new Entry(
                default,
                new SchematronProblem(issue.Code, issue.Message, issue.Location, issue.Constraint)
            );
        }
    }

    private readonly struct Entry
    {
        internal Entry(XmlNode root, SchematronProblem problem, bool succeeded = false)
        {
            Root = root;
            Problem = problem;
            Succeeded = succeeded;
        }

        internal XmlNode Root { get; }

        internal SchematronProblem Problem { get; }

        internal bool Succeeded { get; }
    }
}
