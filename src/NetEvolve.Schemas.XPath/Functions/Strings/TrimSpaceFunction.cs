namespace NetEvolve.Schemas.XPath.Functions.Strings;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;

/// <summary>
/// <c>fn:trim-space</c> (Functions and Operators 4.0): the argument without leading or trailing white space, or without one of the two
/// when the <c>side</c> option says so (<c>start</c>, <c>end</c>, or <c>both</c>, the default). White space is the four characters of XML; inner
/// white space is untouched. Without a value argument the string value of the context item is trimmed.
/// </summary>
internal sealed class TrimSpaceFunction : Xpath4TextFunction
{
    private static readonly string[] OptionNames = ["side"];

    /// <summary>Initializes a new instance of the <see cref="TrimSpaceFunction"/> class.</summary>
    public TrimSpaceFunction()
        : base("trim-space", 0, 2, [OptionalAtomic, OptionalMap]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var options = ReadOptions(ref invocation, 1, OptionNames);
        var start = true;
        var end = true;
        if (options[0] is { } side)
        {
            switch (OptionString(side, invocation.Context))
            {
                case "start":
                    end = false;
                    break;
                case "end":
                    start = false;
                    break;
                case "both":
                    break;
                default:
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }

        var text =
            invocation.Arguments.Length == 0 ? ContextText(ref invocation)
            : invocation.Arguments[0].IsEmpty ? string.Empty
            : StringFunction.OfAtomic(invocation.Arguments[0][0]);
        var first = 0;
        var last = text.Length;
        while (start && first < last && WhitespaceNormalizer.IsXmlSpace(text[first]))
        {
            first++;
        }

        while (end && last > first && WhitespaceNormalizer.IsXmlSpace(text[last - 1]))
        {
            last--;
        }

        Return(ref invocation, first == 0 && last == text.Length ? text : text.Substring(first, last - first));
        return XPathEvaluationStatus.Ok;
    }
}
