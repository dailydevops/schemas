namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

/// <summary>A <c>collection</c> element: the documents <c>fn:collection</c> returns for a collection URI.</summary>
/// <param name="Uri">The collection URI; empty for the default collection.</param>
/// <param name="Sources">The member documents in order. Limitation: a <c>query</c> member is not evaluated.</param>
internal sealed record Qt3Collection(string Uri, IReadOnlyList<Qt3Source> Sources)
{
    /// <summary>The URI the default collection is declared under, since a collection URI has to be absolute.</summary>
    public const string DefaultUri = "urn:qt3:default-collection";

    /// <summary>Gets the URI of the collection in the dynamic context.</summary>
    public string ContextUri => Uri.Length == 0 ? DefaultUri : Uri;
}
