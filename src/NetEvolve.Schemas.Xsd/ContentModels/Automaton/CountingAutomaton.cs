namespace NetEvolve.Schemas.Xsd.ContentModels.Automaton;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Contracts;

/// <summary>
/// The immutable position automaton of one content model with counters instead of copied states (design #146 DP-7).
/// Its size is one entry per position, stored transition, and counted node, never per occurrence.
/// </summary>
/// <remarks>
/// Index 0 of the per-source tables is the start state; position <c>p</c> is at index <c>p + 1</c>. The transitions of a
/// source are a few lists of stored transitions, in order; a list is a chain of segments that other sources share, so the
/// follow relation of a flat repeated choice or a long run of optional members is not stored once per source.
/// </remarks>
internal sealed class CountingAutomaton : ICompiledContentModel
{
    private readonly int[][] _names;
    private readonly IWildcard?[] _wildcards;
    private readonly int[] _headStart;
    private readonly int[] _heads;
    private readonly int[] _segmentStart;
    private readonly int[] _segmentEnd;
    private readonly int[] _segmentNext;
    private readonly AutomatonTransition[] _transitions;
    private readonly AutomatonAction[] _actions;
    private readonly int[] _finalStart;
    private readonly int[] _finalCount;
    private readonly long[] _slotMinimums;

    // The most (name id, target) pairs that the per-source lookup holds; a larger model walks the lists when matching.
    private const long MaxLookupEntries = 1 << 18;

    private readonly bool _hasLookup;

    // Counter-free automata only: per source, the (name id, target) pairs and the wildcard targets in transition order.
    private readonly int[] _lookupStart = [];
    private readonly int[] _lookupNames = [];
    private readonly int[] _lookupTargets = [];
    private readonly int[] _wildStart = [];
    private readonly int[] _wildTargets = [];

    internal CountingAutomaton(
        int[][] names,
        IWildcard?[] wildcards,
        int[] headStart,
        int[] heads,
        int[] segmentStart,
        int[] segmentEnd,
        int[] segmentNext,
        AutomatonTransition[] transitions,
        AutomatonAction[] actions,
        int[] finalStart,
        int[] finalCount,
        int counterSlots,
        long[] slotMinimums
    )
    {
        _names = names;
        _wildcards = wildcards;
        _headStart = headStart;
        _heads = heads;
        _segmentStart = segmentStart;
        _segmentEnd = segmentEnd;
        _segmentNext = segmentNext;
        _transitions = transitions;
        _actions = actions;
        _finalStart = finalStart;
        _finalCount = finalCount;
        CounterSlots = counterSlots;
        _slotMinimums = slotMinimums;

        if (counterSlots == 0 && LookupSize() <= MaxLookupEntries)
        {
            _hasLookup = true;
            BuildLookup(out _lookupStart, out _lookupNames, out _lookupTargets, out _wildStart, out _wildTargets);
        }
    }

    /// <inheritdoc />
    public int PositionCount => _names.Length;

    /// <inheritdoc />
    public int CounterSlots { get; }

    /// <summary>Gets the number of transitions.</summary>
    public int TransitionCount => _transitions.Length;

    /// <summary>Creates the mutable run state for one element frame.</summary>
    /// <returns>The run.</returns>
    /// <remarks>
    /// The run owns its configuration buffers; pooling runs per session is left to the validator (XSD-13).
    /// </remarks>
    public CountingRun CreateRun() => new(this);

    // The pairs of the lookup when every source holds its own copy of its lists.
    private long LookupSize()
    {
        var sources = _headStart.Length - 1;
        var chain = new long[_segmentStart.Length];
        for (var i = 0; i < chain.Length; i++)
        {
            // A segment is created after the one it links to.
            chain[i] = _segmentNext[i] >= 0 ? chain[_segmentNext[i]] : 0;
            for (var t = _segmentStart[i]; t < _segmentEnd[i]; t++)
            {
                chain[i] += _names[_transitions[t].Target].Length;
            }
        }

        var total = 0L;
        for (var source = 0; source < sources; source++)
        {
            for (var h = _headStart[source]; h < _headStart[source + 1]; h++)
            {
                total += chain[_heads[h]];
            }
        }

        return total;
    }

    private void BuildLookup(
        out int[] lookupStart,
        out int[] lookupNames,
        out int[] lookupTargets,
        out int[] wildStart,
        out int[] wildTargets
    )
    {
        var sources = _headStart.Length - 1;
        var nameCount = 0;
        var wildCount = 0;
        for (var source = 0; source < sources; source++)
        {
            foreach (var t in TransitionsOf(source))
            {
                var target = _transitions[t].Target;
                if (_wildcards[target] is null)
                {
                    nameCount += _names[target].Length;
                }
                else
                {
                    wildCount++;
                }
            }
        }

        lookupStart = new int[sources + 1];
        wildStart = new int[sources + 1];
        lookupNames = new int[nameCount];
        lookupTargets = new int[nameCount];
        wildTargets = new int[wildCount];
        var n = 0;
        var w = 0;
        for (var source = 0; source < sources; source++)
        {
            lookupStart[source] = n;
            wildStart[source] = w;
            foreach (var t in TransitionsOf(source))
            {
                var target = _transitions[t].Target;
                if (_wildcards[target] is not null)
                {
                    wildTargets[w++] = target;
                    continue;
                }

                foreach (var id in _names[target])
                {
                    lookupNames[n] = id;
                    lookupTargets[n++] = target;
                }
            }
        }

        lookupStart[sources] = n;
        wildStart[sources] = w;
    }

    /// <summary>Finds the first element target of a source, in transition order, that accepts the name id.</summary>
    internal int FirstElementTarget(int sourceIndex, int schemaNameId)
    {
        if (!_hasLookup)
        {
            foreach (var t in TransitionsOf(sourceIndex))
            {
                var target = _transitions[t].Target;
                if (_wildcards[target] is null && Array.BinarySearch(_names[target], schemaNameId) >= 0)
                {
                    return target;
                }
            }

            return -1;
        }

        var start = _lookupStart[sourceIndex];
        var hit = _lookupNames.AsSpan(start, _lookupStart[sourceIndex + 1] - start).IndexOf(schemaNameId);
        return hit < 0 ? -1 : _lookupTargets[start + hit];
    }

    /// <summary>Finds the first wildcard target of a source, in transition order, that allows the name.</summary>
    internal int FirstWildcardTarget(int sourceIndex, in XPathQName name)
    {
        if (!_hasLookup)
        {
            foreach (var t in TransitionsOf(sourceIndex))
            {
                var target = _transitions[t].Target;
                if (_wildcards[target] is { } wildcard && wildcard.Allows(name))
                {
                    return target;
                }
            }

            return -1;
        }

        for (var i = _wildStart[sourceIndex]; i < _wildStart[sourceIndex + 1]; i++)
        {
            var target = _wildTargets[i];
            if (_wildcards[target]!.Allows(name))
            {
                return target;
            }
        }

        return -1;
    }

    internal AutomatonTransition GetTransition(int index) => _transitions[index];

    /// <summary>Gets the indices of the stored transitions of a source, in transition order.</summary>
    internal TransitionEnumerable TransitionsOf(int sourceIndex) => new(this, sourceIndex);

    /// <summary>The transitions of one source: its lists, each a chain of segments.</summary>
    internal readonly ref struct TransitionEnumerable
    {
        private readonly CountingAutomaton _automaton;
        private readonly int _source;

        internal TransitionEnumerable(CountingAutomaton automaton, int source)
        {
            _automaton = automaton;
            _source = source;
        }

        public Enumerator GetEnumerator() => new(_automaton, _source);
    }

    /// <summary>Walks the stored transitions of one source.</summary>
    internal ref struct Enumerator
    {
        private readonly CountingAutomaton _automaton;
        private readonly int _headEnd;
        private int _head;
        private int _segment;
        private int _index;
        private int _end;

        internal Enumerator(CountingAutomaton automaton, int source)
        {
            _automaton = automaton;
            _head = automaton._headStart[source] - 1;
            _headEnd = automaton._headStart[source + 1];
            _segment = -1;
            _index = 0;
            _end = 0;
            Current = -1;
        }

        public int Current { get; private set; }

        public bool MoveNext()
        {
            while (_index >= _end)
            {
                if (_segment >= 0 && _automaton._segmentNext[_segment] >= 0)
                {
                    _segment = _automaton._segmentNext[_segment];
                }
                else if (++_head < _headEnd)
                {
                    _segment = _automaton._heads[_head];
                }
                else
                {
                    return false;
                }

                _index = _automaton._segmentStart[_segment];
                _end = _automaton._segmentEnd[_segment];
            }

            Current = _index++;
            return true;
        }
    }

    internal AutomatonAction GetAction(int index) => _actions[index];

    /// <summary>Gets the minimum occurrence of the counted node a counter slot belongs to.</summary>
    internal long SlotMinimum(int slot) => _slotMinimums[slot];

    internal bool IsFinalSource(int sourceIndex, out int actionStart, out int actionCount)
    {
        actionStart = _finalStart[sourceIndex];
        actionCount = _finalCount[sourceIndex];
        return actionStart >= 0;
    }

    internal bool IsWildcard(int position) => _wildcards[position] is not null;

    internal int[] NamesOf(int position) => _names[position];

    internal bool Matches(int position, int schemaNameId, in XPathQName name)
    {
        var wildcard = _wildcards[position];
        if (wildcard is null)
        {
            return schemaNameId >= 0 && Array.BinarySearch(_names[position], schemaNameId) >= 0;
        }

        // An empty local name marks "no expanded name supplied"; real names never have one.
        return name.LocalName.Length != 0 && wildcard.Allows(name);
    }
}
