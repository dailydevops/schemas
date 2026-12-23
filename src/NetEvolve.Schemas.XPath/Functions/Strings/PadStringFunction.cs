namespace NetEvolve.Schemas.XPath.Functions.Strings;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:pad-string</c> (Functions and Operators 4.0): the value, as a string, extended to a number of characters (code points) with the
/// <c>padding</c> option (default one space), repeated and cut on the right to the length needed. The <c>side</c> option says where the
/// padding goes: <c>end</c> (default), <c>start</c>, or <c>both</c> (the extra character of an odd count goes to the end, and each run is
/// formed on its own). A value that is long enough is returned as it is: the function never truncates. A zero-length padding is FORG0001
/// even when nothing needs padding. A result above the string length limit is XP0006, before it is built.
/// </summary>
internal sealed class PadStringFunction : Xpath4TextFunction
{
    private const int InitialBuffer = 256;
    private static readonly string[] OptionNames = ["padding", "side"];

    /// <summary>Initializes a new instance of the <see cref="PadStringFunction"/> class.</summary>
    public PadStringFunction()
        : base("pad-string", 2, 3, [OptionalAtomic, OneInteger, OptionalMap]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var options = ReadOptions(ref invocation, 2, OptionNames);
        var padding = options[0] is { } given ? OptionString(given, invocation.Context) : " ";
        var side = options[1] is { } chosen ? OptionString(chosen, invocation.Context) : "end";
        if (side is not ("start" or "end" or "both"))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (padding.Length == 0)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FORG0001);
        }

        var text = invocation.Arguments[0].IsEmpty ? string.Empty : StringFunction.OfAtomic(invocation.Arguments[0][0]);
        var length = ReadLength(invocation.Arguments[1][0]);
        var present = CodePoints.Count(text.AsSpan());
        if (length <= present)
        {
            Return(ref invocation, text);
            return XPathEvaluationStatus.Ok;
        }

        var missing = length - present;
        var limits = invocation.Context.Limits;
        limits.ThrowIfStringTooLong(text.Length + missing, new SourceSpan(-1, 0));
        var before = side switch
        {
            "start" => missing,
            "both" => missing / 2,
            _ => 0,
        };
        Span<char> initial = stackalloc char[InitialBuffer];
        var builder = new TextBuilder(initial, limits);
        try
        {
            AppendPadding(ref builder, padding, before);
            builder.Append(text);
            AppendPadding(ref builder, padding, missing - before);
            Return(ref invocation, builder.ToString());
            return XPathEvaluationStatus.Ok;
        }
        finally
        {
            builder.Dispose();
        }
    }

    // An integer beyond 64 bits is far below zero or far above any string that can be built.
    private static long ReadLength(in XdmItem item) =>
        item.TryGetInteger(out var length) ? length
        : item.TryGetBigInteger(out var wide) && wide.Sign < 0 ? long.MinValue
        : long.MaxValue;

    // The padding repeated and cut after the given number of code points.
    private static void AppendPadding(ref TextBuilder builder, string padding, long count)
    {
        var at = 0;
        for (long i = 0; i < count; i++)
        {
            if (at >= padding.Length)
            {
                at = 0;
            }

            var start = at;
            _ = CodePoints.Next(padding.AsSpan(), ref at);
            builder.Append(padding.AsSpan(start, at - start));
        }
    }
}
