namespace NetEvolve.Schemas.Xsd.ContentModels.Automaton;

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NetEvolve.Schemas;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Diagnostics;

/// <summary>
/// Compiles an <see cref="AutomatonParticle"/> tree into a <see cref="CountingAutomaton"/> (design #146 DP-7): leaf
/// particles become positions, the Glushkov first, last, and follow relations become transitions, and a particle whose
/// range is not <c>{1,1}</c>, <c>{0,1}</c>, <c>{0,unbounded}</c>, or <c>{1,unbounded}</c> gets one counter slot.
/// </summary>
/// <remarks>
/// <para>
/// Limitations: two internal, non-configurable ceilings apply per model, 65,536 positions and 1,048,576 stored
/// transitions. The follow relation is not materialized per source: a repeated node and a run of nullable sequence
/// members share one list of targets, so a flat choice with many alternatives under <c>maxOccurs="unbounded"</c> and a
/// long run of optional elements stay linear; only a source that leaves a counted particle with a minimum of two or more
/// carries a private list. The transitions of one source are scanned linearly when matching.
/// </para>
/// <para>
/// A particle with <c>maxOccurs</c> of zero is removed. A choice without alternatives matches nothing unless
/// <c>minOccurs</c> is zero.
/// </para>
/// </remarks>
internal static class CountingAutomatonCompiler
{
    /// <summary>The ceiling of positions per content model, the figure of design #122.</summary>
    internal const int MaxPositions = 65_536;

    /// <summary>The ceiling of transitions per content model.</summary>
    internal const int MaxTransitions = 1 << 20;

    /// <summary>Compiles a particle tree.</summary>
    /// <param name="root">The root particle.</param>
    /// <param name="reporter">The reporter for the ceilings.</param>
    /// <param name="location">The location reported with a ceiling issue.</param>
    /// <returns>The automaton, or <see langword="null"/> when a ceiling is exceeded (and reported).</returns>
    internal static CountingAutomaton? Compile(
        AutomatonParticle root,
        XsdIssueReporter reporter,
        DocumentLocation location
    )
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(reporter);

        using var builder = new Builder();
        return builder.Build(root, reporter, location);
    }

    private sealed class Node
    {
        public static readonly List<Node> NoChildren = [];

        public Node(AutomatonParticle particle, Node? parent)
        {
            Particle = particle;
            Parent = parent;
            Counted =
                particle.MaxOccurs >= 2
                && !(particle.MinOccurs <= 1 && particle.MaxOccurs == AutomatonParticle.Unbounded);
        }

        public AutomatonParticle Particle { get; }

        public Node? Parent { get; }

        public bool Counted { get; }

        // Only a sequence or a choice has children; a leaf shares the shared empty list.
        public List<Node> Children { get; set; } = NoChildren;

        public int Position { get; set; } = -1;

        public int Slot { get; set; } = -1;

        public bool BodyNullable { get; set; }

        public bool Nullable { get; set; }

        public int[] First { get; set; } = [];

        public int[] Last { get; set; } = [];

        // The shared list of the iteration of this node: its first positions, entered with no exits (-1 before the first use).
        public int IterationSegment { get; set; } = -1;
    }

    // A run of consecutive stored transitions, followed by the segment in Next (-1 for none).
    [StructLayout(LayoutKind.Auto)]
    private readonly struct Segment
    {
        public Segment(int start, int end, int next)
        {
            Start = start;
            End = end;
            Next = next;
        }

        public int Start { get; }

        public int End { get; }

        public int Next { get; }
    }

    [StructLayout(LayoutKind.Auto)]
    private readonly struct Edge
    {
        public Edge(int target, int actionStart, int actionCount)
        {
            Target = target;
            ActionStart = actionStart;
            ActionCount = actionCount;
        }

        public int Target { get; }

        public int ActionStart { get; }

        public int ActionCount { get; }
    }

    // The edges of one build: a pooled array that grows by doubling, so the many short-lived arrays of the growth do not reach the
    // garbage collector; the transitions that the automaton keeps are copied out of it.
    private sealed class EdgeBuffer : IDisposable
    {
        private Edge[] _items = ArrayPool<Edge>.Shared.Rent(64);

        public int Count { get; private set; }

        public Edge this[int index] => _items[index];

        public void Add(Edge edge)
        {
            if (Count == _items.Length)
            {
                var larger = ArrayPool<Edge>.Shared.Rent(Count * 2);
                Array.Copy(_items, larger, Count);
                ArrayPool<Edge>.Shared.Return(_items);
                _items = larger;
            }

            _items[Count++] = edge;
        }

        public void Dispose() => ArrayPool<Edge>.Shared.Return(_items);
    }

    private sealed class Builder : IDisposable
    {
        private readonly List<Node> _positions = [];
        private readonly EdgeBuffer _edges = new();
        private readonly List<Segment> _segments = [];
        private readonly List<int> _headSources = [];
        private readonly List<int> _headSegments = [];
        private readonly List<AutomatonAction> _actions = [];
        private readonly List<long> _slotMinimums = [];
        private int _slots;
        private bool _tooManyPositions;
        private bool _tooManyTransitions;

        public CountingAutomaton? Build(AutomatonParticle root, XsdIssueReporter reporter, DocumentLocation location)
        {
            // A removed root (maxOccurs zero) is the empty sequence.
            var rootNode = Create(root.MaxOccurs == 0 ? AutomatonParticle.Sequence(1, 1) : root, null);
            if (!_tooManyPositions)
            {
                Compute(rootNode);
            }

            if (_tooManyPositions)
            {
                reporter.Report(
                    XsdRuleCodes.EngineRules[0],
                    location,
                    $"The content model has more than {MaxPositions} positions."
                );
                return null;
            }

            if (_tooManyTransitions)
            {
                reporter.Report(
                    XsdRuleCodes.EngineRules[1],
                    location,
                    $"The content model has more than {MaxTransitions} transitions."
                );
                return null;
            }

            return Finish(rootNode);
        }

        private Node Create(AutomatonParticle particle, Node? parent)
        {
            var node = new Node(particle, parent);
            if (particle.Kind is AutomatonParticleKind.Element or AutomatonParticleKind.Wildcard)
            {
                node.Position = _positions.Count;
                _positions.Add(node);
                if (_positions.Count > MaxPositions)
                {
                    _tooManyPositions = true;
                }

                return node;
            }

            if (particle.Children.Length > 0)
            {
                node.Children = new List<Node>(particle.Children.Length);
            }

            foreach (var child in particle.Children)
            {
                if (child.MaxOccurs == 0)
                {
                    continue;
                }

                node.Children.Add(Create(child, node));
                if (_tooManyPositions)
                {
                    break;
                }
            }

            return node;
        }

        private void Compute(Node node)
        {
            var particle = node.Particle;
            switch (particle.Kind)
            {
                case AutomatonParticleKind.Element:
                case AutomatonParticleKind.Wildcard:
                    // One array serves both sets; the arrays are never modified.
                    node.First = node.Last = [node.Position];
                    node.BodyNullable = false;
                    break;
                case AutomatonParticleKind.Sequence:
                    ComputeSequence(node);
                    break;
                default:
                    ComputeChoice(node);
                    break;
            }

            if (_tooManyTransitions)
            {
                return;
            }

            node.Nullable = node.BodyNullable || particle.MinOccurs == 0;

            if (particle.MaxOccurs >= 2)
            {
                EmitIteration(node);
            }
        }

        // Every last position of a repeated node continues with the first positions of the node. The list is shared by the
        // positions that leave no counted particle with a minimum behind; the others carry their own list with the exits.
        private void EmitIteration(Node node)
        {
            foreach (var p in node.Last)
            {
                var source = _positions[p];
                if (!NeedsExits(source, node))
                {
                    if (node.IterationSegment < 0)
                    {
                        var shared = _edges.Count;
                        foreach (var q in node.First)
                        {
                            if (!Emit(null, _positions[q], node, true))
                            {
                                return;
                            }
                        }

                        node.IterationSegment = AddSegment(shared, -1);
                    }

                    AddHead(p + 1, node.IterationSegment);
                    continue;
                }

                var start = _edges.Count;
                foreach (var q in node.First)
                {
                    if (!Emit(source, _positions[q], node, true))
                    {
                        return;
                    }
                }

                AddHead(p + 1, AddSegment(start, -1));
            }
        }

        private int AddSegment(int start, int next)
        {
            _segments.Add(new Segment(start, _edges.Count, next));
            return _segments.Count - 1;
        }

        private void AddHead(int sourceIndex, int segment)
        {
            _headSources.Add(sourceIndex);
            _headSegments.Add(segment);
        }

        private void ComputeSequence(Node node)
        {
            var children = node.Children;
            var allNullable = true;
            foreach (var child in children)
            {
                Compute(child);
                if (_tooManyTransitions)
                {
                    return;
                }

                allNullable &= child.Nullable;
            }

            node.BodyNullable = allNullable;

            var firstEnd = 0;
            var firstLength = 0;
            while (firstEnd < children.Count)
            {
                firstLength += children[firstEnd].First.Length;
                if (!children[firstEnd++].Nullable)
                {
                    break;
                }
            }

            if (firstEnd == 1)
            {
                node.First = children[0].First;
            }
            else
            {
                var first = new int[firstLength];
                var at = 0;
                for (var i = 0; i < firstEnd; i++)
                {
                    children[i].First.CopyTo(first, at);
                    at += children[i].First.Length;
                }

                node.First = first;
            }

            var lastStart = children.Count;
            var lastLength = 0;
            while (lastStart > 0)
            {
                lastLength += children[--lastStart].Last.Length;
                if (!children[lastStart].Nullable)
                {
                    break;
                }
            }

            if (lastStart == children.Count - 1)
            {
                node.Last = children[lastStart].Last;
            }
            else
            {
                var last = new int[lastLength];
                var at = 0;
                for (var i = children.Count - 1; i >= lastStart; i--)
                {
                    children[i].Last.CopyTo(last, at);
                    at += children[i].Last.Length;
                }

                node.Last = last;
            }

            // The follow list of a member is its next members up to the first one that is not nullable, a suffix of the list
            // of the member before it, so one chain of lists serves every position that leaves no counted particle with a
            // minimum behind.
            int[]? chain = null;
            for (var i = 0; i < children.Count - 1; i++)
            {
                foreach (var p in children[i].Last)
                {
                    var source = _positions[p];
                    if (!NeedsExits(source, node))
                    {
                        chain ??= BuildChain(node);
                        if (chain is null)
                        {
                            return;
                        }

                        AddHead(p + 1, chain[i + 1]);
                        continue;
                    }

                    var start = _edges.Count;
                    for (var j = i + 1; j < children.Count; j++)
                    {
                        foreach (var q in children[j].First)
                        {
                            if (!Emit(source, _positions[q], node, false))
                            {
                                return;
                            }
                        }

                        if (!children[j].Nullable)
                        {
                            break;
                        }
                    }

                    AddHead(p + 1, AddSegment(start, -1));
                }
            }
        }

        // The segment per member that holds the transitions into the member, linked to the segment of the next member while
        // the member is nullable; null when the ceiling is exceeded.
        private int[]? BuildChain(Node node)
        {
            var children = node.Children;
            var chain = new int[children.Count];
            for (var j = children.Count - 1; j >= 1; j--)
            {
                var start = _edges.Count;
                foreach (var q in children[j].First)
                {
                    if (!Emit(null, _positions[q], node, false))
                    {
                        return null;
                    }
                }

                chain[j] = AddSegment(start, j + 1 < children.Count && children[j].Nullable ? chain[j + 1] : -1);
            }

            return chain;
        }

        private void ComputeChoice(Node node)
        {
            var anyNullable = false;
            var firstLength = 0;
            var lastLength = 0;
            foreach (var child in node.Children)
            {
                Compute(child);
                if (_tooManyTransitions)
                {
                    return;
                }

                anyNullable |= child.Nullable;
                firstLength += child.First.Length;
                lastLength += child.Last.Length;
            }

            var first = new int[firstLength];
            var last = new int[lastLength];
            var firstAt = 0;
            var lastAt = 0;
            foreach (var child in node.Children)
            {
                child.First.CopyTo(first, firstAt);
                firstAt += child.First.Length;
                child.Last.CopyTo(last, lastAt);
                lastAt += child.Last.Length;
            }

            node.First = first;
            node.Last = last;
            node.BodyNullable = anyNullable;
        }

        private bool Emit(Node? source, Node target, Node top, bool iterate)
        {
            if (_edges.Count >= MaxTransitions)
            {
                _tooManyTransitions = true;
                return false;
            }

            var start = _actions.Count;
            if (source is not null)
            {
                AddExits(source, top);
            }

            if (iterate)
            {
                var max = top.Particle.MaxOccurs;
                if (top.Counted)
                {
                    // An unbounded counter saturates at its minimum, so its configurations stay finite.
                    _actions.Add(
                        new AutomatonAction(
                            AutomatonActionKind.Iterate,
                            SlotOf(top),
                            max,
                            max == AutomatonParticle.Unbounded ? top.Particle.MinOccurs : max
                        )
                    );
                }
            }

            AddEnters(target, top);
            _edges.Add(new Edge(target.Position, start, _actions.Count - start));
            return true;
        }

        // A counter is at least one once entered, and a nullable body lets empty iterations pad the minimum.
        private static bool NeedsExit(Node x) => x.Counted && !x.BodyNullable && x.Particle.MinOccurs >= 2;

        private static bool NeedsExits(Node from, Node? top)
        {
            for (var x = from; x != top && x is not null; x = x.Parent)
            {
                if (NeedsExit(x))
                {
                    return true;
                }
            }

            return false;
        }

        private void AddExits(Node from, Node? top)
        {
            for (var x = from; x != top && x is not null; x = x.Parent)
            {
                if (NeedsExit(x))
                {
                    _actions.Add(new AutomatonAction(AutomatonActionKind.Exit, SlotOf(x), x.Particle.MinOccurs, 0));
                }
            }
        }

        private void AddEnters(Node from, Node? top)
        {
            for (var x = from; x != top && x is not null; x = x.Parent)
            {
                if (x.Counted)
                {
                    _actions.Add(new AutomatonAction(AutomatonActionKind.Enter, SlotOf(x), 1, 0));
                }
            }
        }

        private int SlotOf(Node node)
        {
            if (node.Slot < 0)
            {
                node.Slot = _slots++;
                _slotMinimums.Add(node.Particle.MinOccurs);
            }

            return node.Slot;
        }

        /// <summary>Counting sort of the list heads by source, stable so the order of the lists of one source is kept.</summary>
        private int[] GroupHeads(int positionCount, out int[] heads)
        {
            var headStart = new int[positionCount + 2];
            foreach (var source in _headSources)
            {
                headStart[source + 1]++;
            }

            for (var i = 0; i <= positionCount; i++)
            {
                headStart[i + 1] += headStart[i];
            }

            var next = new int[positionCount + 1];
            Array.Copy(headStart, next, positionCount + 1);
            heads = new int[_headSources.Count];
            for (var i = 0; i < heads.Length; i++)
            {
                heads[next[_headSources[i]]++] = _headSegments[i];
            }

            return headStart;
        }

        public void Dispose() => _edges.Dispose();

        private CountingAutomaton? Finish(Node root)
        {
            var positionCount = _positions.Count;

            var first = _edges.Count;
            foreach (var q in root.First)
            {
                var start = _actions.Count;
                AddEnters(_positions[q], null);
                _edges.Add(new Edge(q, start, _actions.Count - start));
            }

            AddHead(0, AddSegment(first, -1));

            var finalStart = new int[positionCount + 1];
            var finalCount = new int[positionCount + 1];
            for (var i = 0; i < finalStart.Length; i++)
            {
                finalStart[i] = -1;
            }

            if (root.Nullable)
            {
                finalStart[0] = 0;
            }

            foreach (var p in root.Last)
            {
                var start = _actions.Count;
                AddExits(_positions[p], null);
                finalStart[p + 1] = start;
                finalCount[p + 1] = _actions.Count - start;
            }

            var headStart = GroupHeads(positionCount, out var heads);
            var transitions = new AutomatonTransition[_edges.Count];
            for (var i = 0; i < transitions.Length; i++)
            {
                var edge = _edges[i];
                transitions[i] = new AutomatonTransition(edge.Target, edge.ActionStart, edge.ActionCount);
            }

            var segmentStart = new int[_segments.Count];
            var segmentEnd = new int[_segments.Count];
            var segmentNext = new int[_segments.Count];
            for (var i = 0; i < segmentStart.Length; i++)
            {
                segmentStart[i] = _segments[i].Start;
                segmentEnd[i] = _segments[i].End;
                segmentNext[i] = _segments[i].Next;
            }

            var names = new int[positionCount][];
            var wildcards = new IWildcard?[positionCount];
            for (var i = 0; i < positionCount; i++)
            {
                var particle = _positions[i].Particle;
                names[i] = particle.NameIds ?? [];
                wildcards[i] = particle.WildcardComponent;
            }

            return new CountingAutomaton(
                names,
                wildcards,
                headStart,
                heads,
                segmentStart,
                segmentEnd,
                segmentNext,
                transitions,
                _actions.ToArray(),
                finalStart,
                finalCount,
                _slots,
                _slotMinimums.ToArray()
            );
        }
    }
}
