namespace NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Regexp;

using NetEvolve.Schemas.Xml.Regex.Operations;
using NetEvolve.Schemas.XPath.Functions.Regex;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The pattern and the flags of the EXSLT regular expression functions, mapped onto the regex engine of the XPath package (the
/// XPath dialect, which follows XML Schema regular expressions with the XPath additions such as <c>(?:</c> and lazy quantifiers).
/// </summary>
/// <remarks>
/// Limitations: the module names ECMAScript expressions; the XPath dialect is a different language, so constructs that only
/// ECMAScript has (look-ahead, <c>\b</c>, back references to a later group, <c>\w</c> shortcuts differ in detail) are
/// rejected as an invalid expression (FORX0002). The flags are <c>g</c> (all matches) and <c>i</c> (ignore case); any other letter
/// is ignored, as the module defines no other flag.
/// </remarks>
internal static class ExsltRegexpPattern
{
    /// <summary>Compiles a pattern; the engine caches it per pattern and flag set.</summary>
    /// <param name="pattern">The pattern.</param>
    /// <param name="flags">The EXSLT flags.</param>
    /// <param name="global">Whether the flag <c>g</c> is set.</param>
    /// <returns>The compiled expression.</returns>
    /// <exception cref="NetEvolve.Schemas.XPath.Errors.XPathException">The pattern is not valid in the XPath dialect (FORX0002).</exception>
    internal static RegexOperations Compile(string pattern, string flags, out bool global)
    {
        global = Has(flags, 'g');
        return PatternCache.Shared.Get(pattern, Has(flags, 'i') ? "i" : string.Empty, allowLiteral: false);
    }

    private static bool Has(string flags, char flag)
    {
        foreach (var letter in flags)
        {
            if (letter == flag)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reads a string argument; an empty sequence is the empty string.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <param name="index">The index; an absent argument is the empty string.</param>
    /// <returns>The text.</returns>
    internal static string Text(XdmSequence[] arguments, int index) =>
        index < arguments.Length
        && arguments[index].Count > 0
        && (arguments[index][0].TryGetString(out var text) || arguments[index][0].TryGetUntypedAtomic(out text))
            ? text!
            : string.Empty;
}
