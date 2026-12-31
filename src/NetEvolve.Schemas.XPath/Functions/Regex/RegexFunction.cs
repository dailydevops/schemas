namespace NetEvolve.Schemas.XPath.Functions.Regex;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Regex.Operations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Strings;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The base of <c>fn:matches</c>, <c>fn:replace</c>, and <c>fn:tokenize</c> (Functions and Operators 1.0, 7.6): the input, which an
/// empty sequence makes the zero-length string, the pattern, and the flags, which the shared <see cref="PatternCache"/> compiles. The
/// functions read the input through the <see cref="MatchSegmentEnumerator"/>.
/// </summary>
/// <remarks>
/// Limitations: the dialect is that of the XPath regular expressions of the Xml package; the flag <c>q</c> is valid only in the registration of XPath 3.0 and later, an
/// invalid flag (FORX0001), and a step ceiling of the regex engine ends a function with the engine code of
/// <see cref="RegexErrors.LimitExceeded"/>, although the specification defines an answer.
/// </remarks>
internal abstract class RegexFunction : TextFunction
{
    private readonly PatternCache _cache;
    private readonly XPathVersionMask _versions;

    /// <summary>Initializes a new instance of the <see cref="RegexFunction"/> class.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="minArity">The minimum number of arguments.</param>
    /// <param name="maxArity">The maximum number of arguments.</param>
    /// <param name="parameters">The declared parameter types.</param>
    /// <param name="cache">The cache of the compiled patterns.</param>
    /// <param name="versions">The language versions of this registration; a registration without XPath 2.0 accepts the flag <c>q</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="localName"/>, <paramref name="parameters"/>, or <paramref name="cache"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="localName"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The arity range is invalid, or the number of parameter types lies outside it.</exception>
    protected RegexFunction(
        string localName,
        int minArity,
        int maxArity,
        IReadOnlyList<XPathParameterType> parameters,
        PatternCache cache,
        XPathVersionMask versions = XPathVersionMask.All
    )
        : base(localName, minArity, maxArity, parameters)
    {
        ArgumentNullException.ThrowIfNull(cache);

        _cache = cache;
        _versions = versions;
    }

    /// <inheritdoc />
    public override XPathVersionMask Versions => _versions;

    /// <summary>Gets a value indicating whether this is the registration of XPath 4.0, whose functions follow the regular expression rules of Functions and Operators 4.0.</summary>
    internal bool IsXPath40 => _versions == XPathVersionMask.V40;

    /// <summary>Gets the cache of the compiled patterns.</summary>
    internal PatternCache Cache => _cache;

    /// <summary>Gets the type of the <c>$flags</c> parameter: <c>xs:string</c> before XPath 4.0, <c>xs:string?</c> from XPath 4.0 on, where the empty sequence stands for no flags.</summary>
    /// <param name="versions">The language versions of the registration.</param>
    /// <returns>The parameter type.</returns>
    protected static XPathParameterType FlagsType(XPathVersionMask versions) =>
        versions == XPathVersionMask.V40 ? OptionalString : OneString;

    /// <summary>Gets the operations of a pattern and its flags; the flag <c>q</c> is valid when this registration is not one of XPath 2.0.</summary>
    /// <param name="pattern">The pattern.</param>
    /// <param name="flags">The flag letters, the empty string for none.</param>
    /// <returns>The operations.</returns>
    /// <exception cref="XPathException">A flag is invalid (FORX0001), the pattern is invalid (FORX0002), or it exceeds a limit of the regex engine.</exception>
    internal RegexOperations Compile(string pattern, string flags) =>
        _cache.Get(pattern, flags, (_versions & XPathVersionMask.V20) == XPathVersionMask.None, IsXPath40);

    /// <summary>Gets the operations of the pattern of a call: the second argument, with the flags at <paramref name="flagsIndex"/> when the call has them.</summary>
    /// <param name="arguments">The converted arguments of the call.</param>
    /// <param name="flagsIndex">The position of the flags argument.</param>
    /// <returns>The operations.</returns>
    /// <exception cref="XPathException">A flag is invalid (FORX0001), the pattern is invalid (FORX0002), or it exceeds a limit of the regex engine.</exception>
    protected RegexOperations Compile(ReadOnlySpan<XdmSequence> arguments, int flagsIndex) =>
        Compile(Text(arguments[1]), flagsIndex < arguments.Length ? Text(arguments[flagsIndex]) : string.Empty);
}
