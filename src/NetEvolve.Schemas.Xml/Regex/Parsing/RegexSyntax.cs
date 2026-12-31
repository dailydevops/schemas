namespace NetEvolve.Schemas.Xml.Regex.Parsing;

using System.Runtime.InteropServices;
using NetEvolve.Schemas.Xml.Regex.Contracts;
using NetEvolve.Schemas.Xml.Regex.XPathDialect;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>The parse-time parameters of a pattern: the dialect, the name edition behind <c>\i \I \c \C</c>, and the flags.</summary>
/// <remarks><see langword="default"/> is the XSD dialect with the Second Edition name characters and no flags; the XSD pattern facet passes the Fifth Edition in both XSD modes. The XSD dialect has no flags.</remarks>
[StructLayout(LayoutKind.Auto)]
public readonly record struct RegexSyntax
{
    /// <summary>Initializes a new instance of the <see cref="RegexSyntax"/> struct without flags.</summary>
    /// <param name="dialect">The dialect.</param>
    /// <param name="names">The name edition behind <c>\i \I \c \C</c>: the XSD pattern facet passes the Fifth Edition in both XSD modes, the XPath functions the Second Edition, and XPath 4.0 the Fifth Edition.</param>
    public RegexSyntax(RegexDialect dialect, NameEdition names)
        : this(dialect, names, RegexOptions.None) { }

    /// <summary>Initializes a new instance of the <see cref="RegexSyntax"/> struct.</summary>
    /// <param name="dialect">The dialect.</param>
    /// <param name="names">The name edition behind <c>\i \I \c \C</c>: the XSD pattern facet passes the Fifth Edition in both XSD modes, the XPath functions the Second Edition, and XPath 4.0 the Fifth Edition.</param>
    /// <param name="options">The options; only the XPath dialect has flags, any flag with the XSD dialect is <see cref="RegexError.InvalidFlag"/>.</param>
    public RegexSyntax(RegexDialect dialect, NameEdition names, RegexOptions options)
    {
        Dialect = dialect;
        Names = names;
        Options = options;
        LegacyUnicode = false;
        Xsd11Classes = false;
    }

    // The XPath dialect with the syntax of XPath 4.0 (word boundaries, lookaround assertions, and a hyphen between the members of a character class) or without it.
    internal RegexSyntax(RegexDialect dialect, NameEdition names, RegexOptions options, bool xpath40)
        : this(dialect, names, options) => Xpath40 = xpath40;

    internal RegexSyntax(RegexDialect dialect, NameEdition names, bool legacyUnicode, bool anchors = false)
        : this(dialect, names, RegexOptions.None)
    {
        Anchors = anchors;
        LegacyUnicode = legacyUnicode;
        Xsd11Classes = dialect == RegexDialect.Xsd && !legacyUnicode;
    }

    /// <summary>Gets the dialect.</summary>
    public RegexDialect Dialect { get; }

    /// <summary>Gets the name edition behind <c>\i \I \c \C</c>.</summary>
    public NameEdition Names { get; }

    /// <summary>Gets the flags.</summary>
    public RegexOptions Options { get; }

    // XSD 1.0 mode: category and block escapes follow Unicode 3.1 instead of the pinned current version. Not public API;
    // only the XSD pattern facet sets it.
    internal bool LegacyUnicode { get; }

    // XSD 1.1 mode of the XSD pattern facet: a hyphen may stand between the members of a character class, and a block name that
    // is not known stands for all characters (Datatypes 1.1, appendix G). Not public API. XPath 4.0 takes the hyphen rule alone, from Xpath40.
    internal bool Xsd11Classes { get; }

    // The XSD dialect reads ^ and $ outside a character class as anchors (switch AcceptPatternAnchors). Not public API.
    internal bool Anchors { get; }

    // The regular expression syntax of XPath 4.0 (Functions and Operators 4.0): the word boundaries \b and \B, the lookahead and lookbehind
    // assertions, and no quantifier after an assertion. Only the XPath dialect reads it; it is off for every earlier language version. Not public API.
    internal bool Xpath40 { get; }
}
