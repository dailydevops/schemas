namespace NetEvolve.Schemas.XPath.Functions.Documents;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:collection($arg as xs:string?) as node()*</c> (Functions and Operators 3.1, 14.8.1): the member documents of a collection, in
/// the order of the collection and without duplicates. Without an argument, or with the empty sequence, the default collection of the
/// dynamic context is used. Each member is loaded through the resolver of the evaluation context and pooled, so <c>fn:doc</c> of the
/// same URI gives the identical node.
/// </summary>
/// <remarks>
/// Errors: FODC0004 for an argument that is no URI reference; FODC0002 when the collection is not available (it is neither declared in
/// <see cref="Context.XPathEvaluationContext.AvailableCollections"/> nor listed by an
/// <see cref="NetEvolve.Schemas.Resources.ICollectionResourceResolver"/>, or there is no default collection) or a member cannot be
/// retrieved. Limitation: the collection is looked up per call and not pooled; the members are.
/// </remarks>
internal sealed class CollectionFunction : DocumentFunction
{
    /// <summary>Initializes a new instance of the <see cref="CollectionFunction"/> class.</summary>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none.</param>
    public CollectionFunction(StaticBase staticBaseUri = default)
        : base("collection", 0, 1, [OptionalString], staticBaseUri, null) { }

    /// <inheritdoc />
    /// <exception cref="XPathException">The argument is no URI (FODC0004) or the collection cannot be retrieved (FODC0002).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var members = CollectionMembers(
            invocation.Context,
            invocation.Arguments.Length == 0 ? default : invocation.Arguments[0]
        );
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var nodes = new XdmItemList(invocation.Context.Limits.MaxSequenceSize, new SourceSpan(-1, 0));
        try
        {
            foreach (var member in members)
            {
                if (!seen.Add(member))
                {
                    continue;
                }

                if (TryLoad(invocation.Context, member, out var tree) != DocumentStatus.Loaded)
                {
                    throw XPathErrors.Exception(XPathErrorCodes.FODC0002);
                }

                nodes.Add(XdmItem.FromNode(new XPathNode(tree!.Document)));
            }

            invocation.Result = nodes.ToSequence();
        }
        finally
        {
            nodes.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }
}
