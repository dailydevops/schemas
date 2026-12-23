namespace NetEvolve.Schemas.XPath.Functions.Strings;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:characters</c> (Functions and Operators 4.0, 5.9): the string split into one string per character (code point, not code unit);
/// the empty sequence for the zero-length string and for the empty sequence.
/// </summary>
internal sealed class CharactersFunction : Xpath4TextFunction
{
    /// <summary>Initializes a new instance of the <see cref="CharactersFunction"/> class.</summary>
    public CharactersFunction()
        : base("characters", 1, 1, [OptionalString]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var text = Text(invocation.Arguments[0]);
        if (text.Length == 0)
        {
            return XPathEvaluationStatus.Ok;
        }

        invocation.Context.Charge(text.Length);
        var parts = new List<XdmItem>(text.Length);
        var at = 0;
        while (at < text.Length)
        {
            var start = at;
            _ = CodePoints.Next(text.AsSpan(), ref at);
            parts.Add(XdmItem.FromString(text.Substring(start, at - start)));
        }

        invocation.Result = XdmSequence.FromOwnedArray(parts.ToArray());
        return XPathEvaluationStatus.Ok;
    }
}
