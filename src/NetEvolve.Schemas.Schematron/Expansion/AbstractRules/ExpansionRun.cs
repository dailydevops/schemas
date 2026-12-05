namespace NetEvolve.Schemas.Schematron.Expansion.AbstractRules;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>The state of one expansion: the rule catalog, the memoized abstract bodies, and the failure flag.</summary>
internal sealed class ExpansionRun
{
    private readonly Dictionary<string, (SchematronRule Rule, SchematronPatternBase? Owner)> _catalog = new(
        StringComparer.Ordinal
    );

    // A null body is a failed abstract rule: its problem was reported once, later uses stay silent.
    private readonly Dictionary<string, RuleBody?> _bodies = new(StringComparer.Ordinal);

    // The number of extends that copied each abstract rule so far: the expansion ordinal of the next copy (design #137 AP-13).
    private readonly Dictionary<string, int> _expansions = new(StringComparer.Ordinal);

    // The longest extends chain that is followed: each link recurses, and the length comes from the schema.
    private const int MaxChainDepth = 256;

    private readonly HashSet<string> _visiting = new(StringComparer.Ordinal);
    private readonly IProblemSink _problems;

    // The pattern whose rules are being expanded: an abstract rule of a pattern is visible only inside that pattern.
    private SchematronPatternBase? _scope;

    internal ExpansionRun(
        IReadOnlyList<SchematronRules> containers,
        IReadOnlyList<SchematronPatternBase> patterns,
        IProblemSink problems
    )
    {
        _problems = problems;
        foreach (var container in containers)
        {
            Catalog(container.Rules, null);
        }

        foreach (var pattern in patterns)
        {
            Catalog(pattern.Rules, pattern);
        }
    }

    internal bool Failed { get; private set; }

    internal SchematronPatternBase ExpandPattern(SchematronPatternBase pattern)
    {
        _scope = pattern;
        var changed = false;
        var rules = new List<SchematronRule>(pattern.Rules.Count);
        foreach (var rule in pattern.Rules)
        {
            if (rule.IsAbstract)
            {
                changed = true;
                continue;
            }

            var expanded = ExpandRule(rule);
            changed |= !ReferenceEquals(expanded, rule);
            rules.Add(expanded);
        }

        if (!changed)
        {
            return pattern;
        }

        return pattern is SchematronGroup
            ? new SchematronGroup(
                pattern.Location,
                pattern.Id,
                pattern.IsAbstract,
                pattern.IsA,
                pattern.Documents,
                pattern.Role,
                pattern.Title,
                pattern.Paragraphs,
                pattern.Parameters,
                pattern.Lets,
                rules,
                pattern.ExpandedFrom
            )
            {
                BaseUri = pattern.BaseUri,
                ScopeNamespaces = pattern.ScopeNamespaces,
            }
            : new SchematronPattern(
                pattern.Location,
                pattern.Id,
                pattern.IsAbstract,
                pattern.IsA,
                pattern.Documents,
                pattern.Role,
                pattern.Title,
                pattern.Paragraphs,
                pattern.Parameters,
                pattern.Lets,
                rules,
                pattern.ExpandedFrom
            )
            {
                BaseUri = pattern.BaseUri,
                ScopeNamespaces = pattern.ScopeNamespaces,
            };
    }

    private void Catalog(IReadOnlyList<SchematronRule> rules, SchematronPatternBase? owner)
    {
        foreach (var rule in rules)
        {
            if (rule.Id is { } id && !_catalog.ContainsKey(id))
            {
                _catalog.Add(id, (rule, owner));
            }
        }
    }

    private SchematronRule ExpandRule(SchematronRule rule)
    {
        var body = Merge(rule, true);
        return body is null || ReferenceEquals(body.Items, rule.Items)
            ? rule
            : new SchematronRule(
                rule.Location,
                rule.Id,
                rule.Context,
                rule.VisitEach,
                rule.Flags,
                rule.Role,
                rule.Subject,
                rule.IsAbstract,
                rule.Title,
                body.Lets,
                body.Items,
                rule.ExpandedFrom
            )
            {
                BaseUri = rule.BaseUri,
                ScopeNamespaces = rule.ScopeNamespaces,
            };
    }

    // The lets and items of the rule with every extends by id replaced by the expanded body of its target.
    // The recursion depth is the length of the extends chain, which Target caps at MaxChainDepth.
    private RuleBody? Merge(SchematronRule rule, bool outermost)
    {
        if (!HasRuleExtends(rule))
        {
            return new RuleBody(rule.Lets, rule.Items);
        }

        var lets = new List<SchematronLet>();
        var items = new List<SchematronNode>(rule.Items.Count);
        var ok = true;
        foreach (var item in rule.Items)
        {
            if (item is not SchematronExtends { Rule: { } target } extends)
            {
                items.Add(item);
                continue;
            }

            var body = Target(target, extends);
            if (body is null)
            {
                ok = false;
                continue;
            }

            lets.AddRange(body.Lets);
            if (outermost)
            {
                AddNumbered(items, body.Items, target);
            }
            else
            {
                items.AddRange(body.Items);
            }
        }

        if (!ok)
        {
            Failed = true;
            return null;
        }

        lets.AddRange(rule.Lets);
        return new RuleBody(lets, items);
    }

    // The assertions of one extends are copies: each gets the next ordinal of its abstract rule, unless a pattern expansion numbered it.
    private void AddNumbered(List<SchematronNode> items, IReadOnlyList<SchematronNode> body, string target)
    {
        _ = _expansions.TryGetValue(target, out var expansion);
        _expansions[target] = ++expansion;
        foreach (var item in body)
        {
            items.Add(
                item is SchematronAssertion { Expansion: 0 } assertion ? assertion.WithExpansion(expansion) : item
            );
        }
    }

    private RuleBody? Target(string id, SchematronExtends extends)
    {
        if (!_catalog.TryGetValue(id, out var entry))
        {
            Report(
                SchematronDiagnosticCodes.IdrefUnresolved,
                $"The extends element names the rule '{id}', which does not exist.",
                extends
            );
            return null;
        }

        var target = entry.Rule;
        if (!target.IsAbstract)
        {
            Report(
                SchematronDiagnosticCodes.AbstractTargetInvalid,
                $"The extends element names the rule '{id}', which is not abstract.",
                extends
            );
            return null;
        }

        if (entry.Owner is not null && !ReferenceEquals(entry.Owner, _scope))
        {
            Report(
                SchematronDiagnosticCodes.AbstractTargetInvalid,
                $"The extends element names the abstract rule '{id}' of another pattern, which is visible only inside its own pattern.",
                extends
            );
            return null;
        }

        if (_bodies.TryGetValue(id, out var known))
        {
            return known;
        }

        if (!_visiting.Add(id))
        {
            Report(
                SchematronDiagnosticCodes.AbstractTargetInvalid,
                $"The extends element closes a cycle through the abstract rule '{id}'.",
                extends
            );
            return null;
        }

        if (_visiting.Count > MaxChainDepth)
        {
            _ = _visiting.Remove(id);
            Report(
                SchematronDiagnosticCodes.AbstractTargetInvalid,
                $"The extends chain through the abstract rule '{id}' is longer than {MaxChainDepth} rules.",
                extends
            );
            _bodies[id] = null;
            return null;
        }

        var body = Merge(target, false);
        _ = _visiting.Remove(id);
        _bodies[id] = body;
        return body;
    }

    private void Report(DiagnosticCode code, string message, SchematronExtends at)
    {
        Failed = true;
        _problems.Add(new SchematronProblem(code, message, at.Location));
    }

    private static bool HasRuleExtends(SchematronRule rule)
    {
        foreach (var item in rule.Items)
        {
            if (item is SchematronExtends { Rule: not null })
            {
                return true;
            }
        }

        return false;
    }

    private sealed class RuleBody
    {
        internal RuleBody(IReadOnlyList<SchematronLet> lets, IReadOnlyList<SchematronNode> items)
        {
            Lets = lets;
            Items = items;
        }

        internal IReadOnlyList<SchematronLet> Lets { get; }

        internal IReadOnlyList<SchematronNode> Items { get; }
    }
}
