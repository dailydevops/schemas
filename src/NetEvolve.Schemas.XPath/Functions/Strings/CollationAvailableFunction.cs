namespace NetEvolve.Schemas.XPath.Functions.Strings;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:collation-available</c> (Functions and Operators 4.0, 5.2.5): whether the collation URI is recognized. It asks the lookup that raises
/// FOCH0002 for the collation arguments of the other functions, so the two cannot disagree: the codepoint collation, the HTML ASCII
/// case-insensitive collation, the Unicode Collation Algorithm URIs that the engine parses, and the collations a host registered.
/// </summary>
internal sealed class CollationAvailableFunction : Xpath4TextFunction, ICollationAware
{
    /// <summary>Initializes a new instance of the <see cref="CollationAvailableFunction"/> class.</summary>
    public CollationAvailableFunction()
        : base("collation-available", 1, 1, [OneString]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        _ = invocation.Arguments[0][0].TryGetString(out var uri);
        invocation.Result = XdmSequence.Create(XdmItem.FromBoolean(invocation.Collations.IsAvailable(uri!)));
        return XPathEvaluationStatus.Ok;
    }
}
