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
    public TraceFunction()
        : base("trace", 2, 2, [Items, Collation]) { }

    private TraceFunction(bool withoutLabel)
        : base("trace", 1, 1, [Items]) => _withoutLabel = withoutLabel;

    /// <summary>Creates <c>fn:trace#1</c>, which XPath 3.1 adds (Functions and Operators 3.1, 2.2.1) and which sends an empty label.</summary>
    /// <returns>The function.</returns>
    public static TraceFunction CreateWithoutLabel() => new(withoutLabel: true);

    /// <inheritdoc />
    public override XPathVersionMask Versions => _withoutLabel ? XPathVersionMask.V31 : XPathVersionMask.All;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var value = invocation.Arguments[0];
        var label = string.Empty;
        if (!_withoutLabel)
        {
            _ = invocation.Arguments[1][0].TryGetString(out label);
        }

        invocation.Context.Host.Trace?.Invoke(label!, value);
        invocation.Result = value;
        return XPathEvaluationStatus.Ok;
    }
}
