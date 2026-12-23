namespace NetEvolve.Schemas.XPath.Functions.Maps;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>map:empty</c> (Functions and Operators 4.0, baseline f0c99407): whether a map has no entries, that is, whether <c>map:size($map) eq 0</c>.</summary>
internal sealed class MapEmptyFunction : Xpath4MapFunction
{
    /// <summary>Initializes a new instance of the <see cref="MapEmptyFunction"/> class.</summary>
    public MapEmptyFunction()
        : base("empty", 1, OneItem) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        invocation.Result = XdmSequence.Create(XdmItem.FromBoolean(RequireMap(invocation.Arguments[0]).Count == 0));
        return XPathEvaluationStatus.Ok;
    }
}
