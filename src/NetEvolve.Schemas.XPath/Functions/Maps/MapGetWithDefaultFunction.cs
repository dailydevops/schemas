namespace NetEvolve.Schemas.XPath.Functions.Maps;

using NetEvolve.Schemas.XPath.Api;

/// <summary><c>map:get</c> with a default (Functions and Operators 4.0): the value of a key, or the default when the map has no such key. Visible in XPath 4.0 only (#50, #2776).</summary>
internal sealed class MapGetWithDefaultFunction : Xpath4MapFunction
{
    /// <summary>Initializes a new instance of the <see cref="MapGetWithDefaultFunction"/> class.</summary>
    public MapGetWithDefaultFunction()
        : base("get", 3, OneItem, OneKey, AnyItems) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        invocation.Result = RequireMap(invocation.Arguments[0]).TryGet(invocation.Arguments[1][0], out var value)
            ? value
            : invocation.Arguments[2];
        return XPathEvaluationStatus.Ok;
    }
}
