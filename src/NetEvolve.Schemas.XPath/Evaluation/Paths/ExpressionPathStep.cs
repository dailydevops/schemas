namespace NetEvolve.Schemas.XPath.Evaluation.Paths;

using System;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Evaluation.Ordering;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A step that is not an axis step: a filter expression, a function call, a parenthesized expression, or the context item
/// expression (XPath 2.0, 3.2). It is evaluated once per context item.
/// </summary>
internal sealed class ExpressionPathStep : PathStep
{
    private readonly ExecutableNode _expression;
    private readonly bool _isContextItem;
    private readonly bool _isOrdered;
    private readonly bool _selectsJNodes;

    /// <summary>Initializes a new instance of the <see cref="ExpressionPathStep"/> class.</summary>
    /// <param name="expression">The expression.</param>
    /// <param name="isContextItem">Whether the expression is <c>.</c>, which hands every item on and keeps what is known about the sequence.</param>
    /// <param name="selectsJNodes">Whether the step selects among the children of a JNode by key instead of evaluating the expression with the node as the focus (XPath 4.0, selector interpretation); the lowering sets it under V40 for an expression that is not navigational.</param>
    public ExpressionPathStep(ExecutableNode expression, bool isContextItem, bool selectsJNodes = false)
    {
        _selectsJNodes = selectsJNodes;
        ArgumentNullException.ThrowIfNull(expression);

        _expression = expression;
        _isContextItem = isContextItem;
        _isOrdered = expression is IOrderedNodeSequence { IsDocumentOrdered: true };
    }

    /// <inheritdoc />
    public override void EvaluateFromContext(XPathEvaluationContext context, ref XdmItemList results)
    {
        ArgumentNullException.ThrowIfNull(context);

        // The first step runs in the focus of the whole path, unchanged.
        Append(context, ref results);
    }

    /// <inheritdoc />
    public override void EvaluateOver(
        XPathEvaluationContext context,
        ReadOnlySpan<XdmItem> inputs,
        ref XdmItemList results
    )
    {
        ArgumentNullException.ThrowIfNull(context);

        if (_isContextItem)
        {
            results.AddRange(inputs);
            return;
        }

        var outer = context.Focus;
        XdmSequence keys = default;
        var evaluated = false;
        try
        {
            for (var i = 0; i < inputs.Length; i++)
            {
                if (_selectsJNodes && inputs[i].TryGetJNode(out var jnode))
                {
                    // The selector interpretation: the expression runs with an absent focus, once, because nothing in it can depend on the node.
                    if (!evaluated)
                    {
                        keys = EvaluateKeys(context, outer);
                        evaluated = true;
                    }

                    SelectChildren(context, jnode.Node, keys, ref results);
                    continue;
                }

                _ = context.EnterFocus(inputs[i], i + 1, inputs.Length);
                Append(context, ref results);
            }
        }
        finally
        {
            context.RestoreFocus(outer);
        }
    }

    // The same rules as child::{ E }: E is evaluated with an absent focus and atomized.
    private XdmSequence EvaluateKeys(XPathEvaluationContext context, in XPathFocus outer)
    {
        context.RestoreFocus(default);
        try
        {
            return XPathAtomization.Atomize(_expression.Evaluate(context), context.Annotations);
        }
        finally
        {
            context.RestoreFocus(outer);
        }
    }

    // The children whose key is equal to an item of the keys, in document order; keys that select nothing are ignored.
    private static void SelectChildren(
        XPathEvaluationContext context,
        XdmJNode origin,
        in XdmSequence keys,
        ref XdmItemList results
    )
    {
        if (keys.Count == 0)
        {
            return;
        }

        foreach (var child in origin.Children())
        {
            // Each child is compared with every key; the work budget and the cancellation token see it.
            context.Charge(1 + keys.Count);
            for (var k = 0; k < keys.Count; k++)
            {
                if (MapKeys.SameKey(child.Key!.Value, keys[k]))
                {
                    results.Add(JNodePaths.ToItem(child));
                    break;
                }
            }
        }
    }

    // A path or a set operation appends to the list without the copy into a sequence array.
    private void Append(XPathEvaluationContext context, ref XdmItemList results)
    {
        if (_expression is IItemListProducer producer)
        {
            producer.EvaluateInto(context, ref results);
        }
        else
        {
            results.AddRange(_expression.Evaluate(context));
        }
    }

    /// <inheritdoc />
    public override XPathOrderProperties Compose(XPathOrderProperties input)
    {
        if (_isContextItem)
        {
            return input;
        }

        // One evaluation of an expression that is ordered itself stays ordered; the results of several evaluations are concatenated.
        return _isOrdered && input.HasFlag(XPathOrderProperties.Single)
            ? XPathOrderProperties.Ordered | XPathOrderProperties.DuplicateFree
            : XPathOrderProperties.None;
    }
}
