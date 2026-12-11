namespace NetEvolve.Schemas.Schematron.Evaluation.Dispatch;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Evaluation.Patterns;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The rule index of the active patterns (SCH-72), derived from the compiled rule contexts: per node kind the patterns that have a
/// context without a name test (the fallback list), and per node kind and expanded name the patterns that have a context for that
/// name, merged with the fallback list. A context lists the node kinds it can match and the expanded names of its last step
/// (<see cref="CompiledPattern.CandidateNames"/>). Immutable after construction and shared by every run of the same patterns.
/// </summary>
internal sealed class DispatchTable
{
    /// <summary>The number of node kind positions: document, element, attribute, text, comment, processing instruction.</summary>
    internal const int KindCount = 6;

    private readonly RuleCandidates?[] _any = new RuleCandidates?[KindCount];
    private readonly Dictionary<XPathQName, RuleCandidates>?[] _named = new Dictionary<XPathQName, RuleCandidates>?[
        KindCount
    ];

    /// <summary>Initializes a new instance of the <see cref="DispatchTable"/> class.</summary>
    /// <param name="sets">The active patterns in document order.</param>
    internal DispatchTable(IReadOnlyList<CompiledRuleSet> sets)
    {
        ArgumentNullException.ThrowIfNull(sets);

        SetCount = sets.Count;
        var any = new List<int>?[KindCount][];
        var named = new Dictionary<XPathQName, List<int>?[]>?[KindCount];
        for (var set = 0; set < sets.Count; set++)
        {
            var rules = sets[set].Rules;
            for (var r = 0; r < rules.Length; r++)
            {
                Add(any, named, rules[r].Context, set, r);
            }
        }

        // A node with a name that a context lists is a candidate of the contexts without a name test as well; both lists ascend.
        for (var position = 0; position < KindCount; position++)
        {
            var fallback = any[position];
            _any[position] = fallback is null ? null : Freeze(fallback);
            if (named[position] is not { } table)
            {
                continue;
            }

            var frozen = _named[position] = [];
            foreach (var pair in table)
            {
                frozen.Add(pair.Key, Freeze(fallback is null ? pair.Value : Merge(pair.Value, fallback)));
            }
        }
    }

    /// <summary>Gets the number of patterns.</summary>
    internal int SetCount { get; }

    /// <summary>Determines whether a node kind has contexts with a name test, so that the name of a node matters.</summary>
    /// <param name="position">The node kind position.</param>
    /// <returns><see langword="true"/> when at least one context of this kind lists a name.</returns>
    internal bool HasNames(int position) => _named[position] is not null;

    /// <summary>Gets the patterns that can match a node.</summary>
    /// <param name="position">The node kind position.</param>
    /// <param name="name">The expanded name of the node; ignored when <see cref="HasNames"/> is <see langword="false"/>.</param>
    /// <returns>The patterns and, per pattern, its rules that can match; <see langword="null"/> when no pattern can match such a node.</returns>
    internal RuleCandidates? Candidates(int position, XPathQName name) =>
        _named[position] is { } table && table.TryGetValue(name, out var candidates) ? candidates : _any[position];

    /// <summary>Gets the position of a node kind in the tables.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The position, or -1 for a kind that is never visited.</returns>
    internal static int PositionOf(QueryNodeKinds kind) =>
        kind switch
        {
            QueryNodeKinds.Document => 0,
            QueryNodeKinds.Element => 1,
            QueryNodeKinds.Attribute => 2,
            QueryNodeKinds.Text => 3,
            QueryNodeKinds.Comment => 4,
            QueryNodeKinds.ProcessingInstruction => 5,
            _ => -1,
        };

    private static QueryNodeKinds KindAt(int position) =>
        position switch
        {
            0 => QueryNodeKinds.Document,
            1 => QueryNodeKinds.Element,
            2 => QueryNodeKinds.Attribute,
            3 => QueryNodeKinds.Text,
            4 => QueryNodeKinds.Comment,
            _ => QueryNodeKinds.ProcessingInstruction,
        };

    private void Add(
        List<int>?[][] any,
        Dictionary<XPathQName, List<int>?[]>?[] named,
        CompiledPattern context,
        int set,
        int rule
    )
    {
        for (var position = 0; position < KindCount; position++)
        {
            if ((context.NodeKinds & KindAt(position)) == QueryNodeKinds.None)
            {
                continue;
            }

            if (context.CandidateNames.Length == 0)
            {
                Append((any[position] ??= new List<int>?[SetCount]), set, rule);
                continue;
            }

            var table = named[position] ??= [];
            foreach (var name in context.CandidateNames)
            {
                if (!table.TryGetValue(name, out var lists))
                {
                    lists = new List<int>?[SetCount];
                    table.Add(name, lists);
                }

                Append(lists, set, rule);
            }
        }
    }

    // A context can list a name twice; the rule is added once.
    private static void Append(List<int>?[] lists, int set, int rule)
    {
        var list = lists[set] ??= [];
        if (list.Count == 0 || list[list.Count - 1] != rule)
        {
            list.Add(rule);
        }
    }

    private static List<int>?[] Merge(List<int>?[] named, List<int>?[] fallback)
    {
        var merged = new List<int>?[named.Length];
        for (var set = 0; set < merged.Length; set++)
        {
            var left = named[set];
            var right = fallback[set];
            if (left is null || right is null)
            {
                merged[set] = left ?? right;
                continue;
            }

            var list = new List<int>(left.Count + right.Count);
            int l = 0,
                r = 0;
            while (l < left.Count || r < right.Count)
            {
                var next = r == right.Count || (l < left.Count && left[l] <= right[r]) ? left[l++] : right[r++];
                if (list.Count == 0 || list[list.Count - 1] != next)
                {
                    list.Add(next);
                }
            }

            merged[set] = list;
        }

        return merged;
    }

    private static RuleCandidates Freeze(List<int>?[] lists)
    {
        var count = 0;
        foreach (var list in lists)
        {
            if (list is not null)
            {
                count++;
            }
        }

        var sets = new int[count];
        var rules = new int[count][];
        var next = 0;
        for (var set = 0; set < lists.Length; set++)
        {
            if (lists[set] is { } list)
            {
                sets[next] = set;
                rules[next++] = [.. list];
            }
        }

        return new RuleCandidates(sets, rules);
    }
}
