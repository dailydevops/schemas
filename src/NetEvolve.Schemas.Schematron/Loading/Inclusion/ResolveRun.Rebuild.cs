namespace NetEvolve.Schemas.Schematron.Loading.Inclusion;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Parsing.Core;

/// <summary>Phase two: the models rebuilt with every reference replaced by the resolved model of its document.</summary>
internal sealed partial class ResolveRun
{
    private SchematronNode Rebuild(InclusionModule module)
    {
        switch (module.Model)
        {
            case SchematronSchema schema:
                var schemaParts = RebuildContainer(schema);
                var namespaces = new List<SchematronNamespace>(schema.Namespaces.Count);
                Interleave(schema.Namespaces, namespaces, schema.Includes, static i => i.NamespaceIndex, NamespacesOf);
                var phases = new List<SchematronPhase>(schema.Phases.Count);
                Interleave(RebuildPhases(schema.Phases), phases, schema.Includes, static i => i.PhaseIndex, PhasesOf);
                return new SchematronSchema(
                    schema.Location,
                    schemaParts.Title,
                    schemaParts.Paragraphs.ToArray(),
                    schemaParts.Parameters.ToArray(),
                    schemaParts.Lets.ToArray(),
                    schemaParts.Patterns.ToArray(),
                    schemaParts.Diagnostics,
                    schemaParts.Properties,
                    schema.Id,
                    schema.SchemaVersion,
                    schema.EditionText,
                    schema.Edition,
                    schema.DefaultPhase,
                    schema.QueryBinding,
                    namespaces,
                    phases,
                    schemaParts.Rules.ToArray(),
                    schemaParts.Foreign.ToArray()
                )
                {
                    BaseUri = schema.BaseUri,
                    ScopeNamespaces = schema.ScopeNamespaces,
                };
            case SchematronLibrary library:
                var libraryParts = RebuildContainer(library);
                return new SchematronLibrary(
                    library.Location,
                    libraryParts.Title,
                    libraryParts.Paragraphs.ToArray(),
                    libraryParts.Parameters.ToArray(),
                    libraryParts.Lets.ToArray(),
                    libraryParts.Patterns.ToArray(),
                    libraryParts.Diagnostics,
                    libraryParts.Properties,
                    libraryParts.Rules.ToArray(),
                    libraryParts.Foreign.ToArray()
                );
            case SchematronPhase phase:
                return RebuildPhase(phase);
            case SchematronDiagnostics diagnostics:
                return RebuildDiagnostics(diagnostics)!;
            case SchematronRules rules:
                return RebuildRules(rules);
            case SchematronPatternBase pattern:
                return RebuildPattern(pattern);
            case SchematronRule rule:
                return RebuildRule(rule);
            default:
                return module.Model;
        }
    }

    private ContainerParts RebuildContainer(SchematronContainer container)
    {
        var parts = new ContainerParts
        {
            Title = container.Title,
            Diagnostics = RebuildDiagnostics(container.Diagnostics),
            Properties = container.Properties,
        };

        var patterns = new List<SchematronPatternBase>(container.Patterns.Count);
        foreach (var pattern in container.Patterns)
        {
            patterns.Add(RebuildPattern(pattern));
        }

        var includes = container.Includes;
        Interleave(container.Paragraphs, parts.Paragraphs, includes, static i => i.ParagraphIndex, ParagraphsOf);
        Interleave(patterns, parts.Patterns, includes, static i => i.Index, PatternsOf);
        Interleave(container.Lets, parts.Lets, includes, static i => i.LetIndex, LetsOf);
        Interleave(container.Parameters, parts.Parameters, includes, static i => i.ParameterIndex, ParametersOf);
        Interleave(container.ForeignElements, parts.Foreign, includes, static i => i.ForeignIndex, ForeignOf);

        foreach (var rules in container.Rules)
        {
            parts.Rules.Add(RebuildRules(rules));
        }

        foreach (var include in includes)
        {
            switch (_children[include].Resolved)
            {
                case SchematronLibrary library:
                    parts.Rules.AddRange(library.Rules);
                    parts.Diagnostics = Combine(parts.Diagnostics, library.Diagnostics);
                    parts.Properties = Combine(parts.Properties, library.Properties);
                    break;
                case SchematronRules rules:
                    parts.Rules.Add(rules);
                    break;
                case SchematronDiagnostics diagnostics:
                    parts.Diagnostics = Combine(parts.Diagnostics, diagnostics);
                    break;
                case SchematronProperties properties:
                    parts.Properties = Combine(parts.Properties, properties);
                    break;
                case SchematronTitle title:
                    parts.Title ??= title;
                    break;
                default:
                    break;
            }
        }

        return parts;
    }

    private SchematronDiagnostics? RebuildDiagnostics(SchematronDiagnostics? diagnostics)
    {
        if (diagnostics is null || diagnostics.Includes.Count == 0)
        {
            return diagnostics;
        }

        var items = new List<SchematronDiagnostic>(diagnostics.Items.Count + diagnostics.Includes.Count);
        Interleave(
            diagnostics.Items,
            items,
            diagnostics.Includes,
            static i => i.Index,
            static resolved => resolved is SchematronDiagnostic d ? [d] : Array.Empty<SchematronDiagnostic>()
        );
        return new SchematronDiagnostics(diagnostics.Location, items);
    }

    private SchematronPhase[] RebuildPhases(IReadOnlyList<SchematronPhase> phases)
    {
        var rebuilt = new SchematronPhase[phases.Count];
        for (var i = 0; i < rebuilt.Length; i++)
        {
            rebuilt[i] = RebuildPhase(phases[i]);
        }

        return rebuilt;
    }

    private SchematronPhase RebuildPhase(SchematronPhase phase)
    {
        if (phase.Includes.Count == 0)
        {
            return phase;
        }

        var paragraphs = new List<SchematronParagraph>();
        var lets = new List<SchematronLet>();
        var actives = new List<SchematronActive>();
        var includes = phase.Includes;
        Interleave(
            phase.Paragraphs,
            paragraphs,
            includes,
            static i => i.ParagraphIndex,
            static r => r is SchematronParagraph p ? [p] : Array.Empty<SchematronParagraph>()
        );
        Interleave(
            phase.Lets,
            lets,
            includes,
            static i => i.LetIndex,
            static r => r is SchematronLet l ? [l] : Array.Empty<SchematronLet>()
        );
        Interleave(
            phase.Actives,
            actives,
            includes,
            static i => i.Index,
            static r => r is SchematronActive a ? [a] : Array.Empty<SchematronActive>()
        );
        return new SchematronPhase(phase.Location, phase.Id, phase.From, phase.When, paragraphs, lets, actives);
    }

    // The own entries in order, with the contribution of each include before the entry its index names.
    private void Interleave<T>(
        IReadOnlyList<T> own,
        List<T> into,
        IReadOnlyList<SchematronInclude> includes,
        Func<SchematronInclude, int> index,
        Func<SchematronNode, IReadOnlyList<T>> contribution
    )
    {
        var cursor = 0;
        for (var k = 0; k <= own.Count; k++)
        {
            for (; cursor < includes.Count && index(includes[cursor]) == k; cursor++)
            {
                into.AddRange(contribution(_children[includes[cursor]].Resolved!));
            }

            if (k < own.Count)
            {
                into.Add(own[k]);
            }
        }
    }

    private static IReadOnlyList<SchematronPatternBase> PatternsOf(SchematronNode resolved) =>
        resolved switch
        {
            SchematronLibrary library => library.Patterns,
            SchematronPatternBase pattern => [pattern],
            _ => Array.Empty<SchematronPatternBase>(),
        };

    private static IReadOnlyList<SchematronRule> RulesOf(SchematronNode resolved) =>
        resolved is SchematronRule rule ? [rule] : Array.Empty<SchematronRule>();

    private static IReadOnlyList<SchematronLet> LetsOf(SchematronNode resolved) =>
        resolved switch
        {
            SchematronLibrary library => library.Lets,
            SchematronLet let => [let],
            _ => Array.Empty<SchematronLet>(),
        };

    private static IReadOnlyList<SchematronParameter> ParametersOf(SchematronNode resolved) =>
        resolved switch
        {
            SchematronLibrary library => library.Parameters,
            SchematronParameter parameter => [parameter],
            _ => Array.Empty<SchematronParameter>(),
        };

    // The title and paragraphs of an included library are dropped (see ModelResolver).
    private static IReadOnlyList<SchematronParagraph> ParagraphsOf(SchematronNode resolved) =>
        resolved is SchematronParagraph paragraph ? [paragraph] : Array.Empty<SchematronParagraph>();

    private static IReadOnlyList<SchematronNamespace> NamespacesOf(SchematronNode resolved) =>
        resolved is SchematronNamespace ns ? [ns] : Array.Empty<SchematronNamespace>();

    private static IReadOnlyList<SchematronPhase> PhasesOf(SchematronNode resolved) =>
        resolved is SchematronPhase phase ? [phase] : Array.Empty<SchematronPhase>();

    private static IReadOnlyList<SchematronForeignElement> ForeignOf(SchematronNode resolved) =>
        resolved is SchematronLibrary library ? library.ForeignElements : Array.Empty<SchematronForeignElement>();

    private static SchematronDiagnostics? Combine(SchematronDiagnostics? own, SchematronDiagnostics? other)
    {
        if (own is null || other is null)
        {
            return own ?? other;
        }

        var items = new List<SchematronDiagnostic>(own.Items);
        items.AddRange(other.Items);
        return new SchematronDiagnostics(own.Location, items);
    }

    private static SchematronProperties? Combine(SchematronProperties? own, SchematronProperties? other)
    {
        if (own is null || other is null)
        {
            return own ?? other;
        }

        var items = new List<SchematronProperty>(own.Items);
        items.AddRange(other.Items);
        return new SchematronProperties(own.Location, items);
    }

    private SchematronRules RebuildRules(SchematronRules container)
    {
        var rules = RebuildAll(container.Rules, out var changed);
        return changed
            ? new SchematronRules(container.Location, container.Id, container.Title, container.Paragraphs, rules)
            : container;
    }

    private SchematronRule[] RebuildAll(IReadOnlyList<SchematronRule> source, out bool changed)
    {
        changed = false;
        var rebuilt = new SchematronRule[source.Count];
        for (var i = 0; i < rebuilt.Length; i++)
        {
            rebuilt[i] = RebuildRule(source[i]);
            changed |= !ReferenceEquals(rebuilt[i], source[i]);
        }

        return rebuilt;
    }

    private SchematronPatternBase RebuildPattern(SchematronPatternBase pattern)
    {
        var rebuilt = RebuildAll(pattern.Rules, out var changed);
        if (!changed && pattern.Includes.Count == 0)
        {
            return pattern;
        }

        var includes = pattern.Includes;
        var rules = new List<SchematronRule>(rebuilt.Length + includes.Count);
        var paragraphs = new List<SchematronParagraph>(pattern.Paragraphs.Count);
        var parameters = new List<SchematronParameter>(pattern.Parameters.Count);
        var lets = new List<SchematronLet>(pattern.Lets.Count);
        Interleave(rebuilt, rules, includes, static i => i.Index, RulesOf);
        Interleave(pattern.Paragraphs, paragraphs, includes, static i => i.ParagraphIndex, ParagraphsOf);
        Interleave(pattern.Parameters, parameters, includes, static i => i.ParameterIndex, ParametersOf);
        Interleave(pattern.Lets, lets, includes, static i => i.LetIndex, LetsOf);
        var title = pattern.Title;
        foreach (var include in includes)
        {
            if (_children[include].Resolved is SchematronTitle included)
            {
                title ??= included;
            }
        }
        return pattern is SchematronGroup
            ? new SchematronGroup(
                pattern.Location,
                pattern.Id,
                pattern.IsAbstract,
                pattern.IsA,
                pattern.Documents,
                pattern.Role,
                title,
                paragraphs,
                parameters,
                lets,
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
                title,
                paragraphs,
                parameters,
                lets,
                rules,
                pattern.ExpandedFrom
            )
            {
                BaseUri = pattern.BaseUri,
                ScopeNamespaces = pattern.ScopeNamespaces,
            };
    }

    // An include is replaced by its element; an extends with href by the variables and items of the abstract rule of its
    // library: the variables of the target come first, the items take the position of the extends (as the expansion by id does).
    private SchematronRule RebuildRule(SchematronRule rule)
    {
        if (!HasReference(rule))
        {
            return rule;
        }

        var own = new List<SchematronLet>();
        var includes = new List<SchematronInclude>();
        var title = rule.Title;
        var items = new List<SchematronNode>(rule.Items.Count);
        foreach (var item in rule.Items)
        {
            if (item is SchematronInclude include)
            {
                switch (_children[include].Resolved!)
                {
                    case SchematronTitle included:
                        title ??= included;
                        break;
                    case SchematronLet:
                        break;
                    case var resolved:
                        items.Add(resolved);
                        break;
                }

                includes.Add(include);
            }
            else if (item is SchematronExtends { Href: not null } extends)
            {
                var target = AbstractRuleOf(extends);
                if (target is null)
                {
                    continue;
                }

                own.AddRange(target.Lets);
                items.AddRange(target.Items);
            }
            else
            {
                items.Add(item);
            }
        }

        // The variables of an included document sit at the position of the include among the own variables.
        var lets = new List<SchematronLet>(own.Count + rule.Lets.Count + includes.Count);
        lets.AddRange(own);
        Interleave(rule.Lets, lets, includes, static i => i.LetIndex, LetsOf);
        return new SchematronRule(
            rule.Location,
            rule.Id,
            rule.Context,
            rule.VisitEach,
            rule.Flags,
            rule.Role,
            rule.Subject,
            rule.IsAbstract,
            title,
            lets,
            items,
            rule.ExpandedFrom
        )
        {
            BaseUri = rule.BaseUri,
            ScopeNamespaces = rule.ScopeNamespaces,
        };
    }

    private static bool HasReference(SchematronRule rule)
    {
        foreach (var item in rule.Items)
        {
            if (item is SchematronInclude or SchematronExtends { Href: not null })
            {
                return true;
            }
        }

        return false;
    }

    private SchematronRule? AbstractRuleOf(SchematronExtends extends)
    {
        var module = _children[extends];
        if (module.Resolved is SchematronRule selected)
        {
            // A fragment identifier selected one rule, which must be abstract to be extended (#575); a whole document with a
            // rule root is accepted abstract or not, and its own extends are already merged (the module is rebuilt first).
            var fragment = extends.Href!.AsSpan().IndexOf('#') >= 0;
            if (fragment && !selected.IsAbstract)
            {
                Report(
                    SchematronDiagnosticCodes.ModuleInvalid,
                    $"The rule selected in the module '{module.SystemId}' is not abstract.",
                    extends.Location
                );
            }

            return !fragment || selected.IsAbstract ? selected : null;
        }

        var library = (SchematronLibrary)module.Resolved!;
        SchematronRule? found = null;
        var count = 0;
        foreach (var container in library.Rules)
        {
            Count(container.Rules, ref found, ref count);
        }

        foreach (var pattern in library.Patterns)
        {
            Count(pattern.Rules, ref found, ref count);
        }

        if (count != 1)
        {
            Report(
                SchematronDiagnosticCodes.ModuleInvalid,
                $"The library '{module.SystemId}' must hold exactly one abstract rule, but holds {count}.",
                extends.Location
            );
        }

        return count == 1 ? found : null;
    }

    private static void Count(IReadOnlyList<SchematronRule> rules, ref SchematronRule? found, ref int count)
    {
        foreach (var rule in rules)
        {
            if (rule.IsAbstract)
            {
                found = rule;
                count++;
            }
        }
    }
}
