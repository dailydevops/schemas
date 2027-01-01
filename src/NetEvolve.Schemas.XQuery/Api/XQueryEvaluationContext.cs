namespace NetEvolve.Schemas.XQuery.Api;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The dynamic context of an evaluation. Not thread-safe and reusable; one evaluation at a time.</summary>
public sealed class XQueryEvaluationContext : IDisposable
{
    /// <summary>Initializes a new instance of the <see cref="XQueryEvaluationContext"/> class.</summary>
    public XQueryEvaluationContext() =>
        Inner.Limits = Inner.Limits.WithMaxRecursionDepth(XPathLimits.MaxRecursionDepthCeiling);

    internal XPathEvaluationContext Inner { get; } = new();

    /// <summary>Gets the values of the variables of the host and of the external variables of the query.</summary>
    public XPathVariables Variables => Inner.Variables;

    /// <summary>Gets or sets the resolver for external resources; <see langword="null"/> denies them.</summary>
    public IXPathResourceResolver? ResourceResolver
    {
        get => Inner.ResourceResolver;
        set => Inner.ResourceResolver = value;
    }

    /// <summary>Gets or sets a value indicating whether XML parsing functions may resolve external general entities.</summary>
    public bool AllowExternalEntities
    {
        get => Inner.AllowExternalEntities;
        set => Inner.AllowExternalEntities = value;
    }

    /// <summary>Gets the collections of <c>fn:collection</c> by URI.</summary>
    public IDictionary<string, IReadOnlyList<string>> AvailableCollections => Inner.AvailableCollections;

    /// <summary>Gets or sets the URI of the default collection.</summary>
    public string? DefaultCollection
    {
        get => Inner.DefaultCollection;
        set => Inner.DefaultCollection = value;
    }

    /// <summary>Gets or sets the most external resources one evaluation reads; the default is 16.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is below 1.</exception>
    public int MaxExternalResources
    {
        get => Inner.MaxExternalResources;
        set => Inner.MaxExternalResources = value;
    }

    /// <summary>Gets or sets the deepest nesting of function calls and variable initializations, from 1 to 200; the default is 200.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is out of range.</exception>
    public int MaxRecursionDepth
    {
        get => Inner.Limits.MaxRecursionDepth;
        set => Inner.Limits = Inner.Limits.WithMaxRecursionDepth(value);
    }

    /// <summary>Gets or sets the work budget; <see langword="null"/>, the default, is unbounded.</summary>
    public XPathWorkBudget? WorkBudget
    {
        get => Inner.WorkBudget;
        set => Inner.WorkBudget = value;
    }

    /// <summary>Gets or sets the token that cancels an evaluation.</summary>
    public CancellationToken CancellationToken
    {
        get => Inner.CancellationToken;
        set => Inner.CancellationToken = value;
    }

    /// <summary>Gets or sets the typed document that supplies the type annotations and typed values of the nodes of a source the host has validated against a schema; <see langword="null"/>, the default, processes every node as untyped.</summary>
    /// <remarks>
    /// The engine only reads the annotations. It loads no schema and validates nothing itself, so a query reads a typed source only when the host hands one in.
    /// <c>validate</c> stays rejected, and <c>import schema</c> is rejected unless the static context has a schema resolver. With <c>declare construction preserve</c>, copying a node whose typed value is namespace-sensitive
    /// (<c>xs:QName</c> or <c>xs:NOTATION</c>) without its namespace bindings is the error XQTY0086. The value stays through <see cref="Reset"/>.
    /// </remarks>
    public IXPathTypedDocument? TypedDocument
    {
        get => Inner.TypedDocument;
        set => Inner.TypedDocument = value;
    }

    /// <summary>Sets the context item.</summary>
    /// <param name="item">The item.</param>
    /// <param name="position">The context position.</param>
    /// <param name="size">The context size.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="position"/> is below 1, or <paramref name="size"/> is below <paramref name="position"/>.</exception>
    /// <exception cref="ObjectDisposedException">The context is disposed.</exception>
    public void SetContextItem(in XdmItem item, int position = 1, int size = 1) =>
        Inner.SetContextItem(in item, position, size);

    /// <summary>Clears the context item and the variables.</summary>
    /// <exception cref="ObjectDisposedException">The context is disposed.</exception>
    public void Reset() => Inner.Reset();

    /// <inheritdoc />
    public void Dispose() => Inner.Dispose();
}
