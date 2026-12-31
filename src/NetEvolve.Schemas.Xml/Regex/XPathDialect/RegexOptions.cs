namespace NetEvolve.Schemas.Xml.Regex.XPathDialect;

using System;

/// <summary>The options of the XPath dialect, the letters of the <c>$flags</c> argument of the XPath regular expression functions.</summary>
/// <remarks>The flag <c>q</c> (Functions and Operators 3.0 and later) makes the pattern literal text; <c>x</c> is ignored under it, and <c>i</c> still applies. Whether a language version allows it is decided by the caller, not by the options.</remarks>
[Flags]
public enum RegexOptions
{
    /// <summary>No flag.</summary>
    None = 0,

    /// <summary><c>s</c>: dot-all mode, the wildcard matches a line break too.</summary>
    DotAll = 1,

    /// <summary><c>m</c>: multi-line mode, the anchors match at line bounds.</summary>
    MultiLine = 2,

    /// <summary><c>i</c>: case-insensitive mode.</summary>
    IgnoreCase = 4,

    /// <summary><c>x</c>: whitespace outside character classes is removed from the pattern.</summary>
    FreeSpacing = 8,

    /// <summary><c>q</c>: the pattern is literal text; every character matches itself, so no character is a metacharacter, and <see cref="FreeSpacing"/> is ignored. Defined by Functions and Operators 3.0 and later.</summary>
    Literal = 16,

    /// <summary>
    /// Full case folding for the flag <c>i</c>: a literal also matches the multi-character case folds of Unicode (for example
    /// <c>ss</c> and U+00DF). Effective only together with <see cref="IgnoreCase"/>, off by default, and set by the host only:
    /// there is no flag letter, because the Functions and Operators text defines case variants as single characters.
    /// </summary>
    FullCaseFolding = 32,

    /// <summary>
    /// <c>c</c>: comments mode (Functions and Operators 4.0): outside a character class, a <c>#</c> that no backslash escapes opens a comment
    /// that ends after the next <c>#</c> or at the end of the pattern, and the parser removes it. It is ignored under <see cref="Literal"/>.
    /// Whether a language version allows it is decided by the caller, not by the options.
    /// </summary>
    Comments = 64,
}
