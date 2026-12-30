namespace NetEvolve.Schemas.Schematron.Xslt.Streaming;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// The streamability analysis of expressions and patterns (XSLT 3.0 section 19), restricted to a conservative subset that is sound by
/// construction: a construct that the subset does not describe is reported as not streamable, never as streamable, so that a caller falls
/// back to tree evaluation. The analysis only reads syntax; it changes no behavior of the evaluator.
/// </summary>
/// <remarks>
/// <para>
/// An expression is analyzed against the posture of its context item. Over a grounded context every expression the subset understands is
/// grounded and motionless, whatever its axes. Over a streamed context (striding or crawling), only child, attribute, self, descendant, and
/// descendant-or-self steps are allowed, a predicate on a step must be motionless, a value is atomized by the functions of a fixed list, the
/// aggregate functions consume a sequence item by item, and at most one operand of an expression consumes the stream.
/// </para>
/// <para>
/// A pattern is streamable when it is matched against the open ancestors of the streamed node and its attributes alone: child, attribute,
/// and <c>//</c> steps, motionless boolean predicates, and unions of such paths. Positional predicates are not streamable, as the matcher
/// would need the preceding siblings.
/// </para>
/// </remarks>
internal static class StreamabilityAnalyzer
{
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";

    // Consume a sequence item by item; the first argument may be streamed, the others must be grounded.
    private static readonly HashSet<string> Folds = new(StringComparer.Ordinal)
    {
        "count",
        "sum",
        "avg",
        "min",
        "max",
        "exists",
        "empty",
    };

    // Functions of atomic values: a streamed node operand is atomized.
    private static readonly HashSet<string> Atomizing = new(StringComparer.Ordinal)
    {
        "string",
        "data",
        "number",
        "boolean",
        "not",
        "true",
        "false",
        "string-length",
        "normalize-space",
        "upper-case",
        "lower-case",
        "contains",
        "starts-with",
        "ends-with",
        "substring",
        "substring-before",
        "substring-after",
        "translate",
        "concat",
        "string-join",
        "matches",
        "replace",
        "tokenize",
        "round",
        "floor",
        "ceiling",
        "abs",
        "compare",
    };

    // Atomizing functions whose argument defaults to the context item.
    private static readonly HashSet<string> ContextDefaulting = new(StringComparer.Ordinal)
    {
        "string",
        "data",
        "number",
        "string-length",
        "normalize-space",
    };

    // Functions that read the name of a node: motionless, but the node must be known without reading more of the stream.
    private static readonly HashSet<string> NodeNames = new(StringComparer.Ordinal)
    {
        "name",
        "local-name",
        "namespace-uri",
    };

    // Functions whose result is a boolean, so a predicate that calls one is not a position.
    private static readonly HashSet<string> BooleanFunctions = new(StringComparer.Ordinal)
    {
        "not",
        "exists",
        "empty",
        "boolean",
        "contains",
        "starts-with",
        "ends-with",
        "matches",
        "true",
        "false",
    };

    /// <summary>Analyzes an expression over a context item of the given posture.</summary>
    /// <param name="text">The expression text.</param>
    /// <param name="contextPosture">The posture of the context item.</param>
    /// <param name="body">
    /// The body of <c>xsl:for-each-group</c> or <c>xsl:merge-action</c> that holds the expression, where the current group and the
    /// current grouping key, or the current merge group and the current merge key, are grounded values. The nodes of a group come from
    /// different bursts and those of a merge group from different documents, each with a copy of the open ancestors, so the
    /// expression may navigate down from them only: no rooted path and no axis that leaves a node. In the body of a merge, a path starts
    /// at the context item, as the nodes of the group would be ordered by the time they were read.
    /// </param>
    /// <returns>The posture and sweep, or the reason the expression is not guaranteed to be streamable.</returns>
    internal static StreamAnalysis AnalyzeExpression(
        string text,
        StreamPosture contextPosture,
        StreamBody body = StreamBody.None
    )
    {
        ArgumentNullException.ThrowIfNull(text);

        if (!TryParse(text, out var tree, out var failure))
        {
            return failure;
        }

        var result = new Walker(false, body).Analyze(tree!, new Focus(contextPosture, false));

        // The matches of a crawling context can nest, so the subtrees of two of them overlap: a body that reads its subtree would read
        // the same events for more than one focus.
        return result.IsStreamable && contextPosture == StreamPosture.Crawling && result.Sweep == StreamSweep.Consuming
            ? StreamAnalysis.NotStreamable("an expression over a crawling context must not read its subtree")
            : result;
    }

    /// <summary>Analyzes a match pattern for a streamed mode.</summary>
    /// <param name="text">The pattern text.</param>
    /// <returns>A motionless analysis, or the reason the pattern is not guaranteed to be streamable.</returns>
    internal static StreamAnalysis AnalyzePattern(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return TryParse(text, out var tree, out var failure) ? new Walker(true).AnalyzePattern(tree!) : failure;
    }

    // A call of fn:count, sum, avg, min, max, exists, empty, or head with one argument, and the text of that argument.
    internal static bool TryGetFold(string text, out string name, out string argument)
    {
        name = argument = string.Empty;
        var source = text.Trim();
        if (
            !TryParse(source, out var tree, out _)
            || tree is not FunctionCall { Arguments.Count: 1 } call
            || call.Name is not { Prefix: null, NamespaceUri: null }
            || !(Folds.Contains(call.Name.LocalName) || call.Name.LocalName == "head")
            // Nothing but the name stands before the parenthesis, so the argument is the text between the outer pair.
            || !source.StartsWith(call.Name.LocalName, StringComparison.Ordinal)
            || source[source.Length - 1] != ')'
        )
        {
            return false;
        }

        name = call.Name.LocalName;
        var open = source.AsSpan().IndexOf('(');
        argument = source.Substring(open + 1, source.Length - open - 2);
        return true;
    }

    // Whether the select of a loop or copy can be evaluated burst by burst: child steps with name tests and the predicates of a
    // streamable pattern, possibly inside snapshot() or copy-of(). The depth is the number of steps. The argument of a fold may
    // end in an attribute step, which adds nothing to the depth.
    internal static bool TryGetBurstDepth(string text, out int depth, bool allowAttribute = false)
    {
        depth = 0;
        if (!TryParse(text, out var tree, out _))
        {
            return false;
        }

        if (
            tree is FunctionCall { Arguments.Count: 1 } call
            && call.Name is { Prefix: null, NamespaceUri: null, LocalName: "snapshot" or "copy-of" }
        )
        {
            tree = call.Arguments[0];
        }

        var path = tree as PathExpression;
        if (path is { Root: not PathRoot.Relative })
        {
            return false;
        }

        var count = path?.Steps.Count ?? 1;
        if (allowAttribute && count > 1 && path!.Steps[count - 1] is AxisStep { Axis: Axis.Attribute, Test: NameTest })
        {
            count--;
        }

        for (var i = 0; i < count; i++)
        {
            if ((path?.Steps[i] ?? tree) is not AxisStep { Axis: Axis.Child, Test: NameTest })
            {
                return false;
            }
        }

        depth = count;
        return new Walker(true).AnalyzePattern(tree!).IsStreamable;
    }

    // The text carries no namespace declarations, so a prefixed name cannot be resolved here and is declined: the prefix fn could be
    // rebound by the stylesheet. An unprefixed name is in the default function namespace; an EQName names its namespace.
    private static bool IsFunctionNamespace(QualifiedName name) =>
        name.NamespaceUri is null
            ? name.Prefix is null
            : string.Equals(name.NamespaceUri, FunctionNamespace, StringComparison.Ordinal);

    /// <summary>
    /// Whether every value of the expression is certainly atomic: literals, operators, and calls of functions that give atomic values. A
    /// context item, a path, a variable, a filter, and the group functions may give nodes, so they are not.
    /// </summary>
    /// <param name="text">The expression text.</param>
    internal static bool IsAtomicValued(string text) => TryParse(text, out var tree, out _) && IsAtomic(tree!);

    private static bool IsAtomic(Expression expression) =>
        expression switch
        {
            StringLiteral or IntegerLiteral or DecimalLiteral or DoubleLiteral => true,
            ComparisonExpression
            or ArithmeticExpression
            or LogicalExpression
            or StringConcatExpression
            or UnaryExpression => true,
            ParenthesizedExpression paren => paren.Inner is null || IsAtomic(paren.Inner),
            SequenceExpression sequence => AllAtomic(sequence.Items),
            FunctionCall call => IsFunctionNamespace(call.Name)
                && (
                    Atomizing.Contains(call.Name.LocalName)
                    || Folds.Contains(call.Name.LocalName)
                    || NodeNames.Contains(call.Name.LocalName)
                    || call.Name.LocalName is "position" or "last" or "current-grouping-key" or "current-merge-key"
                ),
            _ => false,
        };

    private static bool AllAtomic(IReadOnlyList<Expression> items)
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (!IsAtomic(items[i]))
            {
                return false;
            }
        }

        return true;
    }

    // A literal, a variable, or the empty sequence: an expression that never reads the focus.
    internal static bool IsContextFree(string text) =>
        TryParse(text, out var tree, out _)
        && tree
            is StringLiteral
                or IntegerLiteral
                or DecimalLiteral
                or DoubleLiteral
                or VariableReference
                or ParenthesizedExpression { Inner: null };

    // A streamed node is atomized: its value is known at the start tag only for an attribute. The elements of a crawling sequence can
    // nest, so their string values overlap and cannot be read in one pass.
    internal static StreamAnalysis Atomize(StreamAnalysis analysis)
    {
        if (!analysis.IsStreamable || analysis.Posture == StreamPosture.Grounded)
        {
            return analysis;
        }

        if (analysis.IsLeaf)
        {
            return StreamAnalysis.Streamable(StreamPosture.Grounded, analysis.Sweep);
        }

        return analysis.Posture == StreamPosture.Crawling
            ? StreamAnalysis.NotStreamable("the string values of crawling elements overlap")
            : StreamAnalysis.Streamable(StreamPosture.Grounded, StreamSweep.Consuming);
    }

    private static bool TryParse(string text, out Expression? tree, out StreamAnalysis failure)
    {
        if (XPathParser.TryParse(text.AsSpan(), XPathVersion.V31, out tree, out _) && tree is not null)
        {
            failure = default;
            return true;
        }

        // The compiler of the construct reports the syntax error; the analysis only declines.
        failure = StreamAnalysis.NotStreamable("the text does not parse");
        return false;
    }

    private readonly struct Focus(StreamPosture posture, bool leaf)
    {
        internal StreamPosture Posture { get; } = posture;

        internal bool IsLeaf { get; } = leaf;
    }

    private sealed class Walker(bool pattern, StreamBody body = StreamBody.None)
    {
        internal StreamAnalysis Analyze(Expression expression, Focus focus)
        {
            switch (expression)
            {
                case StringLiteral:
                case IntegerLiteral:
                case DecimalLiteral:
                case DoubleLiteral:
                case VariableReference:
                    return Grounded(StreamSweep.Motionless);
                case ContextItemExpression:
                    return Context(focus);
                case ParenthesizedExpression paren:
                    return paren.Inner is null ? Grounded(StreamSweep.Motionless) : Analyze(paren.Inner, focus);
                case AxisStep step:
                    return AnalyzeStep(step, Context(focus));
                case PathExpression path:
                    return AnalyzePath(path, focus);
                case FilterExpression filter:
                    return AnalyzeFilter(filter, focus);
                case FunctionCall call:
                    return AnalyzeCall(call, focus);
                case ComparisonExpression comparison:
                    return comparison.Operator >= ComparisonOperator.NodeIs
                        ? StreamAnalysis.NotStreamable(
                            "a node comparison needs the identity or order of streamed nodes"
                        )
                        : AtomizeAll([comparison.Left, comparison.Right], focus);
                case ArithmeticExpression arithmetic:
                    return AtomizeAll([arithmetic.Left, arithmetic.Right], focus);
                case LogicalExpression logical:
                    return AtomizeAll([logical.Left, logical.Right], focus);
                case StringConcatExpression concat:
                    return AtomizeAll([concat.Left, concat.Right], focus);
                case UnaryExpression unary:
                    return AtomizeAll([unary.Operand], focus);
                case SequenceExpression sequence:
                    return AnalyzeSequence(sequence, focus);
                default:
                    return StreamAnalysis.NotStreamable(
                        $"{expression.GetType().Name} is outside the streamable subset"
                    );
            }
        }

        internal StreamAnalysis AnalyzePattern(Expression tree)
        {
            switch (tree)
            {
                case ParenthesizedExpression { Inner: not null } paren:
                    return AnalyzePattern(paren.Inner);
                case SetExpression { Operator: SetOperator.Union } union:
                    var left = AnalyzePattern(union.Left);
                    return left.IsStreamable ? AnalyzePattern(union.Right) : left;
                case AxisStep step:
                    return AnalyzePatternSteps([step]);
                case PathExpression path:
                    return AnalyzePatternSteps(path.Steps);
                default:
                    return StreamAnalysis.NotStreamable($"{tree.GetType().Name} is not a streamable pattern");
            }
        }

        private static StreamAnalysis Grounded(StreamSweep sweep) =>
            StreamAnalysis.Streamable(StreamPosture.Grounded, sweep);

        private static StreamAnalysis Context(Focus focus) =>
            StreamAnalysis.Streamable(focus.Posture, StreamSweep.Motionless, focus.IsLeaf);

        private StreamAnalysis AtomizeAll(IReadOnlyList<Expression> operands, Focus focus)
        {
            var consuming = false;
            for (var i = 0; i < operands.Count; i++)
            {
                var operand = Atomize(Analyze(operands[i], focus));
                if (!operand.IsStreamable)
                {
                    return operand;
                }

                if (operand.Sweep == StreamSweep.Consuming)
                {
                    if (consuming)
                    {
                        return StreamAnalysis.NotStreamable("more than one operand consumes the stream");
                    }

                    consuming = true;
                }
            }

            return Grounded(consuming ? StreamSweep.Consuming : StreamSweep.Motionless);
        }

        private StreamAnalysis AnalyzeSequence(SequenceExpression sequence, Focus focus)
        {
            var consuming = false;
            for (var i = 0; i < sequence.Items.Count; i++)
            {
                var item = Analyze(sequence.Items[i], focus);
                if (!item.IsStreamable)
                {
                    return item;
                }

                if (item.Posture != StreamPosture.Grounded)
                {
                    return StreamAnalysis.NotStreamable("a sequence of streamed nodes would have to merge two streams");
                }

                if (item.Sweep == StreamSweep.Consuming)
                {
                    if (consuming)
                    {
                        return StreamAnalysis.NotStreamable("more than one operand consumes the stream");
                    }

                    consuming = true;
                }
            }

            return Grounded(consuming ? StreamSweep.Consuming : StreamSweep.Motionless);
        }

        private StreamAnalysis AnalyzeFilter(FilterExpression filter, Focus focus)
        {
            var primary = Analyze(filter.Primary, focus);
            if (!primary.IsStreamable)
            {
                return primary;
            }

            if (primary.Posture != StreamPosture.Grounded)
            {
                return StreamAnalysis.NotStreamable("a filter over streamed nodes is outside the streamable subset");
            }

            var predicates = AnalyzePredicates(filter.Predicates, new Focus(StreamPosture.Grounded, false));
            return predicates.IsStreamable ? primary : predicates;
        }

        private StreamAnalysis AnalyzePath(PathExpression path, Focus focus)
        {
            var steps = path.Steps;
            var index = 0;
            StreamAnalysis current;
            if (body != StreamBody.None && path.Root != PathRoot.Relative)
            {
                return StreamAnalysis.NotStreamable("a rooted path leaves the group of nodes that has been read");
            }

            // The sources of a merge are read at their own pace, so the nodes of one merge group have no document order that the
            // tree would give them: a path from the group would sort them by the order in which they were read.
            if (body == StreamBody.Merge && steps.Count > 1 && steps[0] is not (AxisStep or ContextItemExpression))
            {
                return StreamAnalysis.NotStreamable(
                    "a path over the merge group would order nodes of different documents"
                );
            }

            if (path.Root != PathRoot.Relative)
            {
                if (focus.Posture != StreamPosture.Grounded)
                {
                    return StreamAnalysis.NotStreamable("a rooted path navigates to the root of the stream");
                }

                current = Grounded(StreamSweep.Motionless);
            }
            else if (steps.Count > 0 && steps[0] is not AxisStep and not ContextItemExpression)
            {
                // The path starts at the value of an expression, such as a variable.
                current = Analyze(steps[0], focus);
                index = 1;
            }
            else
            {
                current = Context(focus);
            }

            for (; index < steps.Count && current.IsStreamable; index++)
            {
                switch (steps[index])
                {
                    case AxisStep step:
                        current = AnalyzeStep(step, current);
                        break;
                    case ContextItemExpression:
                        break;
                    default:
                        current = AnalyzeGroundedStep(steps[index], current);
                        break;
                }
            }

            return current;
        }

        private StreamAnalysis AnalyzeGroundedStep(Expression step, StreamAnalysis current)
        {
            if (current.Posture != StreamPosture.Grounded)
            {
                return StreamAnalysis.NotStreamable("a step that is not an axis step follows a streamed step");
            }

            var result = Analyze(step, new Focus(StreamPosture.Grounded, false));
            return result.IsStreamable && current.Sweep == StreamSweep.Consuming
                ? Grounded(StreamSweep.Consuming)
                : result;
        }

        private StreamAnalysis AnalyzeStep(AxisStep step, StreamAnalysis current)
        {
            if (!current.IsStreamable)
            {
                return current;
            }

            if (current.Posture == StreamPosture.Grounded)
            {
                if (
                    body != StreamBody.None
                    && step.Axis
                        is not (Axis.Child or Axis.Attribute or Axis.Self or Axis.Descendant or Axis.DescendantOrSelf)
                )
                {
                    return StreamAnalysis.NotStreamable(
                        $"the {AxisName(step.Axis)} axis leaves the group of nodes that has been read"
                    );
                }

                var grounded = AnalyzePredicates(step.Predicates, new Focus(StreamPosture.Grounded, false));
                return grounded.IsStreamable ? Grounded(current.Sweep) : grounded;
            }

            if (current.IsLeaf)
            {
                return StreamAnalysis.NotStreamable("a step below an attribute is outside the streamable subset");
            }

            if (!IsSupportedTest(step.Test))
            {
                return StreamAnalysis.NotStreamable("the node test needs type information of the stream");
            }

            StreamAnalysis moved;
            switch (step.Axis)
            {
                case Axis.Child:
                    moved = StreamAnalysis.Streamable(current.Posture, StreamSweep.Consuming);
                    break;
                case Axis.Attribute:
                    moved = StreamAnalysis.Streamable(current.Posture, current.Sweep, true);
                    break;
                case Axis.Self:
                    moved = StreamAnalysis.Streamable(current.Posture, current.Sweep);
                    break;
                case Axis.Descendant:
                case Axis.DescendantOrSelf:
                    moved = StreamAnalysis.Streamable(StreamPosture.Crawling, StreamSweep.Consuming);
                    break;
                default:
                    return StreamAnalysis.NotStreamable(
                        $"the {AxisName(step.Axis)} axis is outside the streamable subset"
                    );
            }

            var predicates = AnalyzePredicates(
                step.Predicates,
                new Focus(StreamPosture.Striding, step.Axis == Axis.Attribute)
            );
            return predicates.IsStreamable ? moved : predicates;
        }

        // On a streamed step every predicate is evaluated with the reached node as the focus, and may read nothing beyond its start tag.
        private StreamAnalysis AnalyzePredicates(IReadOnlyList<Expression> predicates, Focus focus)
        {
            for (var i = 0; i < predicates.Count; i++)
            {
                var predicate = Analyze(predicates[i], focus);
                if (!predicate.IsStreamable)
                {
                    return predicate;
                }

                if (focus.Posture != StreamPosture.Grounded && predicate.Sweep != StreamSweep.Motionless)
                {
                    return StreamAnalysis.NotStreamable("a predicate on a streamed step reads beyond its node");
                }
            }

            return Grounded(StreamSweep.Motionless);
        }

        private StreamAnalysis AnalyzeCall(FunctionCall call, Focus focus)
        {
            if (!IsFunctionNamespace(call.Name))
            {
                return StreamAnalysis.NotStreamable($"the function {call.Name.LocalName} is not a known function");
            }

            var name = call.Name.LocalName;
            var arguments = call.Arguments;
            // A grounded copy of each node that the argument selects.
            if (name is "snapshot" or "copy-of" && arguments.Count <= 1)
            {
                // The zero-argument form copies the context item, as copy-of(.) does.
                var copied = arguments.Count == 0 ? Context(focus) : Analyze(arguments[0], focus);
                return !copied.IsStreamable ? copied
                    : copied.Posture == StreamPosture.Crawling && !copied.IsLeaf
                        ? StreamAnalysis.NotStreamable($"the subtrees of crawling elements overlap in {name}")
                    : Grounded(copied.Sweep);
            }

            if (body != StreamBody.None && IsGroupFunction(name, arguments, body))
            {
                return Grounded(StreamSweep.Motionless);
            }

            if (Folds.Contains(name))
            {
                return AnalyzeFold(name, arguments, focus);
            }

            // head() passes on the first node of its argument, so it keeps the posture.
            if (name == "head" && arguments.Count == 1)
            {
                return Analyze(arguments[0], focus);
            }

            if (NodeNames.Contains(name))
            {
                return AnalyzeNodeName(name, arguments, focus);
            }

            if (name == "position" && arguments.Count == 0)
            {
                return pattern
                    ? StreamAnalysis.NotStreamable("a positional pattern needs the preceding siblings")
                    : Grounded(StreamSweep.Motionless);
            }

            if (name == "last" && arguments.Count == 0)
            {
                return focus.Posture == StreamPosture.Grounded && !pattern
                    ? Grounded(StreamSweep.Motionless)
                    : StreamAnalysis.NotStreamable("last() needs the size of the stream");
            }

            if (name is "accumulator-before" or "accumulator-after" && arguments.Count == 1)
            {
                return AnalyzeAccumulatorCall(name, arguments[0], focus);
            }

            if (!Atomizing.Contains(name))
            {
                return StreamAnalysis.NotStreamable($"the function {name} is outside the streamable subset");
            }

            if (arguments.Count == 0 && ContextDefaulting.Contains(name))
            {
                return Atomize(Context(focus));
            }

            return AtomizeAll(arguments, focus);
        }

        // XSLT 3.0 section 19.8.9: the value before the descendants is known at the start tag, the one after them needs the subtree.
        // Patterns, and so the predicates of a selection, must not read accumulators.
        private StreamAnalysis AnalyzeAccumulatorCall(string name, Expression argument, Focus focus)
        {
            var operand = Analyze(argument, focus);
            if (pattern || !operand.IsStreamable || operand.Posture != StreamPosture.Grounded)
            {
                return StreamAnalysis.NotStreamable($"{name} is outside the streamable subset here");
            }

            return Grounded(
                name == "accumulator-after" && focus.Posture != StreamPosture.Grounded
                    ? StreamSweep.Consuming
                    : operand.Sweep
            );
        }

        // The values are those of the group that the instruction has read already, so they are grounded.
        private static bool IsGroupFunction(string name, IReadOnlyList<Expression> arguments, StreamBody body) =>
            body == StreamBody.Group
                ? name is "current-group" or "current-grouping-key" && arguments.Count == 0
                : (name == "current-merge-key" && arguments.Count == 0)
                    || (
                        name == "current-merge-group"
                        && (arguments.Count == 0 || (arguments.Count == 1 && arguments[0] is StringLiteral))
                    );

        private StreamAnalysis AnalyzeFold(string name, IReadOnlyList<Expression> arguments, Focus focus)
        {
            if (arguments.Count == 0)
            {
                return StreamAnalysis.NotStreamable($"{name} needs an argument");
            }

            var operand = Analyze(arguments[0], focus);

            // count, exists, and empty only look at the items; the others read their values.
            if (name is not ("count" or "exists" or "empty"))
            {
                operand = Atomize(operand);
            }

            if (!operand.IsStreamable)
            {
                return operand;
            }

            for (var i = 1; i < arguments.Count; i++)
            {
                var other = Analyze(arguments[i], focus);
                if (!other.IsStreamable)
                {
                    return other;
                }

                if (other.Posture != StreamPosture.Grounded || other.Sweep != StreamSweep.Motionless)
                {
                    return StreamAnalysis.NotStreamable($"the extra arguments of {name} must be grounded");
                }
            }

            return Grounded(operand.Sweep);
        }

        private StreamAnalysis AnalyzeNodeName(string name, IReadOnlyList<Expression> arguments, Focus focus)
        {
            if (arguments.Count > 1)
            {
                return StreamAnalysis.NotStreamable($"{name} takes at most one argument");
            }

            var operand = arguments.Count == 0 ? Context(focus) : Analyze(arguments[0], focus);
            if (!operand.IsStreamable)
            {
                return operand;
            }

            return operand.Sweep == StreamSweep.Motionless
                ? Grounded(StreamSweep.Motionless)
                : StreamAnalysis.NotStreamable($"{name} of a node that is reached by reading the stream");
        }

        private StreamAnalysis AnalyzePatternSteps(IReadOnlyList<Expression> steps)
        {
            for (var i = 0; i < steps.Count; i++)
            {
                if (steps[i] is not AxisStep step)
                {
                    return StreamAnalysis.NotStreamable("a pattern step that is not an axis step is not streamable");
                }

                var result = AnalyzePatternStep(step);
                if (!result.IsStreamable)
                {
                    return result;
                }
            }

            return Grounded(StreamSweep.Motionless);
        }

        private StreamAnalysis AnalyzePatternStep(AxisStep step)
        {
            if (step.Axis == Axis.DescendantOrSelf)
            {
                // The "//" of a pattern.
                return step.Test is AnyKindTest && step.Predicates.Count == 0
                    ? Grounded(StreamSweep.Motionless)
                    : StreamAnalysis.NotStreamable(
                        "a descendant-or-self step with a test or predicate is not a pattern"
                    );
            }

            if (step.Axis is not (Axis.Child or Axis.Attribute))
            {
                return StreamAnalysis.NotStreamable(
                    $"the {AxisName(step.Axis)} axis is not allowed in a streamable pattern"
                );
            }

            if (!IsSupportedTest(step.Test))
            {
                return StreamAnalysis.NotStreamable("the node test needs type information of the stream");
            }

            var focus = new Focus(StreamPosture.Striding, step.Axis == Axis.Attribute);
            for (var i = 0; i < step.Predicates.Count; i++)
            {
                if (!IsBooleanValued(step.Predicates[i]))
                {
                    return StreamAnalysis.NotStreamable("a predicate that can be numeric is a position");
                }
            }

            return AnalyzePredicates(step.Predicates, focus);
        }

        private static bool IsBooleanValued(Expression expression)
        {
            switch (expression)
            {
                case ParenthesizedExpression { Inner: not null } paren:
                    return IsBooleanValued(paren.Inner);
                case ComparisonExpression:
                case LogicalExpression:
                case AxisStep:
                    return true;
                case PathExpression path:
                    return path.Steps.Count > 0 && path.Steps[path.Steps.Count - 1] is AxisStep;
                case FunctionCall call:
                    return IsFunctionNamespace(call.Name) && BooleanFunctions.Contains(call.Name.LocalName);
                default:
                    return false;
            }
        }

        private static string AxisName(Axis axis) =>
            axis switch
            {
                Axis.Parent => "parent",
                Axis.Ancestor => "ancestor",
                Axis.AncestorOrSelf => "ancestor-or-self",
                Axis.FollowingSibling => "following-sibling",
                Axis.Following => "following",
                Axis.PrecedingSibling => "preceding-sibling",
                Axis.Preceding => "preceding",
                Axis.Namespace => "namespace",
                Axis.Self => "self",
                Axis.Descendant => "descendant",
                _ => axis.ToString(),
            };

        private static bool IsSupportedTest(NodeTest test) =>
            test is NameTest or AnyKindTest or TextTest or CommentTest or ProcessingInstructionTest;
    }
}
