namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:contains-token</c> (Functions and Operators 3.1, 5.6.2): whether any string of the input contains the token as one of its
/// whitespace-separated tokens. The token is stripped of leading and trailing whitespace first; a token that is empty then, or that
/// holds whitespace inside, matches nothing. The empty sequence gives false.
/// </summary>
/// <remarks>The optional collation argument is resolved through the collations of the static context (FOCH0002 when it is not registered) and decides when a token of the input equals the wanted one; the tokens are cut at whitespace in any collation.</remarks>
internal sealed class ContainsTokenFunction : Delta3Function, ICollationAware
{
    /// <summary>Initializes a new instance of the <see cref="ContainsTokenFunction"/> class.</summary>
    /// <param name="xpath4"><see langword="true"/> for the XPath 4.0 function, whose collation argument may be the empty sequence, which selects the default collation.</param>
    public ContainsTokenFunction(bool xpath4 = false)
        : base("contains-token", 2, 3, [StringItems, OneString, xpath4 ? OptionalString : OneString]) =>
        _xpath4 = xpath4;

    private readonly bool _xpath4;

    /// <inheritdoc />
    /// <remarks>The masks must not overlap, and the function of XPath 4.0 is registered first.</remarks>
    public override XPathVersionMask Versions =>
        _xpath4 ? XPathVersionMask.V40 : XPathVersionMask.V30 | XPathVersionMask.V31;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var collation = invocation.Collations.Resolve(invocation.Arguments, 2);

        _ = invocation.Arguments[1][0].TryGetString(out var token);
        var wanted = token.AsSpan();
        var position = 0;
        var found = false;
        if (WhitespaceTokens.Next(wanted, ref position, out var tokenStart, out var tokenLength))
        {
            // The wanted token is the one that remains after stripping; a second one inside it can never equal a token of the input.
            wanted = wanted.Slice(tokenStart, tokenLength);
            var more = WhitespaceTokens.Next(token.AsSpan(), ref position, out _, out _);
            var strings = invocation.Arguments[0];
            for (var i = 0; !more && !found && i < strings.Count; i++)
            {
                _ = strings[i].TryGetString(out var text);
                found = Contains(text.AsSpan(), wanted, collation);
            }
        }

        invocation.Result = XdmSequence.Create(XdmItem.FromBoolean(found));
        return XPathEvaluationStatus.Ok;
    }

    private static bool Contains(ReadOnlySpan<char> text, ReadOnlySpan<char> wanted, XPathCollation collation)
    {
        var position = 0;
        while (WhitespaceTokens.Next(text, ref position, out var start, out var length))
        {
            var token = text.Slice(start, length);
            if (
                ReferenceEquals(collation, CodepointCollation.Instance)
                    ? token.SequenceEqual(wanted)
                    : collation.AreEqual(token.ToString(), wanted.ToString())
            )
            {
                return true;
            }
        }

        return false;
    }
}
