namespace NetEvolve.Schemas.XPath.Functions.Strings;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:graphemes</c> (Functions and Operators 4.0): the string split into extended grapheme clusters of Unicode Standard Annex 29,
/// one string each; the empty sequence for the zero-length string and for the empty sequence. The rules read the tables of the pinned
/// Unicode version (<see cref="GraphemeBreak"/>), not the data of the running platform.
/// </summary>
internal sealed class GraphemesFunction : Xpath4TextFunction
{
    /// <summary>Initializes a new instance of the <see cref="GraphemesFunction"/> class.</summary>
    public GraphemesFunction()
        : base("graphemes", 1, 1, [OptionalString]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var text = Text(invocation.Arguments[0]);
        if (text.Length == 0)
        {
            return XPathEvaluationStatus.Ok;
        }

        invocation.Context.Charge(text.Length);
        var parts = default(XdmItemList);
        try
        {
            var at = 0;
            while (at < text.Length)
            {
                var length = GraphemeBreak.ClusterLength(text.AsSpan(at));
                parts.Add(XdmItem.FromString(text.Substring(at, length)));
                at += length;
            }

            invocation.Result = XdmSequence.Create(parts.Items);
        }
        finally
        {
            parts.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }
}
