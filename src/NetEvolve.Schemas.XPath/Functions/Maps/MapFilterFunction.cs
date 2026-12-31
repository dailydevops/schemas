namespace NetEvolve.Schemas.XPath.Functions.Maps;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>map:filter</c> (Functions and Operators 4.0, baseline f0c99407): the entries of a map for which <c>$predicate($key, $value, $pos)</c> is true,
/// in the order of the source; <c>$pos</c> is the one-based position of the entry. The empty sequence counts as false, and a callback
/// with fewer than three parameters is called with the leading arguments only.
/// </summary>
internal sealed class MapFilterFunction : Xpath4MapFunction
{
    /// <summary>Initializes a new instance of the <see cref="MapFilterFunction"/> class.</summary>
    public MapFilterFunction()
        : base("filter", 2, OneItem, OneItem) { }

    /// <inheritdoc />
    /// <exception cref="XPathException">The predicate is no function item of arity three or lower, or it gives a value that is neither one <c>xs:boolean</c> nor empty (XPTY0004).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var map = RequireMap(invocation.Arguments[0]);
        var predicate = Callbacks.Require(invocation.Arguments[1], 3);

        var entries = map.Entries();
        var result = XdmMap.Empty;
        var kept = 0;
        var call = new XdmSequence[3];
        for (var i = 0; i < entries.Length; i++)
        {
            call[0] = XdmSequence.Create(entries[i].Key);
            call[1] = entries[i].Value;
            call[2] = XdmSequence.Create(XdmItem.FromInteger(i + 1));
            if (Callbacks.Truth(Callbacks.Call(predicate, invocation.Context, call), invocation.Context))
            {
                result = result.Put(entries[i].Key, entries[i].Value);
                kept++;
            }
        }

        invocation.Result = (kept == entries.Length ? map : result).ToSequence();
        return XPathEvaluationStatus.Ok;
    }
}
