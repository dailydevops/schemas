namespace NetEvolve.Schemas.XQuery.Flwor.Core;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Flow;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The <see langword="for"/> stage (XQuery 1.0, section 3.8.1): the variable takes each item of the source in turn, the positional variable its one-based
/// position, and the stages after run once for each. Each item is charged to the work budget and the cancellation token is checked as the
/// XPath <see langword="for"/> expression does, so an unbounded loop ends with the same limit error; a range as source is counted through, not built.
/// With <c>allowing empty</c> (XQuery 3.0, section 3.12.2) an empty source gives one tuple, the variable bound to the empty sequence and the positional variable to 0.
/// </summary>
internal sealed class ForStage : FlworStage
{
    private readonly XPathQName _name;
    private readonly XPathQName? _position;
    private readonly SequenceTypeMatcher? _itemType;
    private readonly ExecutableNode _source;
    private readonly FlworStage _next;
    private readonly SourceSpan _binding;
    private readonly bool _allowingEmpty;

    /// <summary>Initializes a new instance of the <see cref="ForStage"/> class.</summary>
    /// <param name="name">The expanded name of the variable.</param>
    /// <param name="position">The expanded name of the positional variable, or <see langword="null"/>.</param>
    /// <param name="itemType">The type each item must match, or <see langword="null"/>.</param>
    /// <param name="source">The expression whose items the variable takes.</param>
    /// <param name="next">The stage after this one.</param>
    /// <param name="binding">The location of the binding, reported with XPTY0004.</param>
    /// <param name="allowingEmpty">Whether an empty source gives one tuple with the variable bound to the empty sequence.</param>
    public ForStage(
        XPathQName name,
        XPathQName? position,
        SequenceTypeMatcher? itemType,
        ExecutableNode source,
        FlworStage next,
        SourceSpan binding,
        bool allowingEmpty = false
    )
        : base(binding)
    {
        _name = name;
        _position = position;
        _itemType = itemType;
        _source = source;
        _next = next;
        _binding = binding;
        _allowingEmpty = allowingEmpty;
    }

    /// <inheritdoc />
    internal override void Run(XPathEvaluationContext context, FlworRun run)
    {
        var variables = context.Variables;
        var shadowed = variables.TryGet(_name, out var previous);
        var positionShadowed = false;
        var previousPosition = default(XdmSequence);
        if (_position is { } positionName)
        {
            positionShadowed = variables.TryGet(positionName, out previousPosition);
        }

        try
        {
            var items = default(XdmSequence);
            if (_source is RangeNode range)
            {
                if (range.TryGetBounds(context, out var first, out var last, out items))
                {
                    for (var value = first; ; value++)
                    {
                        context.Charge(1);
                        Bind(context, XdmItem.FromInteger(value), value - first + 1);
                        _next.Run(context, run);

                        // The comparison comes before the increment, so a range that ends at long.MaxValue does not overflow.
                        if (run.Stopped || value == last)
                        {
                            return;
                        }
                    }
                }
            }
            else
            {
                items = _source.Evaluate(context);
            }

            var count = items.Count;
            if (count == 0 && _allowingEmpty)
            {
                context.Charge(1);
                BindEmpty(context);
                _next.Run(context, run);
                return;
            }

            for (var i = 0; i < count; i++)
            {
                context.Charge(1);
                Bind(context, items[i], i + 1);
                _next.Run(context, run);
                if (run.Stopped)
                {
                    return;
                }
            }
        }
        finally
        {
            Restore(variables, _name, shadowed, previous);
            if (_position is { } restoredPosition)
            {
                Restore(variables, restoredPosition, positionShadowed, previousPosition);
            }
        }
    }

    // The empty sequence is the value of the variable and must match the declared type (XPTY0004); the position is 0.
    private void BindEmpty(XPathEvaluationContext context)
    {
        if (_itemType is not null && !_itemType.Matches(XdmSequence.Empty, context.Annotations))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, _binding.Offset, _binding.Length);
        }

        var variables = context.Variables;
        variables.Set(_name, XdmSequence.Empty);
        if (_position is { } positionName)
        {
            variables.Set(positionName, XdmItem.FromInteger(0));
        }
    }

    // The item must match the declared type before it is bound (XPTY0004).
    private void Bind(XPathEvaluationContext context, in XdmItem item, long position)
    {
        if (_itemType is not null && !_itemType.Matches(XdmSequence.Create(item), context.Annotations))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, _binding.Offset, _binding.Length);
        }

        var variables = context.Variables;
        variables.Set(_name, item);
        if (_position is { } positionName)
        {
            variables.Set(positionName, XdmItem.FromInteger(position));
        }
    }
}
