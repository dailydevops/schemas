namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Functions.Arrays;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:generate</c> (Functions and Operators 4.0): <c>$init</c>, then the result of <c>$step($state, $pos)</c> for each state until the
/// step gives the empty sequence. The result is a lazy sequence, because it may be unbounded.
/// </summary>
/// <remarks>
/// Every item charges one unit of the work budget, and a source that reaches <see cref="XPathLimits.MaxSequenceSize"/> items ends with XP0004.
/// Limitation: the step is called while the sequence is read, and a reader that keeps nothing calls it again on the next read, so a step that
/// constructs nodes gives new ones then.
/// </remarks>
internal sealed class GenerateFunction : Xpath4SequenceFunction
{
    private static readonly XPathParameterType One = new(XPathItemType.Item, Occurrence.ExactlyOne);

    /// <summary>Initializes a new instance of the <see cref="GenerateFunction"/> class.</summary>
    public GenerateFunction()
        : base("generate", 2, 2, [One, One]) { }

    /// <inheritdoc />
    /// <exception cref="XPathException">The step is no function item of arity two or lower (XPTY0004).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var step = Callbacks.Require(invocation.Arguments[1], 2);
        invocation.Result = CapturedSlots.Lazy(
            States(invocation.Arguments[0][0], step, invocation.Context),
            invocation.Context
        );
        return XPathEvaluationStatus.Ok;
    }

    private static IEnumerable<XdmItem> States(XdmItem state, XdmFunction step, XPathEvaluationContext context)
    {
        var limit = context.Limits.MaxSequenceSize;
        var arguments = new XdmSequence[2];
        for (var position = 1; ; position++)
        {
            context.Charge(1);
            yield return state;

            arguments[0] = XdmSequence.Create(state);
            arguments[1] = XdmSequence.Create(XdmItem.FromInteger(position));
            var next = Callbacks.Call(step, context, arguments);
            if (next.IsEmpty)
            {
                yield break;
            }

            if (next.Count != 1)
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            if (position >= limit)
            {
                throw XPathLimitErrors.SequenceSize(limit, new SourceSpan(-1, 0));
            }

            state = next[0];
        }
    }
}
