namespace NetEvolve.Schemas.Schematron.Xslt.Documents;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>document($uri-sequence as item()*, $base-node as node()) as node()*</c> (XSLT 2.0, 16.1): the document of every reference, loaded
/// by the loader of <c>fn:doc</c> in the XPath package, so the load goes through the resolver of the evaluation context and the document pool that
/// <c>fn:doc</c> shares, and the same absolute URI is the same node. A relative reference is resolved against the base URI of
/// <c>$base-node</c> when that argument is given, otherwise against the base URI of the node it came from, otherwise against the schema
/// base URI that the function holds, never against the instance.
/// </summary>
/// <remarks>
/// <para>
/// Errors: XTRE1160 for every reference that cannot be turned into a document: it is no URI reference or has a fragment identifier, it is
/// relative against no base, the context has no resolver, or the resolver denies it, does not know it, or serves a resource that exceeds
/// the size limit or is not well formed. A document that <c>xsd-validation</c> finds invalid is FODC0014. The default resolver denies every URI, so nothing is accessed. The request limit of the core
/// (<c>MaxExternalResources</c>) is enforced by the shared pool and surfaces as the same error.
/// </para>
/// <para>
/// Under <c>xslt4</c> the second argument is <c>(map(*) | node())?</c> (XSLT 4.0): the option map is read like the one of <c>fn:doc</c> plus
/// <c>base-uri</c> (<c>DocumentLoadOptionReader</c>) and applies to every reference; an invalid option is XPTY0004, and a load that the
/// options make impossible (for example <c>xinclude</c> without <c>trust-external</c>) is XTRE1160 like any other failed load. Under the other
/// bindings the second argument stays a node.
/// </para>
/// <para>
/// Limitations: XSLT 2.0 makes XTRE1160 recoverable (the reference then yields nothing); this function raises it, as the work package
/// requires a coded error. A fragment identifier is refused and not resolved against the document. The documents are loaded with the
/// secure reader defaults, so a document type declaration is refused. The result is in order of first occurrence; nodes of different
/// documents are ordered by load order (tree identity), which is the stable implementation-dependent order of XPath 3.1, 2.4.1.
/// </para>
/// </remarks>
internal sealed class XsltDocumentFunction : XPathFunction
{
    private static readonly XPathErrorCode Xtre1160 = new("XTRE1160");
    private static readonly XPathErrorCode Fodc0014 = new("FODC0014");

    private readonly string? _schemaBase;
    private readonly bool _withOptions;

    internal XsltDocumentFunction(StaticBase schemaBaseUri, bool withOptions = false)
        : base(
            new XPathQName(XPathStaticContext.Default.DefaultFunctionNamespace, "document"),
            1,
            2,
            [
                new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrMore),
                withOptions
                    ? new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne)
                    : new XPathParameterType(XPathItemType.Node, Occurrence.ExactlyOne),
            ]
        )
    {
        _schemaBase = schemaBaseUri.Text;
        _withOptions = withOptions;
    }

    /// <inheritdoc />
    /// <exception cref="XPathException">A reference cannot be turned into a document (XTRE1160).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var arguments = invocation.Arguments;
        var uris = arguments[0];
        var hasBase = arguments.Length > 1 && !arguments[1].IsEmpty;
        string? explicitBase = null;
        var loadOptions = XPathDocumentLoadOptions.Default;
        if (hasBase)
        {
            if (arguments[1].Count == 1 && arguments[1][0].TryGetNode(out var baseNode))
            {
                explicitBase = UriReference.AbsoluteOrNull(baseNode.Node.BaseUriString);
            }
            else if (_withOptions && XdmMap.TryRead(arguments[1], out var map))
            {
                // The legacy node form equals the base-uri option (XSLT 4.0); a map without that option keeps the rules of the one-argument form.
                loadOptions = DocumentLoadOptionReader.Read(map!, true, out var optionBase);
                hasBase = optionBase is not null;
                explicitBase = optionBase is null ? null : UriReference.AbsoluteOrNull(optionBase);
            }
            else
            {
                throw Error(
                    new XPathErrorCode("XPTY0004"),
                    XPathErrorKind.Type,
                    "The second argument of document() is a node or an option map."
                );
            }
        }

        var found = new List<XPathNode>(uris.Count);
        for (var i = 0; i < uris.Count; i++)
        {
            string reference;
            var baseUri = hasBase ? explicitBase : _schemaBase;
            if (uris[i].TryGetNode(out var source))
            {
                reference = source.StringValue();
                baseUri = hasBase ? explicitBase : UriReference.AbsoluteOrNull(source.Node.BaseUriString);
            }
            else if (uris[i].TryGetString(out var text))
            {
                reference = text!;
            }
            else
            {
                throw Error(
                    new XPathErrorCode("XPTY0004"),
                    XPathErrorKind.Type,
                    "A reference of document() is a node or a string."
                );
            }

            Add(invocation.Context, SchemaBase.Resolve(reference, baseUri), loadOptions, found);
        }

        var items = new XdmItem[found.Count];
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = XdmItem.FromNode(found[i]);
        }

        invocation.Result = XdmSequence.Create(items);
        return XPathEvaluationStatus.Ok;
    }

    private static XPathException Error(XPathErrorCode code, XPathErrorKind kind, string message) =>
        new(new XPathDiagnostic(code, kind, message, -1, 0));

    private static void Add(
        XPathEvaluationContext context,
        string uri,
        XPathDocumentLoadOptions loadOptions,
        List<XPathNode> found
    )
    {
        if (!DocumentLoading.TryLoad(context, uri, loadOptions, out var tree, out var invalid))
        {
            if (invalid)
            {
                // XSLT 4.0 defines document() on fn:doc, so an invalid document has the code of that function.
                throw Error(Fodc0014, XPathErrorKind.Dynamic, $"The document '{uri}' is not valid against the schema.");
            }

            throw Error(Xtre1160, XPathErrorKind.Dynamic, $"The document '{uri}' cannot be retrieved.");
        }

        var node = new XPathNode(tree!.Document);
        for (var i = 0; i < found.Count; i++)
        {
            if (found[i].IsSameNode(in node))
            {
                return;
            }
        }

        found.Add(node);
    }
}
