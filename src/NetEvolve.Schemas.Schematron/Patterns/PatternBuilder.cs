namespace NetEvolve.Schemas.Schematron.Patterns;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Axes;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// Builds the plan of one pattern text from its syntax tree. The tree is accepted by the pattern profile before, except
/// for an extended pattern (XSLT binding): there the XSLT 3.0 forms are built here and every path is checked here.
/// </summary>
/// <remarks>
/// Limitation (DEF-60): a predicate pattern (<c>.[@k]</c>, #72) is built as the context item pattern with predicates; the XSLT 3.0 forms <c>intersect</c>, <c>except</c>, parentheses, and predicates on a parenthesized
/// pattern are accepted under every XSLT binding, so also under <c>xslt</c> and <c>xslt2</c>, which is a superset of
/// those versions. A parenthesized pattern as the first step of a path (<c>(a | b)/c</c>) is built the same way (#1285), and a parenthesized pattern of single steps further inside a path (<c>a/(b | c)/d</c>, <c>a//(b | c)</c>) is built as a parent chain around it (#1494); a parenthesized step with several steps (<c>a/(b/c)</c>) is reported as unsupported. A variable reference start (<c>$v/a</c>, <c>$v//a</c>, #1091) is built like a key start: the variable is evaluated as a node set and anchors the first step. The same holds for a variable reference with predicates (<c>$v[@k]/a</c>) and for any other function call (<c>doc('x.xml')//a</c>, <c>root(.)/a</c>, #1641): the start is evaluated with the candidate node as the context item, and a positional predicate counts within the sequence of the start. A key or id start (<c>id('value')</c>, <c>key('name', 'value')</c>,
/// alone or followed by a relative path) is built under an XSLT binding only: the call is compiled as a node expression
/// and evaluated against the key index of the run (#780).
/// </remarks>
internal sealed class PatternBuilder(
    IQueryBinding binding,
    QueryStaticScope scope,
    XPathStaticContext context,
    string text,
    PatternLocator locator,
    bool extended
)
{
    // XSLT 4.0 default priorities (#2913) apply under the xslt4 binding only.
    private readonly bool xslt4 = string.Equals(binding.Name, "xslt4", StringComparison.Ordinal);

    private const string UnsupportedRule = "node-test";
    private const string PredicateRule = "predicate";

    // The slots the predicates of every alternative read, for CompiledPattern.ReferencedSlots.
    private readonly SlotSet _slots = new();

    internal bool TryBuild(Expression tree, out PatternPlan plan, out SchematronProblem problem)
    {
        plan = null!;
        var expressions = new List<Expression>();
        Collect(tree, expressions);

        var alternatives = new PatternAlternative[expressions.Count];
        var priorities = new decimal[expressions.Count];
        var prefilter = new Prefilter();
        try
        {
            for (var i = 0; i < alternatives.Length; i++)
            {
                if (!TryBuildNode(expressions[i], prefilter, out var alternative, out problem))
                {
                    return false;
                }

                alternatives[i] = alternative;
                priorities[i] = alternative.Priority;
            }
        }
        catch (XPathException exception)
        {
            problem = Problem(SchematronDiagnosticCodes.ExpressionInvalid, exception.Diagnostic);
            return false;
        }

        if (xslt4 && priorities.Length > 1)
        {
            // XSLT 4.0: a union without an explicit priority is one rule with the lowest priority of its alternatives.
            var lowest = priorities[0];
            for (var i = 1; i < priorities.Length; i++)
            {
                lowest = Math.Min(lowest, priorities[i]);
            }

            for (var i = 0; i < priorities.Length; i++)
            {
                priorities[i] = lowest;
            }
        }

        plan = new PatternPlan(
            prefilter.Kinds,
            prefilter.AnyName ? [] : prefilter.Names.ToArray(),
            alternatives,
            priorities,
            _slots.ToArray()
        );
        problem = default;
        return true;
    }

    private static void Collect(Expression expression, List<Expression> alternatives)
    {
        if (expression is SetExpression { Operator: SetOperator.Union } set)
        {
            Collect(set.Left, alternatives);
            Collect(set.Right, alternatives);
        }
        else
        {
            alternatives.Add(expression);
        }
    }

    // The prefilter data of the pattern: a node must have one of these kinds and names to match at all.
    private sealed class Prefilter
    {
        internal QueryNodeKinds Kinds { get; set; }

        internal List<XPathQName> Names { get; } = [];

        internal bool AnyName { get; set; }
    }

    private bool TryBuildNode(
        Expression expression,
        Prefilter prefilter,
        out PatternAlternative alternative,
        out SchematronProblem problem
    )
    {
        alternative = null!;
        problem = default;
        switch (expression)
        {
            case SetExpression set when extended:
            {
                // A node of the right side alone never matches, so only a union adds its kinds and names.
                var rightFilter = set.Operator == SetOperator.Union ? prefilter : new Prefilter();
                if (
                    !TryBuildNode(set.Left, prefilter, out var left, out problem)
                    || !TryBuildNode(set.Right, rightFilter, out var right, out problem)
                )
                {
                    return false;
                }

                alternative = new SetPatternAlternative(set.Operator, left, right, xslt4);
                return true;
            }
            case ParenthesizedExpression { Inner: { } inner } when extended:
                return TryBuildNode(inner, prefilter, out alternative, out problem);
            case ContextItemExpression when extended:
                // Every node of every kind can match the context item pattern.
                prefilter.Kinds |= QueryNodeKinds.Document | QueryNodeKinds.Element | QueryNodeKinds.Attribute;
                prefilter.Kinds |= QueryNodeKinds.Text | QueryNodeKinds.Comment | QueryNodeKinds.ProcessingInstruction;
                prefilter.AnyName = true;
                alternative = new AnyNodePatternAlternative(xslt4 ? -1m : 0.5m);
                return true;
            case FilterExpression
            {
                Primary: ParenthesizedExpression { Inner: not null } or ContextItemExpression
            } filter when extended:
                return TryBuildFiltered(filter, prefilter, out alternative, out problem);
            case PathExpression { Steps.Count: > 1 } path when extended && LastParenthesized(path) > 0:
                return TryBuildParenthesizedStep(path, prefilter, out alternative, out problem);
            case PathExpression { Root: PathRoot.Relative, Steps.Count: > 1 } path
                when extended && IsPrefix(path.Steps[0]):
                return TryBuildPrefixPath(path, prefilter, out alternative, out problem);
            default:
                if (extended && KeyCall(expression) is { } keyCall)
                {
                    return TryBuildKeyPath(expression, keyCall, prefilter, out alternative, out problem);
                }

                if (extended && VariableStart(expression) is { } variable)
                {
                    return TryBuildKeyPath(expression, variable, prefilter, out alternative, out problem);
                }

                if (extended && !PatternProfile.Checker.Accepts(expression, out var violation))
                {
                    problem = new SchematronProblem(
                        SchematronDiagnosticCodes.PatternUnsupported,
                        violation.Message,
                        locator.Locate(violation.Offset),
                        violation.QName.LocalName
                    );
                    return false;
                }

                return TryBuildPath(expression, prefilter, out alternative, out problem);
        }
    }

    private bool TryBuildFiltered(
        FilterExpression filter,
        Prefilter prefilter,
        out PatternAlternative alternative,
        out SchematronProblem problem
    )
    {
        alternative = null!;
        var predicates = new QueryExpression[filter.Predicates.Count];
        for (var i = 0; i < predicates.Length; i++)
        {
            var predicate = filter.Predicates[i];
            if (
                PatternPredicates.IsNumeric(predicate)
                || PatternPredicates.Calls(predicate, "last")
                || PatternPredicates.Calls(predicate, "position")
            )
            {
                problem = new SchematronProblem(
                    SchematronDiagnosticCodes.PatternUnsupported,
                    "A predicate of a parenthesized or predicate pattern must not read a position or the size.",
                    locator.Locate(predicate.Location.Offset),
                    PredicateRule
                );
                return false;
            }

            if (!TryCompilePredicate(predicate, false, out predicates[i], out problem))
            {
                return false;
            }
        }

        if (!TryBuildNode(filter.Primary, prefilter, out var inner, out problem))
        {
            return false;
        }

        alternative = new FilteredPatternAlternative(inner, predicates);
        return true;
    }

    private bool TryCompilePredicate(
        Expression predicate,
        bool numeric,
        out QueryExpression compiled,
        out SchematronProblem problem
    )
    {
        // A numeric predicate is the position test it stands for; every other one is a boolean test.
        var source = text.Substring(predicate.Location.Offset, predicate.Location.Length);
        if (numeric)
        {
            source = $"position() = ({source})";
        }

        if (!binding.TryCompile(source, QueryExpressionKind.Boolean, scope, out compiled, out problem))
        {
            return false;
        }

        _ = _slots.Add(compiled);
        return true;
    }

    private bool TryBuildPath(
        Expression expression,
        Prefilter prefilter,
        out PatternAlternative alternative,
        out SchematronProblem problem
    )
    {
        var path = expression as PathExpression;
        var raw = path is null ? (IReadOnlyList<Expression>)new[] { expression } : path.Steps;
        return TryBuildSteps(path?.Root ?? PathRoot.Relative, raw, null, prefilter, out alternative, out problem);
    }

    // The call of key() or id() that starts a pattern: alone, or as the first step of a relative path (XSLT 2.0 IdKeyPattern).
    private static FunctionCall? KeyCall(Expression expression)
    {
        var first = expression is PathExpression { Root: PathRoot.Relative, Steps.Count: > 0 } path
            ? path.Steps[0]
            : expression;
        return first is FunctionCall { Name: { Prefix: null, LocalName: "key" or "id" } } call ? call : null;
    }

    // A variable reference that starts a pattern: alone, or as the first step of a relative path (XSLT 3.0 section 5.5).
    // Also a variable reference with predicates, any other function call, or such a call with predicates (#1641): the start
    // is compiled as a whole, so a positional predicate counts within the sequence of the variable or call.
    private static Expression? VariableStart(Expression expression)
    {
        var first = expression is PathExpression { Root: PathRoot.Relative, Steps.Count: > 0 } path
            ? path.Steps[0]
            : expression;
        return first switch
        {
            VariableReference or FunctionCall => first,
            FilterExpression { Primary: VariableReference or FunctionCall } => first,
            _ => null,
        };
    }

    // The span of a filter expression covers its primary only, so the end is the closing bracket after the last predicate.
    private int StartEnd(Expression start)
    {
        if (start is not FilterExpression { Predicates.Count: > 0 } filter)
        {
            return start.Location.Offset + start.Location.Length;
        }

        var last = filter.Predicates[filter.Predicates.Count - 1];
        var from = last.Location.Offset + last.Location.Length;
        return from + text.AsSpan(from).IndexOf(']') + 1;
    }

    private bool TryBuildKeyPath(
        Expression expression,
        Expression call,
        Prefilter prefilter,
        out PatternAlternative alternative,
        out SchematronProblem problem
    )
    {
        alternative = null!;
        var function = (call as FunctionCall)?.Name.LocalName ?? string.Empty;
        var arguments = function == "id" ? 1 : 2;
        if (
            call is FunctionCall { Name: { Prefix: null, LocalName: "key" or "id" } } fc
            && (
                fc.Arguments.Count != arguments
                || !IsKeyArgument(fc.Arguments[0])
                || (arguments == 2 && !IsKeyArgument(fc.Arguments[1]))
            )
        )
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.PatternUnsupported,
                $"The call of {function}() that starts a pattern takes {(function == "id" ? "one argument that is" : "two arguments, each of which is")} a string literal or a variable reference.",
                locator.Locate(call.Location.Offset),
                function
            );
            return false;
        }

        var rest = new List<Expression>();
        if (expression is PathExpression path)
        {
            for (var i = 1; i < path.Steps.Count; i++)
            {
                rest.Add(path.Steps[i]);
            }
        }

        if (
            rest.Count > 0
            && !PatternProfile.Checker.Accepts(
                new PathExpression(expression.Location, PathRoot.Relative, rest),
                out var violation
            )
        )
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.PatternUnsupported,
                violation.Message,
                locator.Locate(violation.Offset),
                violation.QName.LocalName
            );
            return false;
        }

        var source = text.Substring(call.Location.Offset, StartEnd(call) - call.Location.Offset);
        if (!binding.TryCompile(source, QueryExpressionKind.Nodes, scope, out var keyStart, out problem))
        {
            return false;
        }

        _ = _slots.Add(keyStart);
        return TryBuildSteps(PathRoot.Relative, rest, keyStart, prefilter, out alternative, out problem);
    }

    // A parenthesized pattern, with or without predicates, as the first step of a relative path (XSLT 3.0 section 5.5).
    private static bool IsPrefix(Expression step) =>
        step is ParenthesizedExpression { Inner: not null }
        || step is FilterExpression { Primary: ParenthesizedExpression { Inner: not null } };

    // The index of the last parenthesized step of a path after its first step, or -1.
    private static int LastParenthesized(PathExpression path)
    {
        for (var i = path.Steps.Count - 1; i > 0; i--)
        {
            if (IsPrefix(path.Steps[i]))
            {
                return i;
            }
        }

        return -1;
    }

    // A parenthesized pattern of single steps is a node test of its own: a parent chain checks the steps around it (#1494).
    private static bool IsSingleSteps(Expression expression) =>
        expression switch
        {
            AxisStep => true,
            SetExpression set => IsSingleSteps(set.Left) && IsSingleSteps(set.Right),
            ParenthesizedExpression { Inner: { } inner } => IsSingleSteps(inner),
            FilterExpression { Primary: { } primary } => IsSingleSteps(primary),
            _ => false,
        };

    // A path with a parenthesized step after its first step: the steps before it anchor it, the steps behind it follow it.
    private bool TryBuildParenthesizedStep(
        PathExpression path,
        Prefilter prefilter,
        out PatternAlternative alternative,
        out SchematronProblem problem
    )
    {
        alternative = null!;
        var index = LastParenthesized(path);
        var step = path.Steps[index];
        if (!IsSingleSteps(step))
        {
            problem = Unsupported(
                step.Location.Offset,
                "A parenthesized step inside a path pattern must consist of single steps."
            );
            return false;
        }

        if (index == path.Steps.Count - 1)
        {
            // The steps before it, without the "//" that joins them, must match the parent or an ancestor.
            var count = index;
            var ancestors = path.Steps[count - 1] is AxisStep separator && IsSeparator(separator);
            if (ancestors)
            {
                count--;
            }

            if (
                !TryBuildNode(Slice(path, 0, count), new Prefilter(), out var lead, out problem)
                || !TryBuildNode(step, prefilter, out var inner, out problem)
            )
            {
                return false;
            }

            alternative = new ParentAnchoredAlternative(lead, inner, ancestors);
            return true;
        }

        var tail = new List<Expression>();
        for (var i = index + 1; i < path.Steps.Count; i++)
        {
            tail.Add(path.Steps[i]);
        }

        if (
            !PatternProfile.Checker.Accepts(
                new PathExpression(path.Location, PathRoot.Relative, tail),
                out var violation
            )
        )
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.PatternUnsupported,
                violation.Message,
                locator.Locate(violation.Offset),
                violation.QName.LocalName
            );
            return false;
        }

        if (!TryBuildNode(Slice(path, 0, index + 1), new Prefilter(), out var prefix, out problem))
        {
            return false;
        }

        return TryBuildSteps(PathRoot.Relative, tail, null, prefilter, out alternative, out problem, prefix);
    }

    // The steps from start of a path as a pattern of their own; a single relative step stands for itself.
    private static Expression Slice(PathExpression path, int start, int count)
    {
        var steps = new List<Expression>(count);
        for (var i = start; i < start + count; i++)
        {
            steps.Add(path.Steps[i]);
        }

        return count == 1 && path.Root == PathRoot.Relative
            ? steps[0]
            : new PathExpression(path.Location, path.Root, steps);
    }

    private SchematronProblem Unsupported(int offset, string message) =>
        new(SchematronDiagnosticCodes.PatternUnsupported, message, locator.Locate(offset), "step-kind");

    private bool TryBuildPrefixPath(
        PathExpression path,
        Prefilter prefilter,
        out PatternAlternative alternative,
        out SchematronProblem problem
    )
    {
        alternative = null!;

        // The prefix only constrains the parent or an ancestor, so it adds nothing to the prefilter.
        if (!TryBuildNode(path.Steps[0], new Prefilter(), out var prefix, out problem))
        {
            return false;
        }

        var rest = new List<Expression>();
        for (var i = 1; i < path.Steps.Count; i++)
        {
            rest.Add(path.Steps[i]);
        }

        if (
            !PatternProfile.Checker.Accepts(
                new PathExpression(path.Location, PathRoot.Relative, rest),
                out var violation
            )
        )
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.PatternUnsupported,
                violation.Message,
                locator.Locate(violation.Offset),
                violation.QName.LocalName
            );
            return false;
        }

        return TryBuildSteps(PathRoot.Relative, rest, null, prefilter, out alternative, out problem, prefix);
    }

    private static bool IsKeyArgument(Expression argument) => argument is StringLiteral or VariableReference;

    private bool TryBuildSteps(
        PathRoot root,
        IReadOnlyList<Expression> raw,
        QueryExpression? keyStart,
        Prefilter prefilter,
        out PatternAlternative alternative,
        out SchematronProblem problem,
        PatternAlternative? prefix = null
    )
    {
        alternative = null!;
        problem = default;
        var steps = new List<PatternStep>();
        var axisSteps = new List<AxisStep>();
        var descendant = false;
        foreach (var node in raw)
        {
            var axisStep = (AxisStep)node;
            if (IsSeparator(axisStep))
            {
                descendant = true;
                continue;
            }

            if (!TryBuildStep(axisStep, descendant, out var step, out problem))
            {
                return false;
            }

            steps.Add(step);
            axisSteps.Add(axisStep);
            descendant = false;
        }

        var last = axisSteps.Count == 0 ? null : axisSteps[axisSteps.Count - 1];
        if (keyStart is not null && last is null)
        {
            // Every node of the key can match, whatever its kind and name.
            prefilter.Kinds |= QueryNodeKinds.Document | QueryNodeKinds.Element | QueryNodeKinds.Attribute;
            prefilter.Kinds |= QueryNodeKinds.Text | QueryNodeKinds.Comment | QueryNodeKinds.ProcessingInstruction;
            prefilter.AnyName = true;
        }
        else
        {
            prefilter.Kinds |= KindsOf(last);
            prefilter.AnyName |= !TryAddName(last, prefilter.Names);
        }

        // A pattern with a key start or a parenthesized prefix has the priority 0.5 (XSLT 2.0 section 6.4: not a single step).
        var priority =
            keyStart is null && prefix is null
                ? PatternPriority.Of(root, axisSteps, context.AnyElementNamespace)
                : 0.5m;
        alternative = new PathAlternative(root, steps.ToArray(), priority, keyStart, prefix);
        return true;
    }

    // The step the parser inserts for "//": descendant-or-self::node() located at the two-character operator.
    private static bool IsSeparator(AxisStep step) =>
        step is { Axis: Axis.DescendantOrSelf, Test: AnyKindTest, Predicates.Count: 0, Location.Length: 2 };

    private bool TryBuildStep(
        AxisStep step,
        bool descendantBefore,
        out PatternStep patternStep,
        out SchematronProblem problem
    )
    {
        patternStep = null!;
        problem = default;
        if (!XPathNodeTest.TryFromSyntax(step.Test, step.Axis, context, out var test))
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.PatternUnsupported,
                "The pattern step uses a node test outside the supported pattern subset.",
                locator.Locate(step.Test.Location.Offset),
                UnsupportedRule
            );
            return false;
        }

        var count = step.Predicates.Count;
        var predicates = new QueryExpression[count];
        var positional = new bool[count];
        var usesLast = new bool[count];
        for (var i = 0; i < count; i++)
        {
            var predicate = step.Predicates[i];
            var numeric = PatternPredicates.IsNumeric(predicate);
            usesLast[i] = PatternPredicates.Calls(predicate, "last");
            positional[i] = numeric || usesLast[i] || PatternPredicates.Calls(predicate, "position");

            if (!TryCompilePredicate(predicate, numeric, out predicates[i], out problem))
            {
                return false;
            }
        }

        patternStep = new PatternStep(
            test,
            step.Axis == Axis.Attribute,
            step.Test is DocumentTest,
            descendantBefore,
            predicates,
            positional,
            usesLast
        );
        return true;
    }

    private static QueryNodeKinds KindsOf(AxisStep? last)
    {
        if (last is null)
        {
            return QueryNodeKinds.Document;
        }

        if (last.Axis == Axis.Attribute)
        {
            return QueryNodeKinds.Attribute;
        }

        return last.Test switch
        {
            NameTest or ElementTest => QueryNodeKinds.Element,
            TextTest => QueryNodeKinds.Text,
            CommentTest => QueryNodeKinds.Comment,
            ProcessingInstructionTest => QueryNodeKinds.ProcessingInstruction,
            DocumentTest => QueryNodeKinds.Document,
            AnyKindTest or AnyXNodeTest => QueryNodeKinds.Element
                | QueryNodeKinds.Text
                | QueryNodeKinds.Comment
                | QueryNodeKinds.ProcessingInstruction,
            _ => QueryNodeKinds.None,
        };
    }

    // Adds the expanded name the last step requires; false when it accepts any name.
    private bool TryAddName(AxisStep? last, List<XPathQName> names)
    {
        switch (last?.Test)
        {
            // xpath-default-namespace="##any": an unprefixed element name matches in every namespace, so no expanded name filters it.
            case NameTest { Kind: NameTestKind.QualifiedName, Prefix: null, NamespaceUri: null }
                when context.AnyElementNamespace && last.Axis != Axis.Attribute:
                return false;
            case ElementTest { Name: { Prefix: null, NamespaceUri: null } } when context.AnyElementNamespace:
                return false;
            case NameTest { Kind: NameTestKind.QualifiedName } name:
                names.Add(Expand(name.Prefix, name.LocalName!, last.Axis != Axis.Attribute));
                return true;
            case ElementTest { Name: { } element }:
                names.Add(Expand(element.Prefix, element.LocalName, true));
                return true;
            case AttributeTest { Name: { } attribute }:
                names.Add(Expand(attribute.Prefix, attribute.LocalName, false));
                return true;
            case ProcessingInstructionTest { Target: { } target }:
                names.Add(new XPathQName(string.Empty, target));
                return true;
            default:
                return false;
        }
    }

    // The prefixes were resolved while the node tests were built. An unprefixed attribute name has no namespace; an unprefixed
    // element name is in xpath-default-namespace (XSLT 2.0 section 5.2), when the scope has one.
    private XPathQName Expand(string? prefix, string local, bool element)
    {
        var namespaceUri = string.Empty;
        if (prefix is not null)
        {
            if (context.TryResolveNamespace(prefix, out var resolved))
            {
                namespaceUri = resolved ?? string.Empty;
            }
        }
        else if (element)
        {
            namespaceUri = context.DefaultElementNamespace ?? string.Empty;
        }

        return new XPathQName(namespaceUri, local);
    }

    private SchematronProblem Problem(DiagnosticCode code, XPathDiagnostic diagnostic) =>
        new(code, diagnostic.Message, locator.Locate(diagnostic.Offset), diagnostic.QName.LocalName);
}
