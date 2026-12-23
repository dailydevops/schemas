namespace NetEvolve.Schemas.XPath.Functions.Documents;

using System;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:uri-collection($arg as xs:string?) as xs:anyURI*</c> (Functions and Operators 3.1, 14.8.2): the URIs of the members of a
/// collection, as <c>fn:collection</c> finds it, without loading them. Available in XPath 3.0 and 3.1.
/// </summary>
/// <remarks>Errors and limitations are those of <see cref="CollectionFunction"/>; a member that cannot be retrieved is no error here.</remarks>
internal sealed class UriCollectionFunction : DocumentFunction
{
    /// <summary>Initializes a new instance of the <see cref="UriCollectionFunction"/> class.</summary>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none.</param>
    public UriCollectionFunction(StaticBase staticBaseUri = default)
        : base("uri-collection", 0, 1, [OptionalString], staticBaseUri, null) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V30 | XPathVersionMask.V31;

    /// <inheritdoc />
    /// <exception cref="Errors.XPathException">The argument is no URI (FODC0004) or the collection is not available (FODC0002).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var members = CollectionMembers(
            invocation.Context,
            invocation.Arguments.Length == 0 ? default : invocation.Arguments[0]
        );
        var uris = new XdmItemList(invocation.Context.Limits.MaxSequenceSize, new SourceSpan(-1, 0));
        try
        {
            foreach (var member in members)
            {
                uris.Add(XdmItem.FromAnyUri(member));
            }

            invocation.Result = uris.ToSequence();
        }
        finally
        {
            uris.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }
}
