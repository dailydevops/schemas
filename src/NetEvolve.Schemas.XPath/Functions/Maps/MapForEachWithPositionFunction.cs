namespace NetEvolve.Schemas.XPath.Functions.Maps;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Functions.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>map:for-each</c> as Functions and Operators 4.0 declares it: the action is <c>fn($key, $value, $pos)</c> and may declare fewer parameters.
/// It comes before the XPath 3.1 function in the catalog, so XPath 4.0 resolves it first; XPath 3.1 does not see it (#50, #2776).
/// </summary>
internal sealed class MapForEachWithPositionFunction : Xpath4MapFunction
{
    /// <summary>Initializes a new instance of the <see cref="MapForEachWithPositionFunction"/> class.</summary>
    public MapForEachWithPositionFunction()
        : base("for-each", 2, OneItem, OneItem) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var map = RequireMap(invocation.Arguments[0]);
        var action = Callbacks.Require(invocation.Arguments[1], 3);
        var results = default(XdmItemList);
        try
        {
            var call = new XdmSequence[3];
            var entries = map.Entries();
            for (var i = 0; i < entries.Length; i++)
            {
                call[0] = XdmSequence.Create(entries[i].Key);
                call[1] = entries[i].Value;
                call[2] = XdmSequence.Create(XdmItem.FromInteger(i + 1));
                foreach (var item in Callbacks.Call(action, invocation.Context, call))
                {
                    results.Add(item);
                }
            }

            invocation.Result = XdmSequence.Create(results.Items);
        }
        finally
        {
            results.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }
}
