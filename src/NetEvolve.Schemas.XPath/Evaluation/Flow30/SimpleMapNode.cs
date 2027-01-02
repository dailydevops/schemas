namespace NetEvolve.Schemas.XPath.Evaluation.Flow30;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Flow;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The executable form of the simple map operator, <c>left ! right</c> (XPath 3.0, 3.9): the right side is evaluated once per item of the
/// left side, with that item as the context item and its position and the size of the left side as the focus, and the results are
/// concatenated. Unlike a path step, nothing is sorted and no duplicate is removed, and the items need not be nodes.
/// </summary>
/// <remarks>
/// The results are collected eagerly, bounded by the sequence size limit of the evaluation; the outer focus is restored afterwards. One case is
/// deferred (#3390): a left side that nobody has read (<c>fn:generate</c>, possibly unbounded) with a right side that reads the focus only
/// (<see cref="ClosedExpressions"/>) gives a lazy sequence, whose items are mapped as the result is read, each pull entering and leaving the focus
/// on its own. A right side that reads a variable, the size of the left side, or anything else that may change before the result is read is
/// evaluated at once, as is a range, which is bounded and cheap.
/// </remarks>
internal sealed class SimpleMapNode : ExecutableNode
{
    private readonly ExecutableNode _left;
    private readonly ExecutableNode _right;
    private readonly SourceSpan _location;
    private readonly bool _deferrable;

    /// <summary>Initializes a new instance of the <see cref="SimpleMapNode"/> class.</summary>
    /// <param name="left">The expression whose items are the focus of the right side.</param>
    /// <param name="right">The expression evaluated once per item.</param>
    /// <param name="location">The location of the expression, reported when the result exceeds the sequence size limit.</param>
    /// <param name="deferrable">Whether the right side reads the focus only, so that its evaluation may wait until the result is read.</param>
    /// <exception cref="System.ArgumentNullException">An expression is <see langword="null"/>.</exception>
    public SimpleMapNode(ExecutableNode left, ExecutableNode right, SourceSpan location, bool deferrable = false)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        _left = left;
        _right = right;
        _location = location;
        _deferrable = deferrable;
    }

    /// <inheritdoc />
    /// <exception cref="XPathException">The result has more items than the sequence size limit, or an expression raises an error.</exception>
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var items = _left.Evaluate(context);
        if (_deferrable && items.IsUnreadLazy && _left is not RangeNode)
        {
            return CapturedSlots.Lazy(Stream(items, context), context);
        }

        var count = items.Count;
        if (count == 0)
        {
            return XdmSequence.Empty;
        }

        var results = new XdmItemList(context.Limits.MaxSequenceSize, _location);
        var outer = context.Focus;
        try
        {
            for (var i = 0; i < count; i++)
            {
                context.Charge(1);
                _ = context.EnterFocus(items[i], i + 1, count);
                results.AddRange(_right.Evaluate(context));
            }

            return results.ToSequence();
        }
        finally
        {
            context.RestoreFocus(outer);
            results.Dispose();
        }
    }

    private IEnumerable<XdmItem> Stream(XdmSequence items, XPathEvaluationContext context)
    {
        var limit = context.Limits.MaxSequenceSize;
        long produced = 0;
        var position = 0;
        using var cursor = items.Open();
        while (cursor.MoveNext())
        {
            position++;
            var mapped = MapOne(cursor.Current, position, context);
            for (var i = 0; i < mapped.Count; i++)
            {
                if (++produced > limit)
                {
                    throw XPathLimitErrors.SequenceSize(limit, _location);
                }

                yield return mapped[i];
            }
        }
    }

    // The focus is entered and left within one pull, so the consumer that reads the result sees its own focus between two pulls. The size is the position:
    // a right side that reads the size of the left side is not closed, and so is never deferred.
    private XdmSequence MapOne(XdmItem item, int position, XPathEvaluationContext context)
    {
        context.Charge(1);
        var outer = context.Focus;
        try
        {
            _ = context.EnterFocus(item, position, position);
            return _right.Evaluate(context).Materialize();
        }
        finally
        {
            context.RestoreFocus(outer);
        }
    }
}
