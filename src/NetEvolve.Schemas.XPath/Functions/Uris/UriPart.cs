namespace NetEvolve.Schemas.XPath.Functions.Uris;

/// <summary>The part of a URI that <see cref="UriText.Encode"/> encodes for.</summary>
internal enum UriPart
{
    /// <summary>A path segment: the space, control characters, and <c>% / ? # [ ]</c>.</summary>
    Path,

    /// <summary>A key or a value of the query: the space, control characters, and <c>% = &amp; # + [ ]</c>.</summary>
    Query,

    /// <summary>The fragment: the space, control characters, and <c>% # [ ]</c>.</summary>
    Fragment,
}
