namespace NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;

using System;
using NetEvolve.Schemas.XPath.Api;

/// <summary>A collation a host could register: ordinal, ignoring case.</summary>
internal sealed class CaseBlindCollation() : XPathCollation(UriText)
{
    internal const string UriText = "http://example.com/collations/case-blind";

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
