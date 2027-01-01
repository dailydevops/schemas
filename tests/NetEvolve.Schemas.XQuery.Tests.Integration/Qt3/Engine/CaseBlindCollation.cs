namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Engine;

using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The host collation <c>http://www.w3.org/2010/09/qt-fots-catalog/collation/caseblind</c> of the QT3 catalog: strings compare ordinally with case ignored,
/// and the substring operations follow the same rule. The runner registers it for a case whose environment lists it.
/// </summary>
/// <param name="uri">The collation URI.</param>
internal sealed class CaseBlindCollation(string uri) : XPathCollation(uri)
{
    /// <summary>The URI of the collation in the catalog.</summary>
    public const string CatalogUri = "http://www.w3.org/2010/09/qt-fots-catalog/collation/caseblind";

    public override int Compare(string first, string second) =>
        string.Compare(first, second, StringComparison.OrdinalIgnoreCase);

    public override bool StartsWith(ReadOnlySpan<char> text, ReadOnlySpan<char> value) =>
        text.StartsWith(value, StringComparison.OrdinalIgnoreCase);

    public override bool EndsWith(ReadOnlySpan<char> text, ReadOnlySpan<char> value) =>
        text.EndsWith(value, StringComparison.OrdinalIgnoreCase);

    public override bool TryFind(ReadOnlySpan<char> text, ReadOnlySpan<char> value, out int index, out int length)
    {
        index = text.IndexOf(value, StringComparison.OrdinalIgnoreCase);
        length = value.Length;
        return index >= 0;
    }
}
