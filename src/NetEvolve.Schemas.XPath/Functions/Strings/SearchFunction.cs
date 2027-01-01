namespace NetEvolve.Schemas.XPath.Functions.Strings;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;

/// <summary>
/// The base of the functions that look for one string in another (Functions and Operators 1.0, 7.5): two string arguments, which an
/// empty sequence makes the zero-length string, and an optional collation, which the collations of the static context resolve (FOCH0002 when it
/// is not registered). The codepoint collation compares code points, which an ordinal comparison of the code units does as well for valid
/// strings, and which allocates nothing; any other collation does the matching itself.
/// </summary>
internal abstract class SearchFunction : TextFunction, ICollationAware
{
    /// <summary>Initializes a new instance of the <see cref="SearchFunction"/> class.</summary>
    /// <param name="localName">The local name.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="localName"/> is <see langword="null"/>.</exception>
    /// <exception cref="System.ArgumentException"><paramref name="localName"/> is empty.</exception>
    /// <param name="xpath4"><see langword="true"/> for the XPath 4.0 function, whose collation argument may be the empty sequence, which selects the default collation.</param>
    protected SearchFunction(string localName, bool xpath4 = false)
        : base(localName, 2, 3, [OptionalString, OptionalString, xpath4 ? OptionalString : OneString]) =>
        _xpath4 = xpath4;

    private readonly bool _xpath4;

    /// <inheritdoc />
    /// <remarks>The masks must not overlap, and the function of XPath 4.0 is registered first.</remarks>
    public sealed override XPathVersionMask Versions =>
        _xpath4 ? XPathVersionMask.V40 : XPathVersionMask.All & ~XPathVersionMask.V40;

    /// <inheritdoc />
    public sealed override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var collation = invocation.Collations.Resolve(invocation.Arguments, 2);
        var text = Text(invocation.Arguments[0]);
        var value = Text(invocation.Arguments[1]);
        if (ReferenceEquals(collation, CodepointCollation.Instance))
        {
            Search(ref invocation, text, value);
        }
        else
        {
            Search(ref invocation, text, value, collation);
        }

        return XPathEvaluationStatus.Ok;
    }

    /// <summary>Looks for the value in the text and sets the result.</summary>
    /// <param name="invocation">The call.</param>
    /// <param name="text">The first argument.</param>
    /// <param name="value">The second argument.</param>
    protected abstract void Search(ref XPathFunctionCall invocation, string text, string value);

    /// <summary>Looks for the value in the text under a collation other than the codepoint collation and sets the result.</summary>
    /// <param name="invocation">The call.</param>
    /// <param name="text">The first argument.</param>
    /// <param name="value">The second argument.</param>
    /// <param name="collation">The collation.</param>
    protected abstract void Search(
        ref XPathFunctionCall invocation,
        string text,
        string value,
        XPathCollation collation
    );
}
