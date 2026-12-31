namespace NetEvolve.Schemas.XPath.Evaluation.Paths;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Compilation.Optimization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Axes;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;

/// <summary>
/// The registration file of this folder: the lowerings of path expressions, axis steps, filter expressions, the context item
/// expression, and the set operators.
/// </summary>
/// <remarks>
/// An axis step outside a path is a path of one step, so it also returns its nodes in document order. While a path is lowered,
/// <c>descendant-or-self::node()/child::T</c> without predicates on the first step becomes <c>descendant::T</c>, which keeps the same nodes
/// and needs no sort; the same holds with predicates that cannot select by position (see <see cref="NonPositionalPredicates"/>), while
/// the expanded form stays for any other predicate, because a positional predicate counts among the children of each node.
/// Limitation: <c>schema-element()</c> and <c>schema-attribute()</c> tests are rejected with XPST0008 (#52).
/// </remarks>
internal static class PathLowerings
{
    /// <summary>Registers the lowerings of this folder.</summary>
    /// <param name="registry">The registry.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="registry"/> is <see langword="null"/>.</exception>
    /// <exception cref="System.InvalidOperationException">A node kind already has a lowering.</exception>
    public static void Register(LoweringRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);

        registry.Register<PathExpression>(static (node, context) => LowerPath(node, context));
        registry.Register<AxisStep>(
            static (node, context) =>
                new PathNode(
                    PathRoot.Relative,
                    new AxisPathStep[] { LowerAxisStep(node.Axis, node.Test, node.Predicates, context) },
                    node.Location
                )
        );
        registry.Register<FilterExpression>(
            static (node, context) =>
                IsV40(context)
                    ? new NumericSequenceFilterNode(
                        context.Lower(node.Primary),
                        LowerPredicates(node.Predicates, context)
                    )
                    : new FilterNode(context.Lower(node.Primary), LowerPredicates(node.Predicates, context))
        );
        registry.Register<ContextItemExpression>(static (_, _) => new ContextItemNode());
        registry.Register<SetExpression>(
            static (node, context) =>
                new SetOperationNode(node.Operator, context.Lower(node.Left), context.Lower(node.Right))
        );
    }

    private static PathNode LowerPath(PathExpression node, LoweringContext context)
    {
        // A RootDescendants path starts with a synthetic descendant-or-self::node() step at virtual index 0; the lowered steps are
        // written once into an array of the upper bound and shrunk only when look-ahead merged steps.
        var offset = node.Root == PathRoot.RootDescendants ? 1 : 0;
        var count = node.Steps.Count + offset;

        // An array of axis steps (array covariance) while every step is one, so the node uses it as its direct walk and copies nothing.
        PathStep[] steps = new AxisPathStep[count];
        var written = 0;
        for (var i = 0; i < count; i++)
        {
            if (IsDescendantAttribute(node, offset, i, context, out var attributeTest))
            {
                Store(ref steps, written++, new DescendantAttributeStep(attributeTest));
                i++;
            }
            else if (IsDescendantUnion(node, offset, i, context, out var union))
            {
                Store(ref steps, written++, new ExpressionPathStep(context.Lower(union), isContextItem: false));
                i++;
            }
            else if (IsDescendantShortcut(node, offset, i, context))
            {
                var child = (AxisStep)StepAt(node, offset, i + 1);
                steps[written++] = LowerAxisStep(Axis.Descendant, child.Test, child.Predicates, context);
                i++;
            }
            else
            {
                Store(ref steps, written++, LowerStep(StepAt(node, offset, i), context));
            }
        }

        if (written < count)
        {
            var shrunk = steps is AxisPathStep[] ? new AxisPathStep[written] : new PathStep[written];
            Array.Copy(steps, shrunk, written);
            steps = shrunk;
        }

        var path = new PathNode(node.Root, steps, node.Location);
        return IsV40(context) ? path.WithImplicitJTree() : path;
    }

    // JNodes, and the conversion of maps and arrays by the path operator, exist in XPath 4.0 only.
    private static bool IsV40(LoweringContext context) => context.StaticContext.Version == XPathVersion.V40;

    // Stores a step; the first step that is not an axis step turns the array of axis steps into an array of steps.
    private static void Store(ref PathStep[] steps, int index, PathStep step)
    {
        if (step is not AxisPathStep && steps is AxisPathStep[])
        {
            var widened = new PathStep[steps.Length];
            Array.Copy(steps, widened, index);
            steps = widened;
        }

        steps[index] = step;
    }

    // The step at a virtual index: the synthetic descendant-or-self::node() step of a RootDescendants path, then the syntax steps.
    private static Expression StepAt(PathExpression node, int offset, int index) =>
        index < offset
            ? new AxisStep(node.Location, Axis.DescendantOrSelf, new AnyKindTest(node.Location), [])
            : node.Steps[index - offset];

    // descendant-or-self::node()/child::T, with no predicate on the first step and none on the second that can select by position.
    private static bool IsDescendantShortcut(PathExpression node, int offset, int index, LoweringContext context) =>
        IsDescendantOrSelfNode(node, offset, index)
        && StepAt(node, offset, index + 1) is AxisStep { Axis: Axis.Child } child
        && Selects(child, context);

    // descendant-or-self::node()/attribute::T without predicates, T a plain node test: the attributes of the elements, in one walk.
    private static bool IsDescendantAttribute(
        PathExpression node,
        int offset,
        int index,
        LoweringContext context,
        out XPathNodeTest test
    )
    {
        test = default;

        return IsDescendantOrSelfNode(node, offset, index)
            && StepAt(node, offset, index + 1) is AxisStep { Axis: Axis.Attribute, Predicates.Count: 0 } attribute
            && XPathNodeTest.TryFromSyntax(attribute.Test, Axis.Attribute, context.StaticContext, out test);
    }

    // descendant-or-self::node()/(A|B|...) where every operand is a child step that may become a descendant step: the union of the
    // descendant steps. Each node of the document then does not evaluate a union of its own.
    private static bool IsDescendantUnion(
        PathExpression node,
        int offset,
        int index,
        LoweringContext context,
        out Expression union
    )
    {
        union = null!;
        if (
            !IsDescendantOrSelfNode(node, offset, index)
            || StepAt(node, offset, index + 1)
                is not ParenthesizedExpression { Inner: SetExpression { Operator: SetOperator.Union } set }
        )
        {
            return false;
        }

        var rewritten = Descendants(set, context);
        if (rewritten is null)
        {
            return false;
        }

        union = rewritten;
        return true;
    }

    // The same union over descendant steps, or null when an operand is not a child step that Selects as a descendant step. A union of
    // many operands is a left-deep chain, so its spine is walked in a loop; the later lowering counts the depth and rejects it (#1849).
    private static Expression? Descendants(Expression expression, LoweringContext context)
    {
        Stack<SetExpression>? spine = null;
        while (true)
        {
            while (expression is ParenthesizedExpression { Inner: { } inner })
            {
                expression = inner;
            }

            if (expression is not SetExpression { Operator: SetOperator.Union } set)
            {
                break;
            }

            (spine ??= new()).Push(set);
            expression = set.Left;
        }

        Expression? result = Descendant(expression, context);
        while (result is not null && spine is { Count: > 0 })
        {
            var set = spine.Pop();
            var right = Descendants(set.Right, context);
            result = right is null ? null : new SetExpression(set.Location, SetOperator.Union, result, right);
        }

        return result;
    }

    private static AxisStep? Descendant(Expression expression, LoweringContext context) =>
        expression is AxisStep { Axis: Axis.Child } child && Selects(child, context)
            ? new AxisStep(child.Location, Axis.Descendant, child.Test, child.Predicates)
            : null;

    private static bool IsDescendantOrSelfNode(PathExpression node, int offset, int index) =>
        index + 1 < node.Steps.Count + offset
        && (
            index < offset
            || node.Steps[index - offset]
                is AxisStep { Axis: Axis.DescendantOrSelf, Test: AnyKindTest, Predicates.Count: 0 }
        );

    // A child step without a predicate, or with predicates that cannot select by position: the candidates are the same nodes whether the
    // step runs per node or once over the descendants.
    private static bool Selects(AxisStep child, LoweringContext context) =>
        child.Predicates.Count == 0
        || NonPositionalPredicates.All(
            child.Predicates,
            context.StaticContext.DefaultFunctionNamespace,
            XPathStaticContext.Default.DefaultFunctionNamespace,
            context.MaxRecursionDepth,
            context.StaticContext
        );

    private static PathStep LowerStep(Expression step, LoweringContext context) =>
        step switch
        {
            AxisStep axisStep => LowerAxisStep(axisStep.Axis, axisStep.Test, axisStep.Predicates, context),
            _ => new ExpressionPathStep(
                context.Lower(step),
                step is ContextItemExpression,
                IsV40(context) && step is not ContextItemExpression && !Navigational.Is(step)
            ),
        };

    private static AxisPathStep LowerAxisStep(
        Axis axis,
        NodeTest nodeTest,
        IReadOnlyList<Expression> predicates,
        LoweringContext context
    )
    {
        var location = nodeTest.Location;

        ItemTypeMatcher? typed = null;
        StepNodeFilter? filter = null;
        XPathNodeTest test;
        if (nodeTest is UnionNodeTest or DynamicNodeTest)
        {
            // XPath 4.0: the matcher is node(); the filter decides before the predicates count positions.
            test = XPathNodeTest.AnyNode;
            filter = LowerNodeFilter(axis, nodeTest, context);
        }
        else if (
            nodeTest is AnyXNodeTest
            || !XPathNodeTest.TryFromSyntax(nodeTest, axis, context.StaticContext, out test)
        )
        {
            // A kind test that carries a type name, or names a schema declaration: the item type matcher knows both.
            test = XPathNodeTest.AnyNode;
            typed = ItemTypeMatcher.Bind(new KindItemType(location, (KindTest)nodeTest), context.StaticContext);
        }

        // XPath 4.0: every element has the implicit xml namespace node, so the namespace axis delivers it; the earlier versions do not.
        if (axis == Axis.Namespace && IsV40(context))
        {
            test = test.WithImplicitXml(true);
        }

        var lowered = LowerPredicates(predicates, context);

        // A positional predicate at the front is decided before the step exists, so no step and no path is built twice for it (the step
        // keeps no NonPositional flag: a step with a cutoff is never filterable).
        if (
            lowered.Length > 0
            && context.CutsPositions
            && PositionalCutoffRewrite.TryRecognize(lowered[0], out var cutoff)
        )
        {
            var cut = new CutoffAxisPathStep(axis, test, typed, PositionalCutoffRewrite.Skip(lowered), cutoff)
            {
                NodeFilter = filter,
            };
            return IsV40(context) ? cut.WithImplicitJTree().WithNumericSequences() : cut;
        }

        var step = AxisPathStep.Create(axis, test, typed, lowered);
        if (IsV40(context))
        {
            _ = step.WithImplicitJTree().WithNumericSequences();
        }

        step.NodeFilter = filter;
        step.NonPositional =
            predicates.Count > 0
            && NonPositionalPredicates.All(
                predicates,
                context.StaticContext.DefaultFunctionNamespace,
                XPathStaticContext.Default.DefaultFunctionNamespace,
                context.MaxRecursionDepth,
                context.StaticContext
            );
        return step;
    }

    private static StepNodeFilter LowerNodeFilter(Axis axis, NodeTest nodeTest, LoweringContext context)
    {
        if (nodeTest is DynamicNodeTest dynamic)
        {
            return new DynamicNodeFilter(dynamic.Content is null ? null : context.Lower(dynamic.Content), axis);
        }

        var union = (UnionNodeTest)nodeTest;
        var tests = new XPathNodeTest[union.Alternatives.Count];
        var typed = new ItemTypeMatcher?[tests.Length];
        for (var i = 0; i < tests.Length; i++)
        {
            var alternative = union.Alternatives[i];
            if (
                alternative is AnyXNodeTest
                || !XPathNodeTest.TryFromSyntax(alternative, axis, context.StaticContext, out tests[i])
            )
            {
                // A kind test that carries a type name, or names a schema declaration: the item type matcher knows both.
                typed[i] = ItemTypeMatcher.Bind(
                    new KindItemType(alternative.Location, (KindTest)alternative),
                    context.StaticContext
                );
            }
        }

        return new UnionNodeFilter(tests, typed);
    }

    private static ExecutableNode[] LowerPredicates(IReadOnlyList<Expression> predicates, LoweringContext context)
    {
        if (predicates.Count == 0)
        {
            return [];
        }

        var lowered = new ExecutableNode[predicates.Count];
        for (var i = 0; i < lowered.Length; i++)
        {
            lowered[i] = context.Lower(predicates[i]);
        }

        return lowered;
    }
}
