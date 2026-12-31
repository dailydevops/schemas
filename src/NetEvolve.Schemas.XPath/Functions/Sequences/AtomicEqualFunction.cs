namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:atomic-equal</c> (Functions and Operators 4.0, 2.2.1): whether two atomic items are equal under the rules that compare the keys
/// of a map. It raises no error, depends on no context, and finds NaN equal to NaN. The comparison is <see cref="MapKeys.SameKey(in XdmItem, in XdmItem)"/>, except
/// that <c>xs:hexBinary</c> and <c>xs:base64Binary</c> values compare by their octets (the change of the draft of 2025-08-19); the keys of
/// a map keep the rule of XPath 3.1, so a map in an older version does not change.
/// </summary>
internal sealed class AtomicEqualFunction : Xpath4SequenceFunction
{
    private static readonly XPathParameterType One = new(XPathItemType.AnyAtomic, Occurrence.ExactlyOne);

    /// <summary>Initializes a new instance of the <see cref="AtomicEqualFunction"/> class.</summary>
    public AtomicEqualFunction()
        : base("atomic-equal", 2, 2, [One, One]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var left = invocation.Arguments[0][0];
        var right = invocation.Arguments[1][0];
        var equal =
            left.TryGetBinary(out var a) && right.TryGetBinary(out var b)
                ? a.Equals(b)
                : MapKeys.SameKey(in left, in right);
        invocation.Result = XdmSequence.Create(XdmItem.FromBoolean(equal));
        return XPathEvaluationStatus.Ok;
    }
}
