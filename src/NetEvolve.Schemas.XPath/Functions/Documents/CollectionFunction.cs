namespace NetEvolve.Schemas.XPath.Functions.Documents;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Functions.Binding;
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
/// retrieved. The two-argument form (XPath 4.0 only) reads the options with <see cref="CollectionOptions"/>. Limitation: the collection is looked up per call and not pooled; the members are.
/// </remarks>
internal sealed class CollectionFunction : DocumentFunction
{
    private static readonly XPathParameterType[] OptionsParameters =
    [
        OptionalString,
        new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne),
    ];

    private readonly bool _withOptions;

    /// <summary>Initializes a new instance of the <see cref="CollectionFunction"/> class.</summary>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none.</param>
    public CollectionFunction(StaticBase staticBaseUri = default)
        : this(false, staticBaseUri) { }

    /// <summary>Initializes a new instance of the <see cref="CollectionFunction"/> class.</summary>
    /// <param name="withOptions"><see langword="true"/> for the two-argument form with the option map, which exists from XPath 4.0 on.</param>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none.</param>
    public CollectionFunction(bool withOptions, StaticBase staticBaseUri = default)
        : base(
            "collection",
            withOptions ? 2 : 0,
            withOptions ? 2 : 1,
            withOptions ? OptionsParameters : [OptionalString],
            staticBaseUri,
            null
        ) => _withOptions = withOptions;

    /// <summary>Gets a value indicating whether this is the two-argument form with the option map.</summary>
    internal bool TakesOptions => _withOptions;

    /// <inheritdoc />
    public override XPathVersionMask Versions => _withOptions ? XPathVersionMask.V40 : base.Versions;

    /// <inheritdoc />
    /// <exception cref="XPathException">The argument is no URI (FODC0004) or the collection cannot be retrieved (FODC0002).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var options = _withOptions ? CollectionOptions.Read(invocation.Arguments[1], false) : CollectionOptions.Default;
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
                if (!seen.Add(member) || !options.Accepts(member))
                {
                    continue;
                }

                var status = _withOptions
                    ? TryLoad(invocation.Context, member, options.LoadOptions, true, out var tree)
                    : TryLoad(invocation.Context, member, out tree);
                if (status != DocumentStatus.Loaded)
                {
                    if (options.IgnoreErrors)
                    {
                        continue;
                    }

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
