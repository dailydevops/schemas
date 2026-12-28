namespace NetEvolve.Schemas.XPath.Functions.Strings;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:index-of-substring</c> (Functions and Operators 4.0): the positions, in code points and counted from one, at which the second
/// string occurs in the first, in ascending order. Occurrences may overlap, strings are compared code point by code point, and a zero-length
/// substring occurs at every position from one to the length plus one.
/// </summary>
internal sealed class IndexOfSubstringFunction : Xpath4TextFunction
{
    /// <summary>Initializes a new instance of the <see cref="IndexOfSubstringFunction"/> class.</summary>
    public IndexOfSubstringFunction()
        : base("index-of-substring", 2, 2, [OptionalString, OptionalString]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var text = Text(invocation.Arguments[0]);
        var value = Text(invocation.Arguments[1]);
        invocation.Context.Charge(text.Length + 1);
        var positions = default(XdmItemList);
        try
        {
            var codePoint = 1;
            for (var unit = 0; unit <= text.Length; codePoint++)
            {
                // Both strings are valid, so a match that starts at a code unit starts at the beginning of a code point.
                if (text.AsSpan(unit).StartsWith(value.AsSpan(), StringComparison.Ordinal))
                {
                    positions.Add(XdmItem.FromInteger(codePoint));
                }

                if (unit == text.Length)
                {
                    break;
                }

                _ = CodePoints.Next(text.AsSpan(), ref unit);
            }

            invocation.Result = XdmSequence.Create(positions.Items);
        }
        finally
        {
            positions.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }
}
