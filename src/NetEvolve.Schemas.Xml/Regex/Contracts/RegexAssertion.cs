namespace NetEvolve.Schemas.Xml.Regex.Contracts;

// The kinds of the zero-width assertions of the XPath 4.0 syntax beyond the two anchors of RegexAnchor, stored in the value of an
// anchor node. The kinds are not public API: the public enumeration stays as it is, and a tree of an earlier language version has none of them.
internal static class RegexAssertion
{
    internal const int WordBoundary = 2;
    internal const int NotWordBoundary = 3;
    internal const int LookAhead = 4;
    internal const int NegativeLookAhead = 5;
    internal const int LookBehind = 6;
    internal const int NegativeLookBehind = 7;

    internal static bool IsLook(int kind) => kind >= LookAhead;

    internal static bool IsNegative(int kind) => kind is NegativeLookAhead or NegativeLookBehind;

    internal static bool IsBehind(int kind) => kind is LookBehind or NegativeLookBehind;
}
