namespace NetEvolve.Schemas.XPath.Abstractions;

using System;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Xml.Model;

/// <summary>
/// An absolute static base URI as text, which has no length limit, unlike <see cref="Uri"/> on some runtimes. The default value
/// is no base URI; a relative URI counts as none.
/// </summary>
internal readonly record struct StaticBase
{
    private StaticBase(string text, string collationText)
    {
        Text = text;
        CollationText = collationText;
    }

    /// <summary>Gets the base URI as written, <see langword="null"/> for none.</summary>
    internal string? Text { get; }

    /// <summary>Gets the form that a relative collation URI is resolved against: an implicit file path has its <see langword="file"/> URI here.</summary>
    internal string? CollationText { get; }

    public static implicit operator StaticBase(Uri? uri)
    {
        if (uri is not { IsAbsoluteUri: true })
        {
            return default;
        }

        // An implicit file path does not start with its scheme as written (a drive letter is not one).
        var written = uri.OriginalString;
        return new StaticBase(
            written,
            written.StartsWith(uri.Scheme + ":", StringComparison.OrdinalIgnoreCase) ? written : uri.AbsoluteUri
        );
    }

    /// <summary>Gets the base of a URI given as text; a text without a scheme is no base URI.</summary>
    /// <param name="text">The URI, or <see langword="null"/>.</param>
    /// <returns>The base.</returns>
    internal static StaticBase Of(string? text) =>
        UriReference.IsAbsolute(text)
            ? new StaticBase(text!, ((StaticBase)XmlDocumentTree.ViewOf(text)).CollationText ?? text!)
            : default;
}
