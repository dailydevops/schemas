namespace NetEvolve.Schemas.Xsd.ContentModels.Automaton;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Contracts;

/// <summary>
/// The run state of one element frame over a <see cref="CountingAutomaton"/>: a bounded set of configurations, each a
/// position and its counters (design #146 DP-8 sub-decision A1). Names stay deterministic for a valid model; only the
/// counters are nondeterministic, as in <c>(a{2,3}){2}</c>.
/// </summary>
/// <remarks>
/// <para>
/// Limitations: the set holds at most <see cref="MaxConfigurations"/> configurations, an internal, non-configurable
/// ceiling over the counted nesting. A step that would exceed it is rejected and sets <see cref="CeilingExceeded"/>;
/// the validator (XSD-13) reports it. The check runs before a candidate's guards and de-duplication, so a set of exactly
/// <see cref="MaxConfigurations"/> configurations can be flagged by a candidate that would have been dropped
/// (conservative). The seam <see cref="IContentModelMatcher"/> carries no counters
/// (<see cref="ContentModelState"/> is a position and an offset), so this run is the matcher until the validator
/// decides between this overload and a change of the seam (design #146 DP-7 gap 2). The overloads taking an
/// <see cref="XPathQName"/> reach wildcards; the one with only the id never matches a wildcard.
/// </para>
/// <para>
/// A step allocates nothing once the buffers have grown to the working set; growth is amortized and capped.
/// </para>
/// </remarks>
internal sealed class CountingRun
{
    /// <summary>The ceiling of live configurations per frame.</summary>
    internal const int MaxConfigurations = 1024;

    private const int InitialConfigurations = 8;

    // The chains of the next set live for one Expand call, so one set per thread serves every run and none holds its own.
    [ThreadStatic]
    private static MergeChains? t_chains;

    // A next set below this size is merged by a scan of the whole set, which costs less than the chain buffers it would need.
    private const int LinearMergeLimit = 8;

    private readonly CountingAutomaton _automaton;
    private readonly int _slots;
    private int[] _positions = new int[InitialConfigurations];
    private long[] _counters;
    private int[] _nextPositions = new int[InitialConfigurations];
    private long[] _nextCounters;
    private int _count;

    internal CountingRun(CountingAutomaton automaton)
    {
        ArgumentNullException.ThrowIfNull(automaton);

        _automaton = automaton;
        _slots = automaton.CounterSlots;
        _counters = new long[InitialConfigurations * _slots];
        _nextCounters = new long[InitialConfigurations * _slots];
        Reset();
    }

    /// <summary>Gets or sets a value indicating whether the general counting path is used even without counters (tests).</summary>
    internal bool ForceGeneralPath { get; set; }

    /// <summary>Gets the number of configurations of the next set that merging has looked at (a bounded work counter for tests).</summary>
    internal static long ScannedConfigurations => t_chains?.Scanned ?? 0;

    /// <summary>Gets a value indicating whether a step was rejected because the configurations exceeded the ceiling.</summary>
    public bool CeilingExceeded { get; private set; }

    /// <summary>Returns to the state before the first child.</summary>
    public void Reset()
    {
        _count = 1;
        _positions[0] = -1;
        Array.Clear(_counters, 0, _slots);
        CeilingExceeded = false;
    }

    /// <summary>Tries to accept a child that is known by its schema name id only; wildcards never match.</summary>
    /// <param name="schemaNameId">The bound schema name id, <c>-1</c> when unknown.</param>
    /// <param name="matched">The matched particle when accepted.</param>
    /// <returns><see langword="true"/> when the child is accepted.</returns>
    public bool TryStep(int schemaNameId, out MatchedParticle matched) => TryStep(schemaNameId, default, out matched);

    /// <summary>Tries to accept a child element. A failed step leaves the run unchanged.</summary>
    /// <param name="schemaNameId">The bound schema name id, <c>-1</c> when the name is unknown to the schema.</param>
    /// <param name="name">The expanded name, used for wildcards.</param>
    /// <param name="matched">The matched particle when accepted.</param>
    /// <returns><see langword="true"/> when the child is accepted.</returns>
    public bool TryStep(int schemaNameId, XPathQName name, out MatchedParticle matched)
    {
        matched = default;
        if (_slots == 0 && !ForceGeneralPath)
        {
            return TryStepCounterFree(schemaNameId, name, out matched);
        }

        if (CeilingExceeded || !Expand(schemaNameId, name, out var next, out var chosen))
        {
            return false;
        }

        // One particle attributes the child (element priority over a wildcard); configurations of others are dropped.
        var kept = 0;
        for (var i = 0; i < next; i++)
        {
            if (_nextPositions[i] != chosen)
            {
                continue;
            }

            if (kept != i)
            {
                _nextPositions[kept] = chosen;
                Array.Copy(_nextCounters, i * _slots, _nextCounters, kept * _slots, _slots);
            }

            kept++;
        }

        (_positions, _nextPositions) = (_nextPositions, _positions);
        (_counters, _nextCounters) = (_nextCounters, _counters);
        _count = kept;
        matched = new MatchedParticle(chosen, _automaton.IsWildcard(chosen));
        return true;
    }

    /// <summary>
    /// Steps a counter-free automaton: one configuration, no guards, so the child goes to the first matching element
    /// target in transition order, else the first matching wildcard, as the general path chooses.
    /// </summary>
    /// <remarks>
    /// The general path flags <see cref="CeilingExceeded"/> when more than <see cref="MaxConfigurations"/> targets match one
    /// child. Without counters only wildcards can do that, which violates unique particle attribution, so no validator
    /// exists for such a schema and this path never needs the flag.
    /// </remarks>
    private bool TryStepCounterFree(int schemaNameId, XPathQName name, out MatchedParticle matched)
    {
        matched = default;
        if (CeilingExceeded)
        {
            return false;
        }

        var source = _positions[0] + 1;
        var target = schemaNameId >= 0 ? _automaton.FirstElementTarget(source, schemaNameId) : -1;
        if (target < 0 && name.LocalName.Length != 0)
        {
            target = _automaton.FirstWildcardTarget(source, name);
        }

        if (target < 0)
        {
            return false;
        }

        _positions[0] = target;
        matched = new MatchedParticle(target, _automaton.IsWildcard(target));
        return true;
    }

    /// <summary>Determines whether the content may end now.</summary>
    /// <returns><see langword="true"/> when some configuration is final.</returns>
    public bool CanEnd()
    {
        for (var i = 0; i < _count; i++)
        {
            if (
                _automaton.IsFinalSource(_positions[i] + 1, out var start, out var count)
                && Passes(start, count, _counters, i * _slots)
            )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Collects the schema name ids a child may have next, as many as fit.</summary>
    /// <param name="destination">The bounded destination.</param>
    /// <param name="wildcardExpected">Whether a wildcard particle may match next.</param>
    /// <returns>The number of ids written, without duplicates.</returns>
    public int CollectExpected(Span<int> destination, out bool wildcardExpected)
    {
        wildcardExpected = false;
        var written = 0;
        for (var i = 0; i < _count; i++)
        {
            var source = _positions[i] + 1;
            var end = _automaton.SourceEnd(source);
            for (var t = _automaton.SourceStart(source); t < end; t++)
            {
                var transition = _automaton.GetTransition(t);
                if (!Passes(transition.ActionStart, transition.ActionCount, _counters, i * _slots))
                {
                    continue;
                }

                if (_automaton.IsWildcard(transition.Target))
                {
                    wildcardExpected = true;
                    continue;
                }

                foreach (var id in _automaton.NamesOf(transition.Target))
                {
                    if (written == destination.Length)
                    {
                        return written;
                    }

                    if (!Contains(destination, written, id))
                    {
                        destination[written++] = id;
                    }
                }
            }
        }

        return written;
    }

    /// <summary>Fills the next buffer with every configuration the name leads to, including the other particles.</summary>
    private bool Expand(int schemaNameId, XPathQName name, out int next, out int chosen)
    {
        next = 0;
        chosen = -1;
        t_chains?.Reset();
        var chosenIsWildcard = false;
        for (var i = 0; i < _count; i++)
        {
            var source = _positions[i] + 1;
            var end = _automaton.SourceEnd(source);
            for (var t = _automaton.SourceStart(source); t < end; t++)
            {
                var transition = _automaton.GetTransition(t);
                if (!_automaton.Matches(transition.Target, schemaNameId, name))
                {
                    continue;
                }

                if (next == _nextPositions.Length && !GrowNext())
                {
                    CeilingExceeded = true;
                    return false;
                }

                var dst = next * _slots;
                Array.Copy(_counters, i * _slots, _nextCounters, dst, _slots);
                if (
                    !Passes(transition.ActionStart, transition.ActionCount, _counters, i * _slots)
                    || !ApplyAndMerge(transition, i * _slots, ref next)
                )
                {
                    continue;
                }

                var isWildcard = _automaton.IsWildcard(transition.Target);
                if (chosen < 0 || (chosenIsWildcard && !isWildcard))
                {
                    chosen = transition.Target;
                    chosenIsWildcard = isWildcard;
                }
            }
        }

        return chosen >= 0;
    }

    private static bool Contains(ReadOnlySpan<int> values, int count, int id)
    {
        for (var i = 0; i < count; i++)
        {
            if (values[i] == id)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Runs the guards of a path against one configuration's counters without changing them.</summary>
    private bool Passes(int actionStart, int actionCount, long[] counters, int offset)
    {
        // The slots of one path are distinct, so every guard may read the source counters.
        for (var a = actionStart; a < actionStart + actionCount; a++)
        {
            var action = _automaton.GetAction(a);
            var passes = action.Kind switch
            {
                AutomatonActionKind.Exit => counters[offset + action.Slot] >= action.Limit,
                AutomatonActionKind.Iterate => counters[offset + action.Slot] < action.Limit,
                _ => true,
            };
            if (!passes)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Writes the counters after the path into the candidate slot of the next buffer and adds the candidate unless another
    /// configuration of the same position dominates it; configurations the candidate dominates are removed.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A configuration dominates another when, for every counter, both hold the same value or its value is smaller and
    /// already reaches the minimum of the counter. Below the minimum a counter cannot exit yet, above it only the number of
    /// remaining iterations differs, and a smaller value keeps more of them, so the dominating configuration accepts
    /// everything the dominated one accepts. This keeps the live set to the values below each minimum plus one value per
    /// counter, instead of every reachable pair of counts.
    /// </para>
    /// <para>
    /// A dominating configuration agrees with the dominated one on every counter below its minimum (a smaller value that is
    /// still below the minimum never dominates), so the next set is chained by its position and those values. Merging scans
    /// the chain of the candidate's class and nothing else, which keeps the cost of a child linear in the live configurations
    /// that share a class instead of quadratic in all of them; removal keeps the swap-remove of the flat buffers.
    /// </para>
    /// </remarks>
    /// <returns><see langword="true"/> when the candidate was added at the index of <paramref name="count"/>, which is advanced.</returns>
    private bool ApplyAndMerge(AutomatonTransition transition, int srcOffset, ref int count)
    {
        var dst = count * _slots;
        for (var a = transition.ActionStart; a < transition.ActionStart + transition.ActionCount; a++)
        {
            var action = _automaton.GetAction(a);
            if (action.Kind == AutomatonActionKind.Iterate)
            {
                _nextCounters[dst + action.Slot] = Math.Min(_counters[srcOffset + action.Slot] + 1, action.Cap);
            }
            else if (action.Kind == AutomatonActionKind.Enter)
            {
                _nextCounters[dst + action.Slot] = 1;
            }
        }

        var chains = t_chains;
        if (count < LinearMergeLimit && chains?.Chained != true)
        {
            return MergeLinear(transition.Target, dst, ref count);
        }

        chains = Chain(chains, count);
        var key = ClassOf(transition.Target, dst);
        var first = chains.Heads.TryGetValue(key, out var head) ? head : -1;
        for (var j = first; j >= 0; j = chains.Links[j])
        {
            chains.Scanned++;
            if (_nextPositions[j] == transition.Target && Dominates(j * _slots, dst))
            {
                return false;
            }
        }

        var cursor = first;
        while (cursor >= 0)
        {
            chains.Scanned++;
            var j = cursor;
            cursor = chains.Links[j];
            if (_nextPositions[j] != transition.Target || !Dominates(dst, j * _slots))
            {
                continue;
            }

            Unlink(chains, j);
            count--;
            if (j != count)
            {
                // The configuration that moves into slot j may be the next one of this chain.
                if (cursor == count)
                {
                    cursor = j;
                }

                MoveLast(chains, count, j);
            }
        }

        var target = count * _slots;
        if (target != dst)
        {
            Array.Copy(_nextCounters, dst, _nextCounters, target, _slots);
        }

        _nextPositions[count] = transition.Target;
        Link(chains, count, key);
        count++;
        return true;
    }

    // Merges by scanning the whole next set; the set is small, so no chains exist yet.
    private bool MergeLinear(int target, int dst, ref int count)
    {
        for (var j = 0; j < count; j++)
        {
            if (_nextPositions[j] == target && Dominates(j * _slots, dst))
            {
                return false;
            }
        }

        for (var j = count - 1; j >= 0; j--)
        {
            if (_nextPositions[j] != target || !Dominates(dst, j * _slots))
            {
                continue;
            }

            count--;
            if (j != count)
            {
                _nextPositions[j] = _nextPositions[count];
                Array.Copy(_nextCounters, count * _slots, _nextCounters, j * _slots, _slots);
            }
        }

        var slot = count * _slots;
        if (slot != dst)
        {
            Array.Copy(_nextCounters, dst, _nextCounters, slot, _slots);
        }

        _nextPositions[count++] = target;
        return true;
    }

    // Chains the configurations of the next set the first time it outgrows the linear scan, and sizes the chain buffers.
    private MergeChains Chain(MergeChains? chains, int count)
    {
        chains ??= t_chains = new MergeChains();
        if (chains.Links.Length < _nextPositions.Length)
        {
            // The position buffers swap with every step, so the chain arrays follow whichever one is the larger.
            Array.Resize(ref chains.Links, _nextPositions.Length);
            Array.Resize(ref chains.BackLinks, _nextPositions.Length);
        }

        if (!chains.Chained)
        {
            for (var i = 0; i < count; i++)
            {
                Link(chains, i, ClassOf(_nextPositions[i], i * _slots));
            }

            chains.Chained = true;
        }

        return chains;
    }

    // The class of a configuration: its position and the counters below their minimum (the others count as one value).
    private int ClassOf(int position, int offset)
    {
        var hash = position;
        for (var s = 0; s < _slots; s++)
        {
            var value = _nextCounters[offset + s];
            hash = unchecked((hash * 31) + (value < _automaton.SlotMinimum(s) ? (int)value : -1));
        }

        return hash;
    }

    private static void Link(MergeChains chains, int index, int key)
    {
        var head = chains.Heads.TryGetValue(key, out var first) ? first : -1;
        chains.Links[index] = head;
        chains.BackLinks[index] = -1;
        if (head >= 0)
        {
            chains.BackLinks[head] = index;
        }

        chains.Heads[key] = index;
    }

    private void Unlink(MergeChains chains, int index)
    {
        var next = chains.Links[index];
        var previous = chains.BackLinks[index];
        if (previous >= 0)
        {
            chains.Links[previous] = next;
        }
        else
        {
            chains.Heads[ClassOf(_nextPositions[index], index * _slots)] = next;
        }

        if (next >= 0)
        {
            chains.BackLinks[next] = previous;
        }
    }

    // Moves the last configuration into the slot of a removed one and repairs the chain that pointed at it.
    private void MoveLast(MergeChains chains, int last, int slot)
    {
        var previous = chains.BackLinks[last];
        var next = chains.Links[last];
        var key = ClassOf(_nextPositions[last], last * _slots);
        _nextPositions[slot] = _nextPositions[last];
        Array.Copy(_nextCounters, last * _slots, _nextCounters, slot * _slots, _slots);
        chains.Links[slot] = next;
        chains.BackLinks[slot] = previous;
        if (previous >= 0)
        {
            chains.Links[previous] = slot;
        }
        else
        {
            chains.Heads[key] = slot;
        }

        if (next >= 0)
        {
            chains.BackLinks[next] = slot;
        }
    }

    private bool Dominates(int xOffset, int yOffset)
    {
        for (var s = 0; s < _slots; s++)
        {
            var x = _nextCounters[xOffset + s];
            var y = _nextCounters[yOffset + s];
            if (x != y && (x > y || x < _automaton.SlotMinimum(s)))
            {
                return false;
            }
        }

        return true;
    }

    private bool GrowNext()
    {
        if (_nextPositions.Length >= MaxConfigurations)
        {
            return false;
        }

        var capacity = Math.Min(_nextPositions.Length * 2, MaxConfigurations);
        Array.Resize(ref _nextPositions, capacity);
        Array.Resize(ref _nextCounters, capacity * _slots);
        return true;
    }

    private sealed class MergeChains
    {
        internal int[] Links = [];
        internal int[] BackLinks = [];
        internal readonly Dictionary<int, int> Heads = [];
        internal bool Chained;
        internal long Scanned;

        internal void Reset()
        {
            if (Chained)
            {
                Heads.Clear();
                Chained = false;
            }
        }
    }
}
