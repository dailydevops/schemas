namespace NetEvolve.Schemas.XPath.Functions.Maps;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>map:entries</c> (Functions and Operators 4.0, baseline f0c99407): the entries of a map, each as a map of one entry, in entry order.</summary>
internal sealed class MapEntriesFunction : Xpath4MapFunction
{
    /// <summary>Initializes a new instance of the <see cref="MapEntriesFunction"/> class.</summary>
    public MapEntriesFunction()
        : base("entries", 1, OneItem) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var entries = RequireMap(invocation.Arguments[0]).Entries();
        var items = new XdmItem[entries.Length];
        for (var i = 0; i < items.Length; i++)
        {
            invocation.Context.Charge(1);
            items[i] = XdmItem.FromFunction(XdmMap.Empty.Put(entries[i].Key, entries[i].Value));
        }

        invocation.Result = XdmSequence.FromOwnedArray(items);
        return XPathEvaluationStatus.Ok;
    }
}
