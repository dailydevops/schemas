namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>fn:trace</c> (Functions and Operators 1.0, 3.2.1): the value of the first argument, unchanged. The label goes to the trace slot
/// of the host (<see cref="Abstractions.XPathHostSlots"/>) when it is set, and nowhere otherwise; the destination is
/// implementation-dependent.
/// </summary>
internal sealed class TraceFunction : SequenceFunction
{
    private readonly bool _withoutLabel;

    /// <summary>Initializes a new instance of the <see cref="TraceFunction"/> class, the function of two arguments.</summary>
    /// <param name="xpath4"><see langword="true"/> for the XPath 4.0 function, whose label may be the empty sequence, which stands for the zero-length string.</param>
    public TraceFunction(bool xpath4 = false)
        : this(withoutLabel: false, xpath4) { }

    private readonly bool _xpath4;

    private TraceFunction(bool withoutLabel, bool xpath4)
        : base(
            "trace",
            withoutLabel ? 1 : 2,
            withoutLabel ? 1 : 2,
            withoutLabel ? [Items] : [Items, xpath4 ? OptionalString : Collation]
        )
    {
        _withoutLabel = withoutLabel;
        _xpath4 = xpath4;
    }

    /// <summary>Creates <c>fn:trace#1</c>, which XPath 3.1 adds (Functions and Operators 3.1, 2.2.1) and which sends an empty label.</summary>
    /// <returns>The function.</returns>
    public static TraceFunction CreateWithoutLabel() => new(withoutLabel: true, xpath4: false);

    /// <inheritdoc />
    /// <remarks>The masks of the two-argument functions must not overlap, and the function of XPath 4.0 is registered first.</remarks>
    public override XPathVersionMask Versions =>
        _withoutLabel ? XPathVersionMask.V31
        : _xpath4 ? XPathVersionMask.V40
        : XPathVersionMask.All & ~XPathVersionMask.V40;

    private static string ReadString(in Xdm.Values.XdmSequence argument)
    {
        _ = argument[0].TryGetString(out var text);
        return text!;
    }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var value = invocation.Arguments[0];
        var label = string.Empty;
        if (!_withoutLabel)
        {
            label = invocation.Arguments[1].IsEmpty ? string.Empty : ReadString(invocation.Arguments[1]);
        }

        invocation.Context.Host.Trace?.Invoke(label!, value);
        invocation.Result = value;
        return XPathEvaluationStatus.Ok;
    }
}
