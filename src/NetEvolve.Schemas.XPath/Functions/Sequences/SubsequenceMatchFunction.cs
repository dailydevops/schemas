namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:starts-with-subsequence</c>, <c>fn:ends-with-subsequence</c>, and <c>fn:contains-subsequence</c> (Functions and Operators 4.0,
/// 2.2.9, 2.2.7, and 2.2.3): whether the input starts with, ends with, or contains the subsequence as consecutive items, when the items are compared
/// by a callback of two items that gives <c>xs:boolean</c> or the empty sequence, which counts as false; the default is
/// <c>fn:deep-equal#2</c> in the default collation. An empty subsequence matches every input.
/// </summary>
/// <remarks>
/// A function item of arity two, one, or zero is accepted, as the function coercion of the draft allows: the arguments that it does not
/// declare are dropped. A function item of a higher arity is XPTY0004.
/// </remarks>
internal sealed class SubsequenceMatchFunction : Xpath4SequenceFunction, ICollationAware
{
    private static readonly XPathParameterType OptionalFunction = new(XPathItemType.Item, Occurrence.ZeroOrOne);

    private readonly Mode _mode;

    /// <summary>Where the subsequence has to be found.</summary>
    public enum Mode
    {
        /// <summary>At the start of the input.</summary>
        Start,

        /// <summary>At the end of the input.</summary>
        End,

        /// <summary>Anywhere in the input.</summary>
        Contains,
    }

    /// <summary>Initializes a new instance of the <see cref="SubsequenceMatchFunction"/> class.</summary>
    /// <param name="mode">Where the subsequence has to be found.</param>
    public SubsequenceMatchFunction(Mode mode)
        : base(NameOf(mode), 2, 3, [Items, Items, OptionalFunction]) => _mode = mode;

    /// <inheritdoc />
    /// <exception cref="XPathException">The callback is no function item of arity two or lower, or it gives a value that is neither one <c>xs:boolean</c> nor empty (XPTY0004).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var subsequence = invocation.Arguments[1];

        XdmFunction? compare = null;
        if (invocation.Arguments.Length > 2 && !invocation.Arguments[2].IsEmpty)
        {
            compare =
                invocation.Arguments[2][0].TryGetFunction(out var function) && function!.Arity <= 2
                    ? function
                    : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        // Without a callback the items are compared as fn:deep-equal does in the default collation (an index past the arguments selects it).
        var collation = compare is null ? invocation.Collations.Resolve(invocation.Arguments, int.MaxValue) : null;
        var matcher = new Matcher(invocation.Context, compare, collation, input, subsequence);
        var found = matcher.Find(_mode);
        invocation.Result = XdmSequence.Create(XdmItem.FromBoolean(found));
        return XPathEvaluationStatus.Ok;
    }

    private readonly struct Matcher(
        XPathEvaluationContext context,
        XdmFunction? compare,
        XPathCollation? collation,
        XdmSequence input,
        XdmSequence subsequence
    )
    {
        private readonly XdmSequence[] _arguments = new XdmSequence[2];

        public bool Find(Mode mode)
        {
            var length = subsequence.Count;
            var last = input.Count - length;
            switch (mode)
            {
                case Mode.Start:
                    return last >= 0 && MatchesAt(0);
                case Mode.End:
                    return last >= 0 && MatchesAt(last);
                default:
                    for (var offset = 0; offset <= last; offset++)
                    {
                        if (MatchesAt(offset))
                        {
                            return true;
                        }
                    }

                    return false;
            }
        }

        private bool MatchesAt(int offset)
        {
            for (var i = 0; i < subsequence.Count; i++)
            {
                context.Charge(1);
                if (!Equal(input[offset + i], subsequence[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private bool Equal(in XdmItem left, in XdmItem right)
        {
            if (compare is null)
            {
                return Xpath4DeepEquality.ItemsEqual(in left, in right, context, collation!);
            }

            _arguments[0] = XdmSequence.Create(left);
            _arguments[1] = XdmSequence.Create(right);
            var verdict = FunctionInvoker.Call(compare, context, _arguments.AsSpan(0, compare.Arity), default);
            return verdict.Count switch
            {
                0 => false,
                1 when verdict[0].TryGetBoolean(out var value) => value,
                _ => throw XPathErrors.Exception(XPathErrorCodes.XPTY0004),
            };
        }
    }

    private static string NameOf(Mode mode) =>
        mode switch
        {
            Mode.Start => "starts-with-subsequence",
            Mode.End => "ends-with-subsequence",
            _ => "contains-subsequence",
        };
}
