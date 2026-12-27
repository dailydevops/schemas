namespace NetEvolve.Schemas.Schematron.Patterns;

using System;
using System.Collections.Generic;
using System.Text;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Builds the plan of an item pattern (XSLT 4.0 draft): the shape tests and the predicates are compiled through the query binding
/// as XPath expressions that run with the item as the context item, and nested patterns are compiled by the pattern matcher itself.
/// </summary>
/// <remarks>
/// Limitation: the name in <c>record(N)</c> must be a
/// labeled record type of the static context (<c>xsl:record-type</c>). An atomic pattern that names an <c>xsl:item-type</c>, or a list or
/// union type of an imported schema, gets the priority 0, because only the depth of a built-in atomic type is known to the host.
/// </remarks>
internal sealed class ItemPatternBuilder(
    IQueryBinding binding,
    IPatternMatcher nested,
    PatternUse use,
    QueryStaticScope scope,
    XPathStaticContext context,
    PatternLocator locator
)
{
    private const string MapNamespace = "http://www.w3.org/2005/xpath-functions/map";
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";
    private const string ArrayNamespace = "http://www.w3.org/2005/xpath-functions/array";
    private const string SchemaNamespace = "http://www.w3.org/2001/XMLSchema";

    private readonly SlotSet _slots = new();

    internal bool TryBuild(ItemPatternSyntax syntax, out PatternPlan plan, out SchematronProblem problem)
    {
        plan = null!;
        PatternAlternative? alternative;
        switch (syntax.Kind)
        {
            case ItemPatternKind.Record:
                if (!TryBuildRecord(syntax, out alternative, out problem))
                {
                    return false;
                }

                break;
            case ItemPatternKind.JNode:
                if (!TryBuildJNode(syntax, out alternative, out problem))
                {
                    return false;
                }

                break;
            case ItemPatternKind.AnyItem:
                if (!TryBuildAny(syntax, out alternative, out problem))
                {
                    return false;
                }

                break;
            case ItemPatternKind.Atomic:
                if (!TryBuildAtomic(syntax, out alternative, out problem))
                {
                    return false;
                }

                break;
            case ItemPatternKind.Map:
                if (!TryBuildMap(syntax, out alternative, out problem))
                {
                    return false;
                }

                break;
            default:
                if (!TryBuildArray(syntax, out alternative, out problem))
                {
                    return false;
                }

                break;
        }

        // The context item pattern can match any node; the other forms match no node, so the dispatch tables skip them.
        var kinds =
            syntax.Kind == ItemPatternKind.AnyItem
                ? QueryNodeKinds.Document
                    | QueryNodeKinds.Element
                    | QueryNodeKinds.Attribute
                    | QueryNodeKinds.Text
                    | QueryNodeKinds.Comment
                    | QueryNodeKinds.ProcessingInstruction
                : QueryNodeKinds.None;
        plan = new PatternPlan(kinds, [], [alternative!], [alternative!.Priority], _slots.ToArray());
        return true;
    }

    private bool TryBuildAny(
        ItemPatternSyntax syntax,
        out PatternAlternative? alternative,
        out SchematronProblem problem
    )
    {
        alternative = null;
        if (!TryCompilePredicates(syntax, out var predicates, out problem))
        {
            return false;
        }

        alternative = new AnyItemPatternAlternative(predicates.Length > 0 ? 0.5m : -1m, predicates);
        return true;
    }

    private bool TryBuildAtomic(
        ItemPatternSyntax syntax,
        out PatternAlternative? alternative,
        out SchematronProblem problem
    )
    {
        alternative = null;
        var types = new QueryExpression[syntax.Types.Count];
        var priority = decimal.MaxValue;
        for (var i = 0; i < types.Length; i++)
        {
            var type = syntax.Types[i];
            var resolved = ResolveType(type.Text);
            if (resolved.Known && !resolved.Atomic)
            {
                problem = Unsupported(
                    $"The atomic pattern names '{type.Text}', which is not an atomic or union type.",
                    type.Offset,
                    "atomic"
                );
                return false;
            }

            if (
                !binding.TryCompile(
                    ". instance of " + type.Text,
                    QueryExpressionKind.Boolean,
                    scope,
                    out types[i],
                    out var found
                )
            )
            {
                problem = new SchematronProblem(
                    SchematronDiagnosticCodes.ExpressionInvalid,
                    $"The atomic pattern names the type '{type.Text}', which is not an atomic type in scope: {found.Message}",
                    locator.Locate(type.Offset),
                    found.Constraint ?? "XPST0051"
                );
                return false;
            }

            _ = _slots.Add(types[i]);
            priority = Math.Min(priority, resolved.Priority);
        }

        if (!TryCompilePredicates(syntax, out var predicates, out problem))
        {
            return false;
        }

        alternative = new AtomicPatternAlternative(predicates.Length > 0 ? 0.5m : priority, types, predicates);
        return true;
    }

    private bool TryBuildRecord(
        ItemPatternSyntax syntax,
        out PatternAlternative? alternative,
        out SchematronProblem problem
    )
    {
        alternative = null;
        var name = (syntax.Name ?? string.Empty).Trim();
        var colon = name.AsSpan().IndexOf(':');
        var qualified = new NetEvolve.Schemas.XPath.Syntax.Tree.QualifiedName(
            default,
            colon < 0 ? null : name.Substring(0, colon),
            colon < 0 ? name : name.Substring(colon + 1)
        );
        if (!TryResolveRecord(name, qualified, out var type, out var test))
        {
            problem = Unsupported(
                $"The record pattern names '{name}', which is not a labeled record type in scope (xsl:record-type).",
                syntax.Offset,
                "record"
            );
            return false;
        }

        _ = _slots.Add(test);
        if (!TryCompilePredicates(syntax, out var predicates, out problem))
        {
            return false;
        }

        // Draft, "Default Priority for Record Patterns": 0.5 - 2^-(N+1) for N levels of extension, so 0 for a root type.
        var levels = 0;
        for (var baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType)
        {
            levels++;
        }

        var priority = predicates.Length > 0 ? 0.5m : 0.5m - (1m / (1L << Math.Min(levels + 1, 60)));
        alternative = new RecordPatternAlternative(priority, test, predicates);
        return true;
    }

    // The labeled record types of xsl:record-type live in the static context of the binding, not in the bare one of the matcher.
    private bool TryResolveRecord(
        string name,
        NetEvolve.Schemas.XPath.Syntax.Tree.QualifiedName qualified,
        out LabeledRecordType type,
        out QueryExpression test
    )
    {
        type = null!;
        test = null!;
        return binding is IStaticContextBinding host
            && host.TryGetStaticContext(scope, out var statics)
            && LabeledRecordTypes.TryResolve(qualified, statics, out type)
            && binding.TryCompile(". instance of " + name, QueryExpressionKind.Boolean, scope, out test, out _);
    }

    private bool TryBuildMap(
        ItemPatternSyntax syntax,
        out PatternAlternative? alternative,
        out SchematronProblem problem
    )
    {
        alternative = null;
        var closed = !syntax.Wildcard;
        var shape = new StringBuilder("if (. instance of map(*)) then (");
        var keys = new StringBuilder();
        var matchers = new List<MapEntryMatcher>();
        var withValue = false;
        if (syntax.Entries.Count == 0)
        {
            _ = shape.Append(closed ? "Q{" + MapNamespace + "}size(.) = 0" : "true()");
        }

        for (var i = 0; i < syntax.Entries.Count; i++)
        {
            var entry = syntax.Entries[i];
            if (i > 0)
            {
                _ = shape.Append(" and ");
                _ = keys.Append(", ");
            }

            _ = shape.Append("Q{" + MapNamespace + "}contains(., ").Append(entry.Key.Text).Append(')');
            _ = keys.Append("map{").Append(entry.Key.Text).Append(": true()}");
            if (entry.Value is null)
            {
                continue;
            }

            withValue = true;
            if (!TryBuildSequence(entry.Value, out var sequence, out problem))
            {
                return false;
            }

            var source = "Q{" + MapNamespace + "}get(., " + entry.Key.Text + ")";
            if (!binding.TryCompile(source, QueryExpressionKind.Value, scope, out var value, out var found))
            {
                problem = found.At(locator.Locate(entry.Key.Offset));
                return false;
            }

            _ = _slots.Add(value);
            matchers.Add(new MapEntryMatcher(value, sequence));
        }

        if (closed && syntax.Entries.Count > 0)
        {
            // Every key of the map must be one of the constants: the map has as many entries as there are distinct constants.
            _ = shape
                .Append(
                    " and Q{" + MapNamespace + "}size(.) = Q{" + MapNamespace + "}size(Q{" + MapNamespace + "}merge(("
                )
                .Append(keys)
                .Append(")))");
        }

        _ = shape.Append(") else false()");
        if (
            !binding.TryCompile(shape.ToString(), QueryExpressionKind.Boolean, scope, out var gate, out var gateProblem)
        )
        {
            problem = gateProblem.At(locator.Locate(syntax.Offset));
            return false;
        }

        _ = _slots.Add(gate);
        if (!TryCompilePredicates(syntax, out var predicates, out problem))
        {
            return false;
        }

        var priority =
            predicates.Length > 0 ? 0.5m
            : syntax.Entries.Count == 0 && closed ? 0.5m
            : withValue ? 0.25m
            : syntax.Entries.Count > 0 ? 0m
            : -0.25m;
        alternative = new MapPatternAlternative(priority, gate, matchers.ToArray(), predicates);
        return true;
    }

    private bool TryBuildJNode(
        ItemPatternSyntax syntax,
        out PatternAlternative? alternative,
        out SchematronProblem problem
    )
    {
        alternative = null;
        if (!TryBuildSequence(syntax.Member!, out var member, out problem))
        {
            return false;
        }

        // The key test is fn:atomic-equal on the key; a root JNode has no key, so it matches no constant selector.
        var source = syntax.Selector is { } selector
            ? "if (. instance of jnode()) then (exists(Q{"
                + FunctionNamespace
                + "}jkey(.)) and Q{"
                + FunctionNamespace
                + "}atomic-equal(Q{"
                + FunctionNamespace
                + "}jkey(.), "
                + selector.Text
                + ")) else false()"
            : ". instance of jnode()";
        if (
            !binding.TryCompile(source, QueryExpressionKind.Boolean, scope, out var shape, out problem)
            || !binding.TryCompile(
                "Q{" + FunctionNamespace + "}jvalue(.)",
                QueryExpressionKind.Value,
                scope,
                out var value,
                out problem
            )
        )
        {
            problem = problem.At(locator.Locate(syntax.Offset));
            return false;
        }

        _ = _slots.Add(shape);
        _ = _slots.Add(value);
        if (!TryCompilePredicates(syntax, out var predicates, out problem))
        {
            return false;
        }

        // Draft, "Default Priority for JNode Patterns": +1 with a predicate, else the maximum of +0.5 for a constant selector, +0.5 for
        // empty-sequence(), and the default priority of the contained pattern.
        var priority = member!.Priority;
        if (predicates.Length > 0)
        {
            priority = 1m;
        }
        else if (syntax.Selector is not null || syntax.Member!.IsEmpty)
        {
            priority = Math.Max(priority, 0.5m);
        }

        alternative = new JNodePatternAlternative(priority, shape, value, member, predicates);
        return true;
    }

    private bool TryBuildArray(
        ItemPatternSyntax syntax,
        out PatternAlternative? alternative,
        out SchematronProblem problem
    )
    {
        alternative = null;
        if (!TryBuildSequence(syntax.Member!, out var member, out problem))
        {
            return false;
        }

        if (
            !binding.TryCompile(
                ". instance of array(*)",
                QueryExpressionKind.Boolean,
                scope,
                out var isArray,
                out problem
            )
            || !binding.TryCompile(
                "Q{" + ArrayNamespace + "}split(.)",
                QueryExpressionKind.Value,
                scope,
                out var split,
                out problem
            )
            || !binding.TryCompile("?*", QueryExpressionKind.Value, scope, out var members, out problem)
        )
        {
            problem = problem.At(locator.Locate(syntax.Offset));
            return false;
        }

        if (!TryCompilePredicates(syntax, out var predicates, out problem))
        {
            return false;
        }

        // The priority of the contained pattern, ignoring the occurrence indicator; empty-sequence() and a predicate give 0.5.
        var priority = predicates.Length > 0 ? 0.5m : member!.Priority;
        alternative = new ArrayPatternAlternative(priority, isArray, split, members, member!, predicates);
        return true;
    }

    // A SequencePattern: empty-sequence(), or a pattern that the matcher compiles, followed by an occurrence indicator.
    private bool TryBuildSequence(
        SequencePatternSyntax syntax,
        out SequencePatternMatcher? sequence,
        out SchematronProblem problem
    )
    {
        sequence = null;
        problem = default;
        if (syntax.IsEmpty)
        {
            sequence = new SequencePatternMatcher(true, null, '\0');
            return true;
        }

        var segment = syntax.Pattern;
        var occurrence = syntax.Occurrence;
        if (!nested.TryCompile(segment.Text, use, scope, out var compiled, out var found))
        {
            // A node pattern such as a*, **, or b|c+ ends with the occurrence indicator, which the XPath parser rejects.
            var last = segment.Text.Length > 0 ? segment.Text[segment.Text.Length - 1] : '\0';
            if (
                syntax.IsSplit
                || last is not ('?' or '*' or '+')
                || !nested.TryCompile(
                    segment.Text.Substring(0, segment.Text.Length - 1),
                    use,
                    scope,
                    out compiled,
                    out _
                )
            )
            {
                problem = found.At(locator.Locate(segment.Offset));
                return false;
            }

            occurrence = last;
        }

        var plan = (PatternPlan)compiled;
        _ = _slots.Add(plan.ReferencedSlots);
        sequence = new SequencePatternMatcher(false, plan, occurrence);
        return true;
    }

    private bool TryCompilePredicates(
        ItemPatternSyntax syntax,
        out QueryExpression[] predicates,
        out SchematronProblem problem
    )
    {
        problem = default;
        predicates = new QueryExpression[syntax.Predicates.Count];
        for (var i = 0; i < predicates.Length; i++)
        {
            var predicate = syntax.Predicates[i];
            var source = predicate.Text;

            // A predicate that is a number by its syntax is the position test it stands for; the focus is a singleton.
            if (XPathParser.TryParse(source, out var tree, out _) && PatternPredicates.IsNumeric(tree!))
            {
                source = "position() = (" + source + ")";
            }

            if (!binding.TryCompile(source, QueryExpressionKind.Boolean, scope, out predicates[i], out var found))
            {
                problem = found.At(locator.Locate(predicate.Offset));
                return false;
            }

            _ = _slots.Add(predicates[i]);
        }

        return true;
    }

    private SchematronProblem Unsupported(string message, int offset, string constraint) =>
        new(SchematronDiagnosticCodes.PatternUnsupported, message, locator.Locate(offset), constraint);

    private readonly struct ResolvedType(bool known, bool atomic, decimal priority)
    {
        internal bool Known { get; } = known;

        internal bool Atomic { get; } = atomic;

        internal decimal Priority { get; } = priority;
    }

    // The depth of an atomic type below xs:anyAtomicType gives the priority 0.5 - 2^-N (draft, "Default Priority for Atomic Patterns").
    private ResolvedType ResolveType(string name)
    {
        if (!TryExpand(name, out var uri, out var local))
        {
            return new ResolvedType(false, true, 0m);
        }

        if (
            string.Equals(uri, SchemaNamespace, StringComparison.Ordinal)
            && string.Equals(local, "numeric", StringComparison.Ordinal)
        )
        {
            // xs:numeric is the union of xs:double, xs:float, and xs:decimal, so the minimum of three primitive types.
            return new ResolvedType(true, true, 0m);
        }

        if (!XdmTypes.TryGet(uri, local, out var id))
        {
            return TryResolveUser(name, out var user) ? Depth(user) : new ResolvedType(false, true, 0m);
        }

        return XdmTypes.IsAtomic(id) ? Depth(id) : new ResolvedType(true, false, 0m);
    }

    private bool TryResolveUser(string name, out XdmTypeId id)
    {
        id = default;
        var colon = name.AsSpan().IndexOf(':');
        if (name.StartsWith("Q{", StringComparison.Ordinal))
        {
            return false;
        }

        var qualified = new NetEvolve.Schemas.XPath.Syntax.Tree.QualifiedName(
            default,
            colon < 0 ? null : name.Substring(0, colon),
            colon < 0 ? name : name.Substring(colon + 1)
        );
        try
        {
            return ItemTypeMatcher.TryResolveUser(qualified, context, out id, out _);
        }
        catch (NetEvolve.Schemas.XPath.Errors.XPathException)
        {
            return false;
        }
    }

    private static ResolvedType Depth(XdmTypeId id)
    {
        var anyAtomic = XdmTypes.Get("anyAtomicType");
        var depth = 0;
        var current = id;
        while (current.Value > 0 && current != anyAtomic)
        {
            current = XdmTypes.ParentOf(current);
            depth++;
        }

        if (current != anyAtomic)
        {
            return new ResolvedType(true, true, 0m);
        }

        return new ResolvedType(true, true, 0.5m - (1m / (1L << Math.Min(depth, 60))));
    }

    private bool TryExpand(string name, out string uri, out string local)
    {
        uri = string.Empty;
        local = name;
        if (name.StartsWith("Q{", StringComparison.Ordinal))
        {
            var close = name.AsSpan().IndexOf('}');
            if (close < 0)
            {
                return false;
            }

            uri = name.Substring(2, close - 2);
            local = name.Substring(close + 1);
            return true;
        }

        var colon = name.AsSpan().IndexOf(':');
        if (colon < 0)
        {
            uri = scope.DefaultElementNamespace ?? string.Empty;
            return true;
        }

        var prefix = name.Substring(0, colon);
        local = name.Substring(colon + 1);
        foreach (var declaration in scope.Namespaces)
        {
            if (string.Equals(declaration.Prefix, prefix, StringComparison.Ordinal))
            {
                uri = declaration.NamespaceName;
                return true;
            }
        }

        if (string.Equals(prefix, "xs", StringComparison.Ordinal))
        {
            uri = SchemaNamespace;
            return true;
        }

        return false;
    }
}
